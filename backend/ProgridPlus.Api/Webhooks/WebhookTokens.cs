using System.Security.Cryptography;
using System.Text;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Webhooks;

public sealed record WebhookTokenDto(Guid Id, string Nome, string Prefixo, string Escopo, bool Ativo,
    DateTime CriadoEm, long CriadoPorUsuarioId, DateTime? UltimoUsoEm, DateTime? RevogadoEm);

public sealed class WebhookTokens(IConfiguration configuracao)
{
    internal const string EscopoClientes = "clientes";
    internal const int TamanhoToken = 64;

    private const string Colunas = """
        id, nome, prefixo, escopo, ativo, criado_em AS CriadoEm, criado_por_usuario_id AS CriadoPorUsuarioId,
        ultimo_uso_em AS UltimoUsoEm, revogado_em AS RevogadoEm
        """;

    private NpgsqlConnection Conectar() => new(configuracao.GetConnectionString("DefaultConnection"));

    public async Task<IEnumerable<WebhookTokenDto>> ListarAsync(CancellationToken ct)
    {
        await using var db = Conectar();
        return await db.QueryAsync<WebhookTokenDto>(new CommandDefinition($"""
            SELECT {Colunas} FROM crm.webhook_tokens WHERE escopo = @escopo ORDER BY criado_em DESC, id;
            """, new { escopo = EscopoClientes }, cancellationToken: ct));
    }

    public async Task<(WebhookTokenDto Credencial, string Token)> CriarAsync(string nome, long usuarioId, CancellationToken ct)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(TamanhoToken / 2));
        await using var db = Conectar();
        var credencial = await db.QuerySingleAsync<WebhookTokenDto>(new CommandDefinition($"""
            INSERT INTO crm.webhook_tokens (id, nome, token_hash, prefixo, escopo, ativo, criado_em, criado_por_usuario_id)
            VALUES (@id, @nome, @hash, @prefixo, @escopo, true, now(), @usuarioId)
            RETURNING {Colunas};
            """, new { id = Guid.NewGuid(), nome, hash = Hash(token), prefixo = token[..8], escopo = EscopoClientes, usuarioId },
            cancellationToken: ct));
        return (credencial, token);
    }

    public async Task<WebhookTokenDto?> RevogarAsync(Guid id, CancellationToken ct)
    {
        await using var db = Conectar();
        return await db.QuerySingleOrDefaultAsync<WebhookTokenDto>(new CommandDefinition($"""
            UPDATE crm.webhook_tokens SET ativo = false, revogado_em = COALESCE(revogado_em, now())
            WHERE id = @id AND escopo = @escopo
            RETURNING {Colunas};
            """, new { id, escopo = EscopoClientes }, cancellationToken: ct));
    }

    internal async Task<Guid?> AutenticarClientesAsync(string token, CancellationToken ct)
    {
        await using var db = Conectar();
        return await db.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("""
            UPDATE crm.webhook_tokens SET ultimo_uso_em = GREATEST(ultimo_uso_em, now())
            WHERE token_hash = @hash AND escopo = @escopo AND ativo
            RETURNING id;
            """, new { hash = Hash(token), escopo = EscopoClientes }, cancellationToken: ct));
    }

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.ASCII.GetBytes(token));
}
