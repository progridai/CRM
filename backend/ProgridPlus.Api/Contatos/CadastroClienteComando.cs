using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Contatos;

public sealed record CriarClienteRequest(string? TipoPessoa, string? Documento, string? Nome, string? DataNascimento,
    int? Sexo, string? Telefone, string? Email);

public sealed record ClienteCriadoDto(Guid ClientePublicId, long PessoaId, string Nome, string Documento);

internal sealed class ClienteJaCadastradoException(string mensagem) : Exception(mensagem);

public sealed partial class CadastroClienteComando(IConfiguration configuration, ILogger<CadastroClienteComando> logger)
{
    private static readonly TimeZoneInfo FusoCadastro = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public Task<ClienteCriadoDto> CriarAsync(CriarClienteRequest request, long usuarioId, CancellationToken ct) =>
        CriarAsync(request, usuarioId, null, ct);

    internal Task<ClienteCriadoDto> CriarPorWebhookAsync(CriarClienteRequest request, Guid tokenId, CancellationToken ct) =>
        CriarAsync(request, null, tokenId, ct);

    private async Task<ClienteCriadoDto> CriarAsync(CriarClienteRequest request, long? usuarioId, Guid? tokenId, CancellationToken ct)
    {
        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, FusoCadastro));
        var dados = Normalizar(request, hoje);
        await using var db = new NpgsqlConnection(configuration.GetConnectionString("DefaultConnection"));
        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);

        await IdentificadorCompartilhado.BloquearAsync(db, tx, IdentificadorCompartilhado.Pessoa, ct);
        var existente = await db.QuerySingleOrDefaultAsync<PessoaCadastrada>(new CommandDefinition("""
            SELECT p.nome AS Nome, EXISTS (SELECT 1 FROM cadastro.cliente c WHERE c.pessoa_id = p.id) AS EhCliente
            FROM core.pessoa p
            WHERE p.deleted_at IS NULL
                AND REGEXP_REPLACE(COALESCE(NULLIF(p.documento_principal_limpo, ''), p.documento_principal, ''), '\D', '', 'g') = @Documento
            ORDER BY EhCliente DESC, p.id
            LIMIT 1;
            """, new { dados.Documento }, tx, cancellationToken: ct));
        if (existente is not null)
            throw new ClienteJaCadastradoException(existente.EhCliente
                ? $"Já existe um cliente cadastrado com este CPF/CNPJ: {existente.Nome}."
                : "Este CPF/CNPJ já está cadastrado no WebApólice, mas não como cliente. Conclua o cadastro pelo WebApólice.");

        var statusId = await db.ExecuteScalarAsync<short?>(new CommandDefinition(
            "SELECT id FROM cadastro.cliente_status WHERE codigo = 'ATIVO';", transaction: tx, cancellationToken: ct))
            ?? throw new InvalidOperationException("O status ATIVO do cadastro compartilhado não está configurado.");

        var pessoa = await IdentificadorCompartilhado.ProximoAsync(db, tx, IdentificadorCompartilhado.Pessoa, ct);
        var nome = await db.QuerySingleAsync<string>(new CommandDefinition("""
            INSERT INTO core.pessoa (id, tipo_pessoa, nome, nome_normalizado, documento_principal, documento_principal_limpo,
                documento_valido, data_nascimento, sexo)
            VALUES (@Id, @TipoPessoa, @Nome, @NomeNormalizado, @Documento, @Documento, true, @Nascimento, @Sexo)
            RETURNING nome;
            """, new { pessoa.Id, dados.TipoPessoa, dados.Nome, NomeNormalizado = dados.Nome.ToUpperInvariant(),
                dados.Documento, dados.Nascimento, dados.Sexo }, tx, cancellationToken: ct));
        await pessoa.AvancarAsync(db, tx, pessoa.Id, ct);

        await IdentificadorCompartilhado.BloquearAsync(db, tx, IdentificadorCompartilhado.Cliente, ct);
        var cliente = await IdentificadorCompartilhado.ProximoAsync(db, tx, IdentificadorCompartilhado.Cliente, ct);
        var publicId = Guid.NewGuid();
        await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO cadastro.cliente (id, public_id, pessoa_id, status_id, falecido, created_at, updated_at)
            VALUES (@Id, @PublicId, @PessoaId, @StatusId, false, now(), now());
            """, new { cliente.Id, publicId, PessoaId = pessoa.Id, statusId }, tx, cancellationToken: ct));
        await cliente.AvancarAsync(db, tx, cliente.Id, ct);

        if (dados.Telefone is not null || dados.Email is not null)
        {
            await ContatoTelefoneComando.BloquearInclusoesAsync(db, tx, ct);
            if (dados.Telefone is not null)
            {
                var contato = await ContatoTelefoneComando.ProximoIdAsync(db, tx, ct);
                await ContatoTelefoneComando.InserirAsync(db, tx, pessoa.Id, contato.Id, dados.Telefone, ct);
                await contato.AvancarAsync(db, tx, contato.Id, ct);
            }
            if (dados.Email is not null)
                await ContatoEmailComando.GravarAsync(db, tx, pessoa.Id, dados.Email, ct);
        }

        await tx.CommitAsync(ct);
        logger.LogInformation("Cliente {ClienteId}, pessoa {PessoaId}, cadastrado. Usuário {UsuarioId}, tokenId {TokenId}.",
            cliente.Id, pessoa.Id, usuarioId, tokenId);
        return new ClienteCriadoDto(publicId, pessoa.Id, nome, dados.Documento);
    }

    internal static CadastroNormalizado Normalizar(CriarClienteRequest request, DateOnly hoje)
    {
        short tipo = request.TipoPessoa switch
        {
            "F" => 1,
            "J" => 2,
            _ => throw new ArgumentException("Selecione pessoa física ou jurídica."),
        };
        var documento = DocumentoCadastro.ApenasDigitos(request.Documento);
        if (!DocumentoCadastro.Valido(documento, tipo))
            throw new ArgumentException(tipo == 1 ? "Informe um CPF válido." : "Informe um CNPJ válido.");

        var nome = Espacos().Replace(request.Nome?.Trim() ?? "", " ");
        if (nome.Length == 0)
            throw new ArgumentException("Informe o nome.");
        if (nome.EnumerateRunes().Count() > 150)
            throw new ArgumentException("O nome deve ter no máximo 150 caracteres.");
        if (nome.Any(char.IsControl))
            throw new ArgumentException("O nome contém caracteres inválidos.");

        var campoData = tipo == 1 ? "nascimento" : "fundação";
        if (!DateOnly.TryParseExact(request.DataNascimento, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var nascimento) || nascimento < new DateOnly(1900, 1, 1) || nascimento > hoje)
            throw new ArgumentException($"Informe uma data de {campoData} válida, entre 1900 e hoje.");
        if (request.Sexo.HasValue && tipo == 2)
            throw new ArgumentException("Sexo só pode ser informado para pessoa física.");
        if (request.Sexo is not (null or 1 or 2))
            throw new ArgumentException("Selecione um sexo válido.");

        var telefone = string.IsNullOrWhiteSpace(request.Telefone) ? null : ContatoTelefoneComando.NormalizarPrincipal(request.Telefone);
        var email = ContatoEmailComando.Normalizar(request.Email);
        if (email?.EnumerateRunes().Count() > 150)
            throw new ArgumentException("O e-mail deve ter no máximo 150 caracteres.");

        return new(tipo, documento, nome, nascimento, (short?)request.Sexo, telefone, email);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();

    private sealed record PessoaCadastrada(string Nome, bool EhCliente);

    internal sealed record CadastroNormalizado(short TipoPessoa, string Documento, string Nome, DateOnly Nascimento,
        short? Sexo, ContatoTelefoneComando.TelefoneNormalizado? Telefone, string? Email);
}
