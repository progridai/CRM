using System.Net.Mail;
using System.Text.Json.Serialization;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Contatos;

public sealed record ContatoEmailDto(string? EmailCrm, string? EmailPrincipal);
public sealed record AtualizarEmailRequest([property: JsonRequired] string? Email);

public sealed class ContatoEmailComando(IConfiguration configuration, ILogger<ContatoEmailComando> logger)
{
    private const string EmailAtivo = "UPPER(tipo_contato) = 'EMAIL' AND ativo = true";

    // A ficha do negócio, a edição e a Assertiva leem o mesmo e-mail compartilhado.
    internal const string EmailEfetivo = """
        (
            SELECT BTRIM(pc.valor)
            FROM core.pessoa_contato pc
            WHERE pc.pessoa_id = p.id
              AND UPPER(pc.tipo_contato) = 'EMAIL'
              AND pc.ativo = true
              AND NULLIF(BTRIM(pc.valor), '') IS NOT NULL
            ORDER BY pc.principal DESC NULLS LAST, pc.id
            LIMIT 1
        )
        """;

    private const string ClienteAtivo = """
        JOIN cadastro.cliente cl ON cl.pessoa_id = p.id
        WHERE cl.public_id = @clientePublicId AND p.deleted_at IS NULL
        """;

    private NpgsqlConnection Conectar() => new(configuration.GetConnectionString("DefaultConnection"));

    public async Task<ContatoEmailDto?> ObterAsync(Guid clientePublicId, CancellationToken ct)
    {
        await using var db = Conectar();
        return await db.QuerySingleOrDefaultAsync<ContatoEmailDto>(new CommandDefinition($"""
            SELECT email AS EmailCrm, email AS EmailPrincipal
            FROM (SELECT {EmailEfetivo} AS email FROM core.pessoa p {ClienteAtivo}) contato;
            """, new { clientePublicId }, cancellationToken: ct));
    }

    public async Task<ContatoEmailDto?> AtualizarAsync(Guid clientePublicId, string? email, long usuario, CancellationToken ct)
    {
        email = Normalizar(email);
        await using var db = Conectar();
        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        long? pessoaId;
        string? atual;
        try
        {
            pessoaId = await db.QuerySingleOrDefaultAsync<long?>(new CommandDefinition(
                $"SELECT p.id FROM core.pessoa p {ClienteAtivo};", new { clientePublicId }, tx, cancellationToken: ct));
            if (pessoaId is null) return null;

            // Serializa também a remoção com inclusões concorrentes, mesmo se ainda não houver e-mail.
            await ContatoTelefoneComando.BloquearInclusoesAsync(db, tx, ct);
            await GravarAsync(db, tx, pessoaId.Value, email, ct);
            atual = await LerAsync(db, pessoaId.Value, ct, tx);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }

        logger.LogInformation("E-mail do contato {PessoaId} atualizado pelo usuário {UsuarioId}.", pessoaId, usuario);
        return new(atual, atual);
    }

    internal static Task<string?> LerAsync(NpgsqlConnection db, long pessoaId, CancellationToken ct,
        NpgsqlTransaction? tx = null) =>
        db.ExecuteScalarAsync<string?>(new CommandDefinition($"""
            SELECT {EmailEfetivo} FROM core.pessoa p WHERE p.id = @pessoaId;
            """, new { pessoaId }, tx, cancellationToken: ct));

    // O chamador mantém o mesmo lock de tabela usado pela inclusão dos telefones.
    internal static async Task GravarAsync(NpgsqlConnection db, NpgsqlTransaction tx, long pessoaId, string? email,
        CancellationToken ct)
    {
        if (email is null)
        {
            await db.ExecuteAsync(new CommandDefinition($"""
                UPDATE core.pessoa_contato
                SET ativo = false, principal = false
                WHERE pessoa_id = @pessoaId AND {EmailAtivo};
                """, new { pessoaId }, tx, cancellationToken: ct));
            return;
        }

        var ativos = await db.QueryAsync<EmailExistente>(new CommandDefinition($"""
            SELECT id, valor, valor_normalizado AS ValorNormalizado, observacao
            FROM core.pessoa_contato
            WHERE pessoa_id = @pessoaId AND {EmailAtivo}
            ORDER BY principal DESC NULLS LAST, id
            FOR UPDATE;
            """, new { pessoaId }, tx, cancellationToken: ct));
        var existente = EncontrarEmailAtivo(ativos, email);
        var reserva = existente is null ? await ContatoTelefoneComando.ProximoIdAsync(db, tx, ct) : null;
        var id = existente?.Id ?? reserva!.Id;
        var valorNormalizado = email.ToLowerInvariant();

        await db.ExecuteAsync(new CommandDefinition($"""
            UPDATE core.pessoa_contato
            SET principal = false
            WHERE pessoa_id = @pessoaId AND {EmailAtivo} AND id <> @id AND principal IS DISTINCT FROM false;
            """, new { pessoaId, id }, tx, cancellationToken: ct));

        if (existente is null)
        {
            await db.ExecuteAsync(new CommandDefinition("""
                INSERT INTO core.pessoa_contato (id, pessoa_id, tipo_contato, valor, valor_normalizado, principal, observacao, ativo, created_at)
                VALUES (@id, @pessoaId, 'EMAIL', @email, @valorNormalizado, true, NULL, true, now());
                """, new { id, pessoaId, email, valorNormalizado }, tx, cancellationToken: ct));
            await reserva!.AvancarAsync(db, tx, id, ct);
            return;
        }

        await db.ExecuteAsync(new CommandDefinition($"""
            UPDATE core.pessoa_contato
            SET tipo_contato = 'EMAIL', valor = @email, valor_normalizado = @valorNormalizado,
                principal = true, observacao = @Observacao, ativo = true
            WHERE id = @id AND pessoa_id = @pessoaId AND {EmailAtivo};
            """, new { id, pessoaId, email, valorNormalizado, existente.Observacao }, tx, cancellationToken: ct));
    }

    internal static EmailExistente? EncontrarEmailAtivo(IEnumerable<EmailExistente> ativos, string email) =>
        ativos.FirstOrDefault(item => MesmoEmail(string.IsNullOrWhiteSpace(item.Valor) ? item.ValorNormalizado : item.Valor, email));

    internal sealed record EmailExistente(long Id, string? Valor, string? ValorNormalizado, string? Observacao);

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
}
