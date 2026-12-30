using Dapper;
using Npgsql;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.WhatsApp;

public sealed record SisnetsulAlertaDto(Guid Id, Guid NegocioId, string NomeCliente, DateTime OcorridoEm,
    string Numero, string Canal, string? Agente, string? Fila, DateTime? DisparoEm);

public sealed class SisnetsulAlertas(IConfiguration config)
{
    internal async Task<IReadOnlyList<SisnetsulAlertaDto>> ListarAsync(
        long usuarioId, bool administrador, bool kanban, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(config.GetConnectionString("DefaultConnection"));
        var linhas = await conn.QueryAsync<SisnetsulAlertaDto>(new CommandDefinition($"""
            SELECT Id, NegocioId, NomeCliente, OcorridoEm, Numero, Canal, Agente, Fila, DisparoEm
            FROM (
                SELECT a.id AS Id, n.public_id AS NegocioId, p.nome AS NomeCliente, a.ocorrido_em AS OcorridoEm,
                    a.numero AS Numero, a.canal AS Canal, a.agente AS Agente, a.fila AS Fila, a.disparo_em AS DisparoEm,
                    row_number() OVER (
                        PARTITION BY a.webhook_evento_id, CASE WHEN @kanban THEN n.id ELSE n.cliente_id END
                        ORDER BY n.created_at DESC, n.id DESC
                    ) AS ordem
                FROM crm.whatsapp_resposta_alerta a
                JOIN crm.negocio n ON n.id = a.negocio_id AND n.ativo AND n.deleted_at IS NULL
                JOIN cadastro.cliente cl ON cl.id = n.cliente_id
                JOIN core.pessoa p ON p.id = cl.pessoa_id
                WHERE NOT n.ocultado_manualmente AND {CicloCobranca.Operavel("n")}
                  AND a.visto_em IS NULL AND a.respondido_em IS NULL AND (@kanban OR @administrador OR a.operador_id = @usuarioId)
            ) pendentes
            WHERE ordem = 1
            ORDER BY OcorridoEm DESC, Id;
            """, new { usuarioId, administrador, kanban }, cancellationToken: ct));
        return linhas.AsList();
    }

    internal static string NumeroDaConversa(string[] numeros) => numeros.MinBy(numero => numero.Length)!;

    // Serializa somente as mudanças do mesmo canal e número, inclusive com o webhook em paralelo ao envio.
    internal static Task BloquearConversaAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        string canal, string numero, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            SELECT pg_advisory_xact_lock(hashtextextended('crm.sisnetsul.resposta:' || @canal || ':' || @numero, 0));
            """, new { canal, numero }, tx, cancellationToken: ct));

    internal static async Task RegistrarEnviosAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        string canal, IEnumerable<string> destinatarios, DateTime enviadoEm, CancellationToken ct)
    {
        var conversas = destinatarios.Select(SisnetsulEventoConversa.VariantesTelefone)
            .Where(numeros => numeros.Length > 0)
            .DistinctBy(NumeroDaConversa)
            .OrderBy(NumeroDaConversa, StringComparer.Ordinal);

        foreach (var numeros in conversas)
        {
            var numero = NumeroDaConversa(numeros);
            await BloquearConversaAsync(conn, tx, canal, numero, ct);
            await conn.ExecuteAsync(new CommandDefinition($"""
                INSERT INTO crm.whatsapp_resposta_envio (canal, numero, enviado_em)
                VALUES (@canal, @numero, @enviadoEm)
                ON CONFLICT (canal, numero) DO UPDATE SET enviado_em = EXCLUDED.enviado_em
                WHERE crm.whatsapp_resposta_envio.enviado_em < EXCLUDED.enviado_em;

                UPDATE crm.whatsapp_resposta_alerta a
                SET respondido_em = @enviadoEm
                FROM crm.negocio n
                WHERE n.id = a.negocio_id AND n.ativo AND n.deleted_at IS NULL AND NOT n.ocultado_manualmente
                  AND {CicloCobranca.Operavel("n")}
                  AND a.canal = @canal AND a.numero = ANY(@numeros)
                  AND a.visto_em IS NULL AND a.respondido_em IS NULL AND a.ocorrido_em < @enviadoEm;
                """, new { canal, numero, numeros, enviadoEm }, tx, cancellationToken: ct));
        }
    }

    internal async Task MarcarVistoAsync(Guid id, long usuarioId, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(config.GetConnectionString("DefaultConnection"));
        await conn.ExecuteAsync(new CommandDefinition($"""
            UPDATE crm.whatsapp_resposta_alerta a SET visto_em = now(), visto_por = @usuarioId
            FROM crm.whatsapp_resposta_alerta alvo
            JOIN crm.negocio origem ON origem.id = alvo.negocio_id AND origem.ativo AND origem.deleted_at IS NULL,
                 crm.negocio n
            WHERE alvo.id = @id AND a.visto_em IS NULL AND a.respondido_em IS NULL
              AND a.webhook_evento_id = alvo.webhook_evento_id
              AND n.id = a.negocio_id AND n.cliente_id = origem.cliente_id
              AND n.ativo AND n.deleted_at IS NULL AND NOT n.ocultado_manualmente AND NOT origem.ocultado_manualmente
              AND {CicloCobranca.Operavel("n")} AND {CicloCobranca.Operavel("origem")};
            """, new { id, usuarioId }, cancellationToken: ct));
    }
}
