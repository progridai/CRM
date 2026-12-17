using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Data.Migrations;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SisnetsulWebhookTests : IDisposable
{
    private const string VariavelToken = "SISNETSUL_WEBHOOK_TOKEN";
    private const string Token = "token-de-teste";
    private const string Rota = "/api/integracoes/sisnetsul/webhook";
    private readonly string? _tokenAnterior = Environment.GetEnvironmentVariable(VariavelToken);

    [Theory]
    [InlineData(null, Token)]
    [InlineData(" ", Token)]
    [InlineData(Token, "token-de-falha")]
    [InlineData(Token, null)]
    public async Task RejeitaSemConfiguracaoOuSemTokenValido(string? tokenConfigurado, string? tokenEnviado)
    {
        Environment.SetEnvironmentVariable(VariavelToken, tokenConfigurado);
        await using var app = await IniciarApi();
        using var client = app.GetTestClient();
        var url = tokenEnviado is null ? Rota : $"{Rota}?token={tokenEnviado}";
        using var response = await client.PostAsync(url, new StringContent("{}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await using var scope = app.Services.CreateAsyncScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<CrmDbContext>()
            .Set<SisnetsulWebhookEvento>().ToListAsync());
    }

    [Theory]
    [InlineData(true, "{\"evento\":[1,true,null]}", false)]
    [InlineData(false, "{\"evento\":[1,true,null]}", false)]
    [InlineData(false, "  falha de integração\r\n", true)]
    [InlineData(true, "", true)]
    public async Task GravaPayloadEHeadersPermitidos(bool viaQuery, string corpo, bool raw)
    {
        Environment.SetEnvironmentVariable(VariavelToken, Token);
        await using var app = await IniciarApi();
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, viaQuery ? $"{Rota}?token={Token}" : Rota)
        {
            Content = new StringContent(corpo, Encoding.UTF8, raw ? "application/json" : "application/octet-stream"),
        };
        request.Headers.Add("User-Agent", "Sisnetsul-Teste");
        request.Headers.Add("Cookie", "sessao=teste");
        request.Headers.Add("Authorization", "Bearer teste");
        request.Headers.Add("X-Webhook-Token", viaQuery ? "ignorado" : Token);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"ok\":true}", await response.Content.ReadAsStringAsync());
        await using var scope = app.Services.CreateAsyncScope();
        var evento = await scope.ServiceProvider.GetRequiredService<CrmDbContext>()
            .Set<SisnetsulWebhookEvento>().SingleAsync();
        if (raw)
        {
            using var payload = JsonDocument.Parse(evento.Payload);
            var propriedade = Assert.Single(payload.RootElement.EnumerateObject());
            Assert.Equal("raw", propriedade.Name);
            Assert.Equal(corpo, propriedade.Value.GetString());
        }
        else
        {
            Assert.Equal(corpo, evento.Payload);
        }

        Assert.False(evento.Processado);
        using var headers = JsonDocument.Parse(evento.Headers!);
        Assert.Equal("Sisnetsul-Teste", headers.RootElement.GetProperty("user-agent").GetString());
        Assert.Equal(request.Content.Headers.ContentType!.ToString(), headers.RootElement.GetProperty("content-type").GetString());
        Assert.All(headers.RootElement.EnumerateObject(), header =>
            Assert.Contains(header.Name, new[] { "content-type", "user-agent", "content-length" }));
    }

    [Fact]
    public void MigrationCriaApenasATabelaDoWebhookComBigserial()
    {
        var migration = new CriarSisnetsulWebhookEvento();
        var tabela = Assert.IsType<CreateTableOperation>(Assert.Single(migration.UpOperations));
        Assert.Equal("crm", tabela.Schema);
        Assert.Equal("sisnetsul_webhook_evento", tabela.Name);

        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseNpgsql("Host=localhost;Database=crm_teste")
            .Options;
        using var db = new CrmDbContext(options);
        var sql = db.GetService<IMigrator>().GenerateScript(
            "20261209130000_AdicionarExclusaoLogicaAtividade", "20261217120000_CriarSisnetsulWebhookEvento");
        Assert.Contains("CREATE TABLE crm.sisnetsul_webhook_evento", sql);
        Assert.Contains("id bigserial", sql);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejeitaCorpoAcimaDoLimite(bool semContentLength)
    {
        Environment.SetEnvironmentVariable(VariavelToken, Token);
        await using var app = await IniciarApi();
        using var client = app.GetTestClient();
        var bytes = new byte[1024 * 1024 + 1];
        using HttpContent content = semContentLength ? new CorpoSemContentLength(bytes) : new ByteArrayContent(bytes);
        using var response = await client.PostAsync($"{Rota}?token={Token}", content);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        await using var scope = app.Services.CreateAsyncScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<CrmDbContext>()
            .Set<SisnetsulWebhookEvento>().ToListAsync());
    }

    [Fact]
    public void MigrationDeProcessamentoGeraSqlSomenteNoSchemaCrm()
    {
        const string anterior = "20261217120000_CriarSisnetsulWebhookEvento";
        const string atual = "20261217160000_ProcessarWebhookSisnetsul";
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseNpgsql("Host=localhost;Database=crm_teste")
            .Options;
        using var db = new CrmDbContext(options);
        var migrador = db.GetService<IMigrator>();
        var subida = migrador.GenerateScript(anterior, atual);
        var descida = migrador.GenerateScript(atual, anterior);

        Assert.Contains("CREATE TABLE crm.whatsapp_resposta_alerta", subida);
        Assert.Contains("UNIQUE (webhook_evento_id, negocio_id)", subida);
        Assert.Contains("ALTER TABLE crm.sisnetsul_webhook_evento ADD COLUMN chave_evento", subida);
        Assert.Contains("'whatsapp_resposta', 'whatsapp_encerramento'", subida);
        Assert.Contains("DROP TABLE crm.whatsapp_resposta_alerta", descida);
        Assert.DoesNotContain("core.", subida + descida);
        Assert.DoesNotContain("seguranca.", subida + descida);
    }

    [Fact]
    public async Task EntregaContinuaOkQuandoProcessamentoFalhaAposSalvarBruto()
    {
        Environment.SetEnvironmentVariable(VariavelToken, Token);
        await using var app = await IniciarApi(falhaProcessamento: true);
        using var client = app.GetTestClient();
        using var response = await client.PostAsync($"{Rota}?token={Token}", new StringContent("{}"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var scope = app.Services.CreateAsyncScope();
        var evento = await scope.ServiceProvider.GetRequiredService<CrmDbContext>()
            .Set<SisnetsulWebhookEvento>().SingleAsync();
        Assert.False(evento.Processado);
        Assert.Equal("{}", evento.Payload);
    }

    public void Dispose() => Environment.SetEnvironmentVariable(VariavelToken, _tokenAnterior);

    private static async Task<WebApplication> IniciarApi(bool falhaProcessamento = false)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Services.AddControllers().AddApplicationPart(typeof(SisnetsulWebhookController).Assembly);
        var banco = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<CrmDbContext>(options => options.UseInMemoryDatabase(banco));
        if (falhaProcessamento)
        {
            builder.Configuration["ConnectionStrings:DefaultConnection"] = "";
            builder.Services.AddSingleton<SisnetsulProcessadorWebhook>();
        }
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorization(options => options.FallbackPolicy =
            new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private sealed class CorpoSemContentLength(byte[] bytes) : ByteArrayContent(bytes)
    {
        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
