using System.Data.Common;
using Dapper;
using Npgsql;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.WhatsApp;

public sealed partial class WhatsAppServico
{
    public async Task<WhatsAppNegocioContatoDto?> ObterNegocioDoContatoAsync(Guid clientePublicId, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        return await ConsultarNegocioDoContatoAsync(conn, clientePublicId, ct);
    }

    internal static Task<WhatsAppNegocioContatoDto?> ConsultarNegocioDoContatoAsync(
        DbConnection conn, Guid clientePublicId, CancellationToken ct) =>
        conn.QuerySingleOrDefaultAsync<WhatsAppNegocioContatoDto>(new CommandDefinition($"""
            SELECT n.public_id AS PublicId, n.referencia AS Referencia
            FROM crm.negocio n
            JOIN cadastro.cliente cl ON cl.id = n.cliente_id
            WHERE cl.public_id = @clientePublicId AND n.ativo AND n.deleted_at IS NULL
              AND NOT {NegociosConsulta.NegocioOcultoSql}
            ORDER BY n.created_at DESC, n.id DESC
            LIMIT 1
            """, new { clientePublicId }, cancellationToken: ct));

    public async Task<SisnetsulVinculo?> ObterVinculoSisnetsulAsync(long operadorId, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await CarregarConfiguracaoAsync(conn, ct);
        return await conn.QuerySingleOrDefaultAsync<SisnetsulVinculo>(new CommandDefinition("""
            SELECT agente_id AS AgenteId, agente_nome AS AgenteNome, fila_id AS FilaId
            FROM crm.sisnetsul_operador WHERE operador_id = @operadorId
            """, new { operadorId }, cancellationToken: ct));
    }

    public async Task SalvarVinculoSisnetsulAsync(long operadorId, SalvarSisnetsulVinculo pedido, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        if (await BuscarConfiguracaoAtivaAsync(conn, tx, ct, bloquear: true) is null)
            throw new InvalidOperationException("Habilite a integração Sisnetsul antes de editar vínculos.");
        if (!await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT EXISTS (SELECT 1 FROM seguranca.usuario WHERE id = @operadorId AND ativo)",
                new { operadorId }, tx, cancellationToken: ct)))
            throw new ArgumentException("O operador não está ativo ou não existe.");

        if (pedido.AgenteId is null)
        {
            if (pedido.FilaId is not null) throw new ArgumentException("Selecione um agente antes de definir a fila.");
            await conn.ExecuteAsync(new CommandDefinition(
                "DELETE FROM crm.sisnetsul_operador WHERE operador_id = @operadorId",
                new { operadorId }, tx, cancellationToken: ct));
        }
        else
        {
            var agente = await ConsultarAgenteParaVinculoAsync(conn, tx, pedido.AgenteId.Value, pedido.FilaId, ct)
                ?? throw new ArgumentException("Selecione um agente ativo da Sisnetsul.");

            if (!agente.FilaValida)
                throw new ArgumentException("Selecione uma fila ativa que pertença ao agente Sisnetsul vinculado.");

            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO crm.sisnetsul_operador (operador_id, agente_id, agente_nome, fila_id)
                VALUES (@operadorId, @Id, @Nome, @FilaId)
                ON CONFLICT (operador_id) DO UPDATE SET agente_id = excluded.agente_id,
                    agente_nome = excluded.agente_nome, fila_id = excluded.fila_id
                """, new { operadorId, Id = pedido.AgenteId.Value, agente.Nome, pedido.FilaId }, tx, cancellationToken: ct));
        }

        await tx.CommitAsync(ct);
    }

    internal static Task<AgenteParaVinculo?> ConsultarAgenteParaVinculoAsync(
        DbConnection conn, DbTransaction? tx, long agenteId, long? filaId, CancellationToken ct) =>
        conn.QuerySingleOrDefaultAsync<AgenteParaVinculo>(new CommandDefinition("""
            SELECT a.nome AS Nome, (@filaId IS NULL OR EXISTS (
                SELECT 1 FROM crm.sisnetsul_fila f
                WHERE f.id_externo = @filaId AND f.ativo AND f.nome = ANY(a.filas)
            )) AS FilaValida
            FROM crm.sisnetsul_agente a
            WHERE a.id_externo = @agenteId AND a.ativo
            """, new { agenteId, filaId }, tx, cancellationToken: ct));

    internal sealed record AgenteParaVinculo(string Nome, bool FilaValida);

    private static async Task<WhatsAppConfiguracaoInterna> AplicarRoteamentoSisnetsulAsync(
        NpgsqlConnection conn, WhatsAppConfiguracaoInterna config, long operadorId, CancellationToken ct)
    {
        const string sql = """
            SELECT a.nome AS Agente, o.fila_id AS FilaId, f.nome AS FilaOperador,
                (
                    SELECT CASE WHEN count(*) = 1 THEN min(nome) END
                    FROM crm.sisnetsul_fila
                    WHERE ativo AND ((@FilaPadraoId IS NOT NULL AND id_externo = @FilaPadraoId)
                        OR (@FilaPadraoId IS NULL AND nome = @FilaDisparo))
                ) AS FilaPadrao
            FROM (SELECT @operadorId AS id) solicitante
            LEFT JOIN crm.sisnetsul_operador o ON o.operador_id = solicitante.id
            LEFT JOIN crm.sisnetsul_agente a ON a.id_externo = o.agente_id AND a.ativo
            LEFT JOIN crm.sisnetsul_fila f ON f.id_externo = o.fila_id AND f.ativo AND f.nome = ANY(a.filas)
            """;
        var rota = await conn.QuerySingleAsync<RotaSisnetsul>(new CommandDefinition(sql,
            new { operadorId, config.FilaPadraoId, config.FilaDisparo }, cancellationToken: ct));
        return AplicarRota(config, rota);
    }

    internal static WhatsAppConfiguracaoInterna AplicarRota(WhatsAppConfiguracaoInterna config, RotaSisnetsul rota)
    {
        if (rota.Agente is null)
            throw new InvalidOperationException("Seu usuário ainda não está vinculado a um agente Sisnetsul. Peça ao administrador para fazer o vínculo em Integrações → Sisnetsul.");
        if (rota.FilaId is not null && rota.FilaOperador is null)
            throw new InvalidOperationException("A fila do operador não está disponível para o agente Sisnetsul. Revise a fila em Integrações → Sisnetsul → Usuários e filas.");
        var fila = rota.FilaOperador ?? rota.FilaPadrao
            ?? throw new InvalidOperationException("Defina a fila padrão do disparo em Integrações → Sisnetsul → Conexão antes de enviar.");
        return config with { AbrirAtendimento = false, AgenteDisparo = rota.Agente, FilaDisparo = fila };
    }

    internal sealed record RotaSisnetsul(string? Agente, long? FilaId, string? FilaOperador, string? FilaPadrao);
}
