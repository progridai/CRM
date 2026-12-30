using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Contatos;

public sealed record AtualizarObservacaoClienteRequest(string? Texto);

public sealed class ClienteObservacaoDto
{
    public string Texto { get; init; } = string.Empty;
    public DateTime AtualizadoEm { get; init; }
    public string? AtualizadoPor { get; init; }
}

public sealed class ClienteObservacaoComando(IConfiguration configuration)
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Missing DefaultConnection string");

    public async Task<(bool Encontrado, ClienteObservacaoDto? Observacao)> AtualizarAsync(
        Guid clientePublicId, string? texto, long usuarioId, CancellationToken ct)
    {
        texto = texto?.Trim();
        if (texto?.Length > 2000 || texto?.Contains('\0') == true)
            throw new ArgumentException("Informe uma observação válida com até 2000 caracteres.");

        await using var conn = new NpgsqlConnection(_connectionString);
        var resultado = await conn.QuerySingleOrDefaultAsync<(long ClienteId, string? Texto, DateTime? AtualizadoEm, string? AtualizadoPor)>(
            new CommandDefinition("""
                WITH cliente AS (
                    SELECT cl.id
                    FROM cadastro.cliente cl
                    INNER JOIN core.pessoa p ON p.id = cl.pessoa_id AND p.deleted_at IS NULL
                    WHERE cl.public_id = @clientePublicId
                ),
                gravada AS (
                    INSERT INTO crm.cliente_observacao (cliente_id, texto, atualizado_por_usuario_id)
                    SELECT id, @texto, @usuarioId FROM cliente WHERE @texto::text IS NOT NULL
                    ON CONFLICT (cliente_id) DO UPDATE
                    SET texto = EXCLUDED.texto, atualizado_em = clock_timestamp(),
                        atualizado_por_usuario_id = EXCLUDED.atualizado_por_usuario_id
                    RETURNING cliente_id, texto, atualizado_em, atualizado_por_usuario_id
                ),
                removida AS (
                    DELETE FROM crm.cliente_observacao o USING cliente c
                    WHERE o.cliente_id = c.id AND @texto::text IS NULL
                )
                SELECT c.id, g.texto, g.atualizado_em, u.nome
                FROM cliente c
                LEFT JOIN gravada g ON g.cliente_id = c.id
                LEFT JOIN seguranca.usuario u ON u.id = g.atualizado_por_usuario_id;
                """, new { clientePublicId, texto = string.IsNullOrEmpty(texto) ? null : texto, usuarioId }, cancellationToken: ct));

        var observacao = resultado.Texto is { } salvo && resultado.AtualizadoEm is { } atualizadoEm
            ? new ClienteObservacaoDto { Texto = salvo, AtualizadoEm = atualizadoEm, AtualizadoPor = resultado.AtualizadoPor }
            : null;
        return (resultado.ClienteId != 0, observacao);
    }
}
