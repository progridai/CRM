using System.Net.Mail;
using System.Text.Json.Serialization;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Contatos;

public sealed record ContatoEmailDto(string? EmailCrm, string? EmailPrincipal);
public sealed record AtualizarEmailRequest([property: JsonRequired] string? Email);

public sealed class ContatoEmailComando(IConfiguration configuration)
{
    // As duas consultas usam o mesmo e-mail principal, inclusive na ausência de um valor no CRM.
    internal const string EmailEfetivo = """
        COALESCE(email_crm.email, (
            SELECT BTRIM(pc.valor)
            FROM core.pessoa_contato pc
            WHERE pc.pessoa_id = p.id
              AND UPPER(pc.tipo_contato) = 'EMAIL'
              AND pc.ativo = true
              AND NULLIF(BTRIM(pc.valor), '') IS NOT NULL
            ORDER BY pc.principal DESC NULLS LAST, pc.id
            LIMIT 1
        ))
        """;

    private const string ConsultaEmail = $"""
        SELECT email_crm.email AS EmailCrm, {EmailEfetivo} AS EmailPrincipal
        FROM core.pessoa p
        LEFT JOIN crm.pessoa_email_principal email_crm ON email_crm.pessoa_id = p.id
        """;

    private const string ClienteAtivo = """
        JOIN cadastro.cliente cl ON cl.pessoa_id = p.id
        WHERE cl.public_id = @clientePublicId AND p.deleted_at IS NULL
        """;

    private NpgsqlConnection Conectar() => new(configuration.GetConnectionString("DefaultConnection"));

    public async Task<ContatoEmailDto?> ObterAsync(Guid clientePublicId, CancellationToken ct)
    {
        await using var db = Conectar();
        return await db.QuerySingleOrDefaultAsync<ContatoEmailDto>(new CommandDefinition(
            $"{ConsultaEmail} {ClienteAtivo};", new { clientePublicId }, cancellationToken: ct));
    }

    public async Task<ContatoEmailDto?> AtualizarAsync(Guid clientePublicId, string? email, long usuario, CancellationToken ct)
    {
        email = Normalizar(email);
        await using var db = Conectar();
        var pessoaId = await ObterPessoaIdAsync(db, clientePublicId, ct);
        if (pessoaId is null) return null;

        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await BloquearAsync(db, tx, pessoaId.Value, ct);
        await GravarAsync(db, tx, pessoaId.Value, email, usuario, consultaId: null, ct);
        var atual = await LerAsync(db, pessoaId.Value, ct, tx);
        await tx.CommitAsync(ct);
        return atual;
    }

    internal static Task<ContatoEmailDto> LerAsync(NpgsqlConnection db, long pessoaId, CancellationToken ct,
        NpgsqlTransaction? tx = null) =>
        db.QuerySingleAsync<ContatoEmailDto>(new CommandDefinition($"{ConsultaEmail} WHERE p.id = @pessoaId;",
            new { pessoaId }, tx, cancellationToken: ct));

    internal static Task BloquearAsync(NpgsqlConnection db, NpgsqlTransaction tx, long pessoaId, CancellationToken ct) =>
        db.ExecuteAsync(new CommandDefinition("""
            SELECT pg_advisory_xact_lock(hashtextextended('crm.pessoa_email_principal:' || CAST(@pessoaId AS text), 0));
            """, new { pessoaId }, tx, cancellationToken: ct));

    internal static Task GravarAsync(NpgsqlConnection db, NpgsqlTransaction tx, long pessoaId, string? email,
        long usuario, Guid? consultaId, CancellationToken ct) =>
        email is null
            ? db.ExecuteAsync(new CommandDefinition("""
                UPDATE crm.pessoa_email_principal
                SET email = NULL, atualizado_em = now(), atualizado_por = @usuario, consulta_assertiva_id = NULL
                WHERE pessoa_id = @pessoaId AND email IS NOT NULL;
                """, new { pessoaId, usuario }, tx, cancellationToken: ct))
            : db.ExecuteAsync(new CommandDefinition("""
                INSERT INTO crm.pessoa_email_principal (pessoa_id, email, atualizado_por, consulta_assertiva_id)
                VALUES (@pessoaId, @email, @usuario, @consultaId)
                ON CONFLICT (pessoa_id) DO UPDATE
                SET email = excluded.email, atualizado_em = now(), atualizado_por = excluded.atualizado_por,
                    consulta_assertiva_id = excluded.consulta_assertiva_id
                WHERE pessoa_email_principal.email IS DISTINCT FROM excluded.email;
                """, new { pessoaId, email, usuario, consultaId }, tx, cancellationToken: ct));

    internal static string? Normalizar(string? email)
    {
        email = email?.Trim();
        if (string.IsNullOrEmpty(email)) return null;

        if (email.Length > 254 || email.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))
            || !MailAddress.TryCreate(email, out var endereco) || endereco.Address != email)
            throw new FormatException("Informe um e-mail válido.");

        return email;
    }

    internal static bool MesmoEmail(string? primeiro, string? segundo) =>
        string.Equals(primeiro?.Trim(), segundo?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static Task<long?> ObterPessoaIdAsync(NpgsqlConnection db, Guid clientePublicId, CancellationToken ct) =>
        db.QuerySingleOrDefaultAsync<long?>(new CommandDefinition($"SELECT p.id FROM core.pessoa p {ClienteAtivo};",
            new { clientePublicId }, cancellationToken: ct));
}
