using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Contatos;

/// <summary>
/// Mantém os telefones compartilhados com o WebAPolice em core.pessoa_contato.
/// Remoções são lógicas (ativo=false) para preservar o histórico da origem.
/// </summary>
public sealed partial class ContatoTelefoneComando
{
    private static readonly HashSet<string> TiposPermitidos =
        new(StringComparer.OrdinalIgnoreCase) { "CELULAR", "TELEFONE" };

    private readonly string _connectionString;
    private readonly ILogger<ContatoTelefoneComando> _logger;

    public ContatoTelefoneComando(
        IConfiguration configuration,
        ILogger<ContatoTelefoneComando> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing DefaultConnection string");
        _logger = logger;
    }

    public async Task AtualizarAsync(
        long pessoaId,
        AtualizarTelefonesRequest request,
        long usuarioId,
        CancellationToken ct = default)
    {
        var inputs = request.Telefones ?? [];
        if (inputs.Count > 10)
            throw new ArgumentException("É possível cadastrar no máximo 10 telefones por contato.");

        var telefones = Normalizar(inputs);

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            var pessoaExiste = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM cadastro.cliente cl
                    INNER JOIN core.pessoa p ON p.id = cl.pessoa_id
                    WHERE p.id = @pessoaId
                      AND p.deleted_at IS NULL
                );
                """,
                new { pessoaId },
                transaction,
                cancellationToken: ct));

            if (!pessoaExiste)
                throw new InvalidOperationException("Contato não encontrado.");

            // Serializa inclusões com os INSERTs por identity do cadastro compartilhado.
            if (telefones.Any(t => t.Id is null))
                await BloquearInclusoesAsync(connection, transaction, ct);

            var existentes = (await connection.QueryAsync<TelefoneExistente>(new CommandDefinition(
                """
                SELECT id AS Id
                FROM core.pessoa_contato
                WHERE pessoa_id = @pessoaId
                  AND UPPER(tipo_contato) IN ('CELULAR', 'TELEFONE')
                  AND ativo = true
                FOR UPDATE;
                """,
                new { pessoaId },
                transaction,
                cancellationToken: ct))).ToList();

            var idsExistentes = existentes.Select(t => t.Id).ToHashSet();
            var idsRecebidos = telefones.Where(t => t.Id.HasValue).Select(t => t.Id!.Value).ToArray();

            if (idsRecebidos.Any(id => !idsExistentes.Contains(id)))
                throw new ArgumentException("Um dos telefones informados não pertence a este contato.");

            // Telefones omitidos pelo formulário são desativados, nunca apagados fisicamente.
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE core.pessoa_contato
                SET ativo = false,
                    principal = false
                WHERE pessoa_id = @pessoaId
                  AND UPPER(tipo_contato) IN ('CELULAR', 'TELEFONE')
                  AND ativo = true
                  AND NOT (id = ANY(@idsRecebidos));
                """,
                new { pessoaId, idsRecebidos },
                transaction,
                cancellationToken: ct));

            // Garante apenas um principal entre CELULAR/TELEFONE sem alterar e-mail principal.
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE core.pessoa_contato
                SET principal = false
                WHERE pessoa_id = @pessoaId
                  AND UPPER(tipo_contato) IN ('CELULAR', 'TELEFONE')
                  AND ativo = true;
                """,
                new { pessoaId },
                transaction,
                cancellationToken: ct));

            foreach (var telefone in telefones.Where(t => t.Id.HasValue))
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE core.pessoa_contato
                    SET tipo_contato = @tipo,
                        valor = @valor,
                        valor_normalizado = @valorNormalizado,
                        principal = @principal,
                        observacao = @observacao,
                        ativo = true
                    WHERE id = @id
                      AND pessoa_id = @pessoaId;
                    """,
                    new
                    {
                        id = telefone.Id,
                        pessoaId,
                        telefone.Tipo,
                        telefone.Valor,
                        telefone.ValorNormalizado,
                        telefone.Principal,
                        telefone.Observacao
                    },
                    transaction,
                    cancellationToken: ct));
            }

            var novos = telefones.Where(t => t.Id is null).ToArray();
            if (novos.Length > 0)
            {
                var reserva = await ProximoIdAsync(connection, transaction, ct);
                for (var i = 0; i < novos.Length; i++)
                    await InserirAsync(connection, transaction, pessoaId, reserva.Id + i, novos[i], ct);
                await reserva.AvancarAsync(connection, transaction, reserva.Id + novos.Length - 1, ct);
            }

            await transaction.CommitAsync(ct);
            _logger.LogInformation(
                "Telefones do contato {PessoaId} atualizados pelo usuário {UsuarioId}: {Quantidade} ativo(s).",
                pessoaId,
                usuarioId,
                telefones.Count);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    internal async Task<long?> AdicionarAssertivaAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        long pessoaId, string numero, string tipo, CancellationToken ct)
    {
        await BloquearInclusoesAsync(connection, transaction, ct);
        var existentes = (await connection.QueryAsync<string>(new CommandDefinition("""
            SELECT COALESCE(NULLIF(valor_normalizado, ''), valor, '') FROM core.pessoa_contato
            WHERE pessoa_id = @pessoaId AND ativo AND UPPER(tipo_contato) IN ('CELULAR', 'TELEFONE');
            """, new { pessoaId }, transaction, cancellationToken: ct))).AsList();

        if (existentes.Any(valor => Assertiva.AssertivaClient.NormalizarTelefone(valor) == numero))
            return null;
        if (existentes.Count >= 10)
            throw new Assertiva.AssertivaFalha(422, "limite_telefones", "O cadastro já tem o máximo de 10 telefones ativos.");

        var telefone = Normalizar([new TelefoneInput(null, tipo, numero, true)]).Single()
            with { Principal = existentes.Count == 0 };
        var reserva = await ProximoIdAsync(connection, transaction, ct);
        await InserirAsync(connection, transaction, pessoaId, reserva.Id, telefone, ct);
        await reserva.AvancarAsync(connection, transaction, reserva.Id, ct);
        return reserva.Id;
    }

    internal static Task BloquearInclusoesAsync(NpgsqlConnection db, NpgsqlTransaction tx, CancellationToken ct) =>
        IdentificadorCompartilhado.BloquearAsync(db, tx, IdentificadorCompartilhado.Contato, ct);

    internal static Task<IdentificadorCompartilhado.Reserva> ProximoIdAsync(NpgsqlConnection db, NpgsqlTransaction tx, CancellationToken ct) =>
        IdentificadorCompartilhado.ProximoAsync(db, tx, IdentificadorCompartilhado.Contato, ct);

    internal static Task InserirAsync(NpgsqlConnection db, NpgsqlTransaction tx, long pessoaId, long id,
        TelefoneNormalizado telefone, CancellationToken ct) =>
        db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO core.pessoa_contato (id, pessoa_id, tipo_contato, valor, valor_normalizado, principal, observacao, ativo, created_at)
            VALUES (@id, @pessoaId, @Tipo, @Valor, @ValorNormalizado, @Principal, @Observacao, true, now());
            """, new { id, pessoaId, telefone.Tipo, telefone.Valor, telefone.ValorNormalizado, telefone.Principal, telefone.Observacao },
            tx, cancellationToken: ct));

    internal static TelefoneNormalizado NormalizarPrincipal(string valor)
    {
        var numero = ApenasDigitos().Replace(valor, string.Empty);
        var tipo = numero.Length == 11 && numero[2] == '9' ? "CELULAR" : "TELEFONE";
        return Normalizar([new TelefoneInput(null, tipo, numero, true)]).Single();
    }

    private static List<TelefoneNormalizado> Normalizar(IReadOnlyList<TelefoneInput> inputs)
    {
        var idsDuplicados = inputs
            .Where(t => t.Id.HasValue)
            .GroupBy(t => t.Id)
            .Any(g => g.Count() > 1);
        if (idsDuplicados)
            throw new ArgumentException("A lista contém telefones duplicados.");

        if (inputs.Count > 0 && inputs.Count(t => t.Principal) != 1)
            throw new ArgumentException("Selecione exatamente um telefone principal.");

        var resultado = new List<TelefoneNormalizado>(inputs.Count);
        var numeros = new HashSet<string>(StringComparer.Ordinal);

        foreach (var input in inputs)
        {
            var tipo = input.Tipo?.Trim().ToUpperInvariant() ?? string.Empty;
            if (!TiposPermitidos.Contains(tipo))
                throw new ArgumentException("O tipo deve ser CELULAR ou TELEFONE.");

            var normalizado = ApenasDigitos().Replace(input.Valor ?? string.Empty, string.Empty);
            if (normalizado.Length is < 8 or > 13)
                throw new ArgumentException("Informe um telefone válido com DDD.");
            if (!numeros.Add(normalizado))
                throw new ArgumentException("O mesmo telefone foi informado mais de uma vez.");

            var observacao = input.Observacao?.Trim();
            if (observacao is not null && observacao.EnumerateRunes().Count() > 500)
                throw new ArgumentException("A observação do telefone deve ter no máximo 500 caracteres.");

            resultado.Add(new TelefoneNormalizado(
                input.Id,
                tipo,
                Formatar(normalizado),
                normalizado,
                input.Principal,
                string.IsNullOrEmpty(observacao) ? null : observacao));
        }

        return resultado;
    }

    private static string Formatar(string numero) => numero.Length switch
    {
        8 => $"{numero[..4]}-{numero[4..]}",
        9 => $"{numero[..5]}-{numero[5..]}",
        10 => $"({numero[..2]}) {numero[2..6]}-{numero[6..]}",
        11 => $"({numero[..2]}) {numero[2..7]}-{numero[7..]}",
        12 when numero.StartsWith("55") => $"+55 ({numero[2..4]}) {numero[4..8]}-{numero[8..]}",
        13 when numero.StartsWith("55") => $"+55 ({numero[2..4]}) {numero[4..9]}-{numero[9..]}",
        _ => numero
    };

    [GeneratedRegex("\\D")]
    private static partial Regex ApenasDigitos();

    internal sealed record TelefoneNormalizado(
        long? Id,
        string Tipo,
        string Valor,
        string ValorNormalizado,
        bool Principal,
        string? Observacao);

    private sealed class TelefoneExistente
    {
        public long Id { get; init; }
    }
}
