using System.Data.Common;
using System.Text.Json;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.WhatsApp;

public sealed class SisnetsulDiretorioConsulta
{
    private readonly Func<DbConnection> _conectar;

    public SisnetsulDiretorioConsulta(IConfiguration configuration)
    {
        var conexao = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing DefaultConnection string");
        _conectar = () => new NpgsqlConnection(conexao);
    }

    internal SisnetsulDiretorioConsulta(Func<DbConnection> conectar) => _conectar = conectar;

    public async Task<SisnetsulDiretorio> ObterAsync(CancellationToken ct)
    {
        // A tela só precisa do catálogo do canal ativo. As listas em JSON evitam que o
        // Dapper precise casar os tipos dos arrays do PostgreSQL com construtores posicionais.
        const string sql = """
            SELECT
                COALESCE((
                    SELECT jsonb_agg(jsonb_build_object('id', a.id_externo, 'nome', a.nome,
                            'filas', COALESCE(to_jsonb(a.filas), '[]'::jsonb)) ORDER BY a.nome, a.id_externo)
                    FROM crm.sisnetsul_agente a WHERE a.ativo
                ), '[]'::jsonb)::text AS Agentes,
                COALESCE((
                    SELECT jsonb_agg(jsonb_build_object('id', f.id_externo, 'nome', f.nome,
                            'canais', COALESCE(to_jsonb(f.canais), '[]'::jsonb), 'padrao', COALESCE(f.padrao, false))
                            ORDER BY f.nome, f.id_externo)
                    FROM crm.sisnetsul_fila f WHERE f.ativo
                ), '[]'::jsonb)::text AS Filas,
                s.contagens::text AS UltimaSincronizacao
            FROM crm.integracao i
            INNER JOIN crm.integracao_whatsapp_configuracao w ON w.integracao_id = i.id
            LEFT JOIN crm.sisnetsul_sincronizacao s ON s.canal = w.canal
            WHERE i.codigo = 'sisnetsul_whatsapp' AND i.ativo
            LIMIT 1
            """;

        await using var conexao = _conectar();
        var row = await conexao.QuerySingleOrDefaultAsync<DiretorioRow>(new CommandDefinition(sql, cancellationToken: ct));
        if (row is null) return new(false, [], [], null);

        var json = SisnetsulCatalogoStore.Json;
        return new(true,
            JsonSerializer.Deserialize<SisnetsulAgente[]>(row.Agentes, json) ?? [],
            JsonSerializer.Deserialize<SisnetsulFila[]>(row.Filas, json) ?? [],
            row.UltimaSincronizacao is null ? null : JsonSerializer.Deserialize<SisnetsulSincronizacao>(row.UltimaSincronizacao, json));
    }

    public async Task<IReadOnlyList<SisnetsulOperadorDto>> ListarOperadoresAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT u.id AS UsuarioId, COALESCE(u.nome, '') AS Nome, COALESCE(u.username, '') AS Login,
                v.agente_id AS AgenteId, v.agente_nome AS AgenteNome, v.fila_id AS FilaId
            FROM seguranca.usuario u
            LEFT JOIN crm.sisnetsul_operador v ON v.operador_id = u.id
            WHERE u.ativo AND EXISTS (
                SELECT 1 FROM crm.integracao i
                JOIN crm.integracao_whatsapp_configuracao w ON w.integracao_id = i.id
                WHERE i.codigo = 'sisnetsul_whatsapp' AND i.ativo
            )
            ORDER BY u.nome, u.username, u.id
            """;
        await using var conexao = _conectar();
        var operadores = await conexao.QueryAsync<SisnetsulOperadorDto>(new CommandDefinition(sql, cancellationToken: ct));
        return operadores.AsList();
    }

    public async Task<SisnetsulAcessoDisparoDto> ObterAcessoDisparoAsync(long operadorId, CancellationToken ct)
    {
        const string sql = """
            SELECT true AS Ativo, EXISTS (
                SELECT 1 FROM crm.sisnetsul_operador v
                JOIN crm.sisnetsul_agente a ON a.id_externo = v.agente_id AND a.ativo
                WHERE v.operador_id = @operadorId
            ) AS AgenteVinculado
            FROM crm.integracao i
            JOIN crm.integracao_whatsapp_configuracao w ON w.integracao_id = i.id
            WHERE i.codigo = 'sisnetsul_whatsapp' AND i.ativo
            LIMIT 1
            """;
        await using var conexao = _conectar();
        return await conexao.QuerySingleOrDefaultAsync<SisnetsulAcessoDisparoDto>(
            new CommandDefinition(sql, new { operadorId }, cancellationToken: ct)) ?? new(false, false);
    }

    private sealed class DiretorioRow
    {
        public string Agentes { get; init; } = "[]";
        public string Filas { get; init; } = "[]";
        public string? UltimaSincronizacao { get; init; }
    }
}
