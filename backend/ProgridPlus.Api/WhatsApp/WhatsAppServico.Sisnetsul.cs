using Dapper;
using Npgsql;

namespace ProgridPlus.Api.WhatsApp;

public sealed partial class WhatsAppServico
{
    public async Task<SisnetsulDiretorio> ObterDiretorioSisnetsulAsync(CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        var config = await BuscarConfiguracaoAtivaAsync(conn, null, ct);
        if (config is null) return new(false, [], [], null);
        var agentes = await conn.QueryAsync<SisnetsulAgente>(new CommandDefinition("""
            SELECT id_externo AS Id, nome AS Nome, filas AS Filas FROM crm.sisnetsul_agente WHERE ativo ORDER BY nome,id_externo
            """, cancellationToken: ct));
        var filas = await conn.QueryAsync<SisnetsulFila>(new CommandDefinition("""
            SELECT id_externo AS Id, nome AS Nome, canais AS Canais, padrao AS Padrao
            FROM crm.sisnetsul_fila WHERE ativo ORDER BY nome,id_externo
            """, cancellationToken: ct));
        var ultima = await SisnetsulCatalogoStore.UltimaAsync(conn, config.Canal, null, ct);
        return new(true, agentes.AsList(), filas.AsList(), ultima);
    }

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
            var agente = await conn.QuerySingleOrDefaultAsync<SisnetsulAgente>(new CommandDefinition("""
                SELECT id_externo AS Id, nome AS Nome, filas AS Filas
                FROM crm.sisnetsul_agente WHERE id_externo = @AgenteId AND ativo
                """, new { pedido.AgenteId }, tx, cancellationToken: ct))
                ?? throw new ArgumentException("Selecione um agente ativo da Sisnetsul.");

            if (pedido.FilaId is { } filaId && !await conn.ExecuteScalarAsync<bool>(new CommandDefinition("""
                SELECT EXISTS (SELECT 1 FROM crm.sisnetsul_fila WHERE id_externo = @filaId AND ativo AND nome = ANY(@Filas))
                """, new { filaId, agente.Filas }, tx, cancellationToken: ct)))
                throw new ArgumentException("Selecione uma fila ativa que pertença ao agente Sisnet vinculado.");

            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO crm.sisnetsul_operador (operador_id, agente_id, agente_nome, fila_id)
                VALUES (@operadorId, @Id, @Nome, @FilaId)
                ON CONFLICT (operador_id) DO UPDATE SET agente_id = excluded.agente_id,
                    agente_nome = excluded.agente_nome, fila_id = excluded.fila_id
                """, new { operadorId, agente.Id, agente.Nome, pedido.FilaId }, tx, cancellationToken: ct));
        }

        await tx.CommitAsync(ct);
    }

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
            throw new InvalidOperationException("Vincule um agente ativo da Sisnet no cadastro do seu operador antes de enviar.");
        if (rota.FilaId is not null && rota.FilaOperador is null)
            throw new InvalidOperationException("A fila do operador não está disponível para o agente Sisnet. Revise a fila no cadastro do operador.");
        var fila = rota.FilaOperador ?? rota.FilaPadrao
            ?? throw new InvalidOperationException("Defina a fila padrão do disparo em Integrações > WhatsApp antes de enviar.");
        return config with { AbrirAtendimento = false, AgenteDisparo = rota.Agente, FilaDisparo = fila };
    }

    internal sealed record RotaSisnetsul(string? Agente, long? FilaId, string? FilaOperador, string? FilaPadrao);
}
