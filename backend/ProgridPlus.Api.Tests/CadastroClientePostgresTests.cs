using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using ProgridPlus.Api.Contatos;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class CadastroClientePostgresTests
{
    [PostgresLocalFact]
    public async Task PersisteCadastroEContatosESinalizaDocumentoDuplicado()
    {
        var conexao = Environment.GetEnvironmentVariable("CRM_TEST_PG")!;
        var builder = new NpgsqlConnectionStringBuilder(conexao);
        Assert.True(builder.Host is "localhost" or "127.0.0.1" or "::1", "CRM_TEST_PG deve apontar para o PostgreSQL local de testes.");
        await using var db = new NpgsqlConnection(conexao);
        await db.OpenAsync();
        var configuracao = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = conexao }).Build();
        var comando = new CadastroClienteComando(configuracao, NullLogger<CadastroClienteComando>.Instance);
        var request = new CriarClienteRequest("F", GerarCpf(), "  PESSOA   TESTE CRM  ", "1990-01-01", 1,
            "(11) 91234-5678", "Teste.Cadastro@Example.test");
        ClienteCriadoDto? cliente = null;
        try
        {
            cliente = await comando.CriarAsync(request, 1, CancellationToken.None);
            var cadastro = await db.QuerySingleAsync<(string Nome, string Documento, string Status, bool DocumentoValido)>("""
                SELECT p.nome, p.documento_principal_limpo, s.codigo, p.documento_valido
                FROM core.pessoa p JOIN cadastro.cliente c ON c.pessoa_id = p.id
                JOIN cadastro.cliente_status s ON s.id = c.status_id
                WHERE p.id = @PessoaId AND c.public_id = @ClientePublicId;
                """, cliente);
            Assert.Equal((cliente.Nome, cliente.Documento, "ATIVO", true), cadastro);

            var contatos = (await db.QueryAsync<(string Tipo, string Normalizado, bool Principal)>("""
                SELECT tipo_contato, valor_normalizado, principal FROM core.pessoa_contato WHERE pessoa_id = @PessoaId AND ativo;
                """, cliente)).ToArray();
            Assert.Equal(2, contatos.Length);
            Assert.Contains(("CELULAR", "11912345678", true), contatos);
            Assert.Contains(("EMAIL", "teste.cadastro@example.test", true), contatos);
            Assert.True(await db.ExecuteScalarAsync<bool>("""
                SELECT (SELECT last_value FROM core.pessoa_id_seq) >= @PessoaId
                    AND (SELECT last_value FROM cadastro.cliente_id_seq) >=
                        (SELECT id FROM cadastro.cliente WHERE public_id = @ClientePublicId)
                    AND (SELECT last_value FROM core.pessoa_contato_id_seq) >=
                        (SELECT MAX(id) FROM core.pessoa_contato WHERE pessoa_id = @PessoaId);
                """, cliente));
            await Assert.ThrowsAsync<ClienteJaCadastradoException>(() => comando.CriarAsync(request, 1, CancellationToken.None));
        }
        finally
        {
            if (cliente is not null)
                await db.ExecuteAsync("""
                    DELETE FROM core.pessoa_contato WHERE pessoa_id = @PessoaId;
                    DELETE FROM cadastro.cliente WHERE public_id = @ClientePublicId;
                    DELETE FROM core.pessoa WHERE id = @PessoaId;
                    """, cliente);
        }
    }

    private static string GerarCpf()
    {
        var prefixo = RandomNumberGenerator.GetInt32(100_000_000, 1_000_000_000).ToString(CultureInfo.InvariantCulture);
        return Enumerable.Range(0, 100).Select(sufixo => FormattableString.Invariant($"{prefixo}{sufixo:D2}"))
            .First(cpf => DocumentoCadastro.Valido(cpf, 1));
    }
}

internal sealed class PostgresLocalFactAttribute : FactAttribute
{
    public PostgresLocalFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CRM_TEST_PG")))
            Skip = "Configure CRM_TEST_PG para um PostgreSQL local descartável com o schema do WebApólice.";
    }
}
