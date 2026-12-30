using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using ProgridPlus.Api.Contatos;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Data.Migrations;
using ProgridPlus.Api.Infraestrutura;
using ProgridPlus.Api.Webhooks;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class WebhookClientesTests
{
    private const string Webhook = "/api/webhooks/clientes";
    private const string Tokens = "/api/integracoes/webhooks/tokens";
    private const string MigrationId = "20261222120000_CriarWebhookTokens";
    private static readonly CriarClienteRequest Pessoa = new("F", "529.982.247-25", "Cliente Teste", "1990-01-01", null, null, null);
    private static readonly CriarClienteRequest Empresa = new("J", "11.222.333/0001-81", "Empresa Teste", "2010-05-20", null, null, null);

    [Fact]
    public void DescobreMigrationDoCrmEGeraSqlDeCriacaoEReversao()
    {
        using var db = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseNpgsql("Host=offline.invalid", pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm"))
            .Options);
        Assert.Contains(MigrationId, db.Database.GetMigrations());
        var migrador = db.GetService<IMigrator>();
        const string anterior = "20261217180000_CriarTiposAtividade";
        var sql = migrador.GenerateScript(anterior, MigrationId, MigrationsSqlGenerationOptions.Idempotent);
        Assert.Contains("CREATE TABLE crm.webhook_tokens", sql);
        Assert.Contains("token_hash bytea NOT NULL UNIQUE", sql);
        Assert.Contains("crm.__efmigrationshistory", sql);
        Assert.DoesNotContain("core.pessoa", sql);
        Assert.DoesNotContain("seguranca.usuario", sql);
        Assert.Contains("DROP TABLE crm.webhook_tokens", migrador.GenerateScript(MigrationId, anterior));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("invalido", null)]
    [InlineData(null, "Basic aGVsbG8=")]
    [InlineData(null, "Bearer JWT-DE-TESTE")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA",
        "Bearer BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB")]
    public async Task RecusaCredencialAusenteMalformadaOuAmbiguaAntesDeLerPayload(string? header, string? authorization)
    {
        await using var app = await CriarApiAsync();
        using var cliente = app.GetTestClient();
        using var pedido = new HttpRequestMessage(HttpMethod.Post, Webhook);
        if (header is not null) pedido.Headers.Add("X-Webhook-Token", header);
        if (authorization is not null) pedido.Headers.Add("Authorization", authorization);
        using var resposta = await cliente.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.True((await JsonAsync(resposta)).TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task GestaoExigeSessaoAdministrativaEValidaNome()
    {
        await using var app = await CriarApiAsync();
        using var anonimo = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Tokens)).StatusCode);
        using var usuario = app.GetTestClient();
        usuario.DefaultRequestHeaders.Add("X-Perfil-Teste", "operador");
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.GetAsync(Tokens)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.PostAsJsonAsync(Tokens, new { nome = "Serviço" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.DeleteAsync($"{Tokens}/{Guid.NewGuid()}")).StatusCode);
        using var admin = ClienteAdmin(app);
        using var invalido = await admin.PostAsJsonAsync(Tokens, new { nome = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        Assert.True((await JsonAsync(invalido)).TryGetProperty("traceId", out _));
    }

    [Theory]
    [InlineData("""{"tipoPessoa":"F","documento":"inválido"}""", 1)]
    [InlineData("""{"clientes":[null,42,{"sexo":[]}]}""", 3)]
    [InlineData("""[{"tipoPessoa":"J","documento":"inválido"}]""", 1)]
    [InlineData("""{"clientes":[]}""", 0)]
    public async Task ProcessaFormatosEIsolaItensInvalidos(string payload, int quantidade)
    {
        var contexto = new DefaultHttpContext();
        contexto.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())]));
        var controller = new WebhookClientesController(
            new CadastroClienteComando(new ConfigurationBuilder().Build(), NullLogger<CadastroClienteComando>.Instance),
            NullLogger<WebhookClientesController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = contexto },
        };
        using var json = JsonDocument.Parse(payload);
        var ok = Assert.IsType<OkObjectResult>(await controller.Cadastrar(json.RootElement, default));
        var corpo = JsonSerializer.SerializeToElement(ok.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(quantidade, corpo.GetProperty("total").GetInt32());
        Assert.Equal(quantidade, corpo.GetProperty("errosValidacao").GetInt32());
        Assert.All(corpo.GetProperty("resultados").EnumerateArray(), item =>
            Assert.Equal("erro_validacao", item.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task DevolveTraceIdQuandoOEnvelopeForInvalido()
    {
        var contexto = new DefaultHttpContext { TraceIdentifier = "trace-teste" };
        var controller = new WebhookClientesController(
            new CadastroClienteComando(new ConfigurationBuilder().Build(), NullLogger<CadastroClienteComando>.Instance),
            NullLogger<WebhookClientesController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = contexto },
        };
        using var json = JsonDocument.Parse("""{"clientes":{}}""");
        var erro = Assert.IsType<BadRequestObjectResult>(await controller.Cadastrar(json.RootElement, default));
        var problema = Assert.IsType<ProblemDetails>(erro.Value);
        Assert.Equal("trace-teste", problema.Extensions["traceId"]);
    }

    [WebhookPostgresFact]
    public async Task ValidaCicloDoTokenEReutilizaCadastroCompartilhadoComIdempotencia()
    {
        var conexao = Environment.GetEnvironmentVariable(WebhookPostgresFactAttribute.Variavel)!;
        var opcoes = new NpgsqlConnectionStringBuilder(conexao);
        Assert.Equal("crm_webhook_test", opcoes.Database);
        Assert.True(opcoes.Host is "localhost" or "127.0.0.1" or "::1"
            || opcoes.Host?.StartsWith("/tmp/crm-webhook-pg.", StringComparison.Ordinal) == true);
        await using var db = new NpgsqlConnection(conexao);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicial);
        try
        {
            foreach (var operacao in new CriarWebhookTokens().UpOperations.Cast<SqlOperation>())
                await db.ExecuteAsync(operacao.Sql);
            await using var app = await CriarApiAsync(conexao);
            using var admin = ClienteAdmin(app);
            using var integracao = app.GetTestClient();
            var tokenDesconhecido = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            using var invalido = await EnviarAsync(integracao, tokenDesconhecido, Pessoa);
            Assert.Equal(HttpStatusCode.Unauthorized, invalido.StatusCode);

            using var criacao = await admin.PostAsJsonAsync(Tokens, new { nome = "  Sincronizador VM Windows  " });
            Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
            Assert.True(criacao.Headers.CacheControl?.NoStore);
            var novo = await JsonAsync(criacao);
            var token = novo.GetProperty("token").GetString()!;
            var credencial = novo.GetProperty("credencial").Deserialize<WebhookTokenDto>(JsonSerializerOptions.Web)!;
            Assert.Equal("Sincronizador VM Windows", credencial.Nome);
            Assert.Equal(token[..8], credencial.Prefixo);
            Assert.Equal(42, credencial.CriadoPorUsuarioId);
            Assert.Equal(SHA256.HashData(Encoding.ASCII.GetBytes(token)), await db.QuerySingleAsync<byte[]>(
                "SELECT token_hash FROM crm.webhook_tokens WHERE id = @Id", credencial));
            var listagem = await admin.GetStringAsync(Tokens);
            Assert.DoesNotContain(token, listagem);
            Assert.DoesNotContain("token_hash", listagem);
            Assert.DoesNotContain("tokenHash", listagem);

            await db.ExecuteAsync("UPDATE crm.webhook_tokens SET escopo = 'outro' WHERE id = @Id", credencial);
            Assert.Equal(HttpStatusCode.Unauthorized, (await EnviarAsync(integracao, token, Pessoa)).StatusCode);
            await db.ExecuteAsync("UPDATE crm.webhook_tokens SET escopo = 'clientes' WHERE id = @Id", credencial);
            Assert.Null(await db.QuerySingleAsync<DateTime?>("SELECT ultimo_uso_em FROM crm.webhook_tokens"));

            using var primeiro = await EnviarAsync(integracao, token, Pessoa);
            Assert.Equal(HttpStatusCode.OK, primeiro.StatusCode);
            Assert.Equal(["criado"], Status(await JsonAsync(primeiro)));
            var ultimoUso = await db.QuerySingleAsync<DateTime>("SELECT ultimo_uso_em FROM crm.webhook_tokens");
            Assert.True(ultimoUso > default(DateTime));

            object[] lote = [Pessoa with { Documento = "52998224725" }, new { sexo = new[] { 1 } }, Empresa,
                Empresa with { Documento = "11222333000181" }, Pessoa with { Documento = "123" }];
            using var envio = await EnviarAsync(integracao, token, new { clientes = lote }, bearer: true);
            Assert.Equal(HttpStatusCode.OK, envio.StatusCode);
            var resumo = await JsonAsync(envio);
            Assert.Equal(["ja_existente", "erro_validacao", "criado", "ja_existente", "erro_validacao"], Status(resumo));
            Assert.Equal(5, resumo.GetProperty("total").GetInt32());
            Assert.Equal(1, resumo.GetProperty("criados").GetInt32());
            Assert.Equal(2, resumo.GetProperty("jaExistentes").GetInt32());
            Assert.Equal(2, resumo.GetProperty("errosValidacao").GetInt32());
            Assert.Equal(Enumerable.Range(0, 5), resumo.GetProperty("resultados").EnumerateArray()
                .Select(item => item.GetProperty("indice").GetInt32()));
            using var replay = await EnviarAsync(integracao, token, new[] { Pessoa, Empresa });
            Assert.Equal(["ja_existente", "ja_existente"], Status(await JsonAsync(replay)));
            Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM core.pessoa JOIN cadastro.cliente c ON c.pessoa_id = pessoa.id"));
            Assert.True(await db.QuerySingleAsync<DateTime>("SELECT ultimo_uso_em FROM crm.webhook_tokens") >= ultimoUso);

            using var corpoInvalido = await EnviarAsync(integracao, token, new { clientes = "inválido" });
            Assert.Equal(HttpStatusCode.BadRequest, corpoInvalido.StatusCode);
            Assert.True((await JsonAsync(corpoInvalido)).TryGetProperty("traceId", out _));

            using var revogacao = await admin.DeleteAsync($"{Tokens}/{credencial.Id}");
            Assert.Equal(HttpStatusCode.OK, revogacao.StatusCode);
            var revogado = (await revogacao.Content.ReadFromJsonAsync<WebhookTokenDto>())!;
            Assert.False(revogado.Ativo);
            Assert.NotNull(revogado.RevogadoEm);
            using var repetida = await admin.DeleteAsync($"{Tokens}/{credencial.Id}");
            Assert.Equal(revogado.RevogadoEm, (await repetida.Content.ReadFromJsonAsync<WebhookTokenDto>())!.RevogadoEm);
            Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"{Tokens}/{Guid.NewGuid()}")).StatusCode);
            using var recusado = await EnviarAsync(integracao, token, Pessoa, bearer: true);
            Assert.Equal(HttpStatusCode.Unauthorized, recusado.StatusCode);
            Assert.Equal(revogado.UltimoUsoEm, await db.QuerySingleAsync<DateTime?>("SELECT ultimo_uso_em FROM crm.webhook_tokens"));
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro CASCADE;");
        }
    }

    private static async Task<WebApplication> CriarApiAsync(string conexao = "")
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Configuration["ConnectionStrings:DefaultConnection"] = conexao;
        builder.Services.AddControllers().AddApplicationPart(typeof(WebhookClientesController).Assembly);
        builder.Services.AddProblemDetails();
        builder.Services.AddScoped<CadastroClienteComando>();
        builder.Services.AddScoped<WebhookTokens>();
        builder.Services.AddAuthentication("teste")
            .AddScheme<AuthenticationSchemeOptions, AuthTeste>("teste", _ => { })
            .AddScheme<AuthenticationSchemeOptions, WebhookClientesAutenticacao>(WebhookClientesAutenticacao.NomeEsquema, _ => { });
        builder.Services.AddAuthorization(opcoes =>
        {
            opcoes.AddPolicy("Administrador", politica => politica.RequireRole("admin"));
            opcoes.AddPolicy(WebhookClientesAutenticacao.NomeEsquema, politica =>
                politica.AddAuthenticationSchemes(WebhookClientesAutenticacao.NomeEsquema).RequireAuthenticatedUser());
        });
        var app = builder.Build();
        app.UseStatusCodePages(ErrosApi.ResponderStatusAsync);
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private static HttpClient ClienteAdmin(WebApplication app)
    {
        var cliente = app.GetTestClient();
        cliente.DefaultRequestHeaders.Add("X-Perfil-Teste", "admin");
        return cliente;
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, string token, object payload, bool bearer = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Webhook) { Content = JsonContent.Create(payload) };
        if (bearer) request.Headers.Authorization = new("Bearer", token);
        else request.Headers.Add("X-Webhook-Token", token);
        return await cliente.SendAsync(request);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage resposta) =>
        await resposta.Content.ReadFromJsonAsync<JsonElement>();

    private static string[] Status(JsonElement corpo) =>
        corpo.GetProperty("resultados").EnumerateArray().Select(item => item.GetProperty("status").GetString()!).ToArray();

    private sealed class AuthTeste(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Perfil-Teste", out var perfil))
                return Task.FromResult(AuthenticateResult.NoResult());

            Context.Items["UsuarioId"] = 42L;
            var identidade = new ClaimsIdentity([new Claim(ClaimTypes.Role, perfil.ToString())], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidade), Scheme.Name)));
        }
    }

    private const string SchemaInicial = """
        CREATE SCHEMA crm;
        CREATE SCHEMA core;
        CREATE SCHEMA cadastro;
        CREATE TABLE core.pessoa (
            id bigserial PRIMARY KEY, tipo_pessoa smallint NOT NULL, nome text NOT NULL, nome_normalizado text NOT NULL,
            documento_principal text NOT NULL, documento_principal_limpo text NOT NULL UNIQUE, documento_valido boolean NOT NULL,
            data_nascimento date NOT NULL, sexo smallint, deleted_at timestamptz
        );
        CREATE TABLE cadastro.cliente_status (id smallint PRIMARY KEY, codigo text UNIQUE NOT NULL);
        INSERT INTO cadastro.cliente_status VALUES (1, 'ATIVO');
        CREATE TABLE cadastro.cliente (
            id bigserial PRIMARY KEY, public_id uuid NOT NULL UNIQUE, pessoa_id bigint NOT NULL REFERENCES core.pessoa,
            status_id smallint REFERENCES cadastro.cliente_status, falecido boolean NOT NULL,
            created_at timestamptz NOT NULL, updated_at timestamptz NOT NULL
        );
        """;
}

internal sealed class WebhookPostgresFactAttribute : FactAttribute
{
    internal const string Variavel = "CRM_WEBHOOK_TEST_PG";

    public WebhookPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variavel)))
            Skip = $"Configure {Variavel} para um PostgreSQL local com o banco descartável crm_webhook_test vazio.";
    }
}
