using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Infraestrutura;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SisnetsulErrosHttpTests
{
    private const string Rota = "/api/whatsapp/sisnetsul";
    private const string Origem = "https://crm.exemplo.test";
    private const string MensagemInterna = "Dados técnicos e credencial-ficticia";

    [Fact]
    public async Task ExcecaoDoGetEscapaDoPipelineSemTratamento()
    {
        await using var app = await IniciarAsync(PostgresErrorCodes.UndefinedTable, tratarErros: false);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", Origem);

        await Assert.ThrowsAsync<PostgresException>(() => client.GetAsync(Rota));
    }

    [Theory]
    [InlineData(PostgresErrorCodes.UndefinedTable, "migrations do schema crm")]
    [InlineData(PostgresErrorCodes.UndefinedColumn, "migrations do schema crm")]
    [InlineData(PostgresErrorCodes.InsufficientPrivilege, "permissões da API")]
    public async Task FalhaNoGetRetornaProblemDetailsComCorsETraceId(string sqlState, string detalhe)
    {
        await using var app = await IniciarAsync(sqlState);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", Origem);
        using var response = await client.GetAsync(Rota);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(Origem, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(503, problem.Status);
        Assert.Contains(detalhe, problem.Detail);
        Assert.False(string.IsNullOrWhiteSpace(problem.Extensions["traceId"]?.ToString()));
        var corpo = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("credencial-ficticia", corpo);
        Assert.DoesNotContain("PostgresException", corpo);
    }

    [Fact]
    public async Task ErroInesperadoRetorna500CorsEMensagemGenerica()
    {
        await using var app = await IniciarAsync(sqlState: null);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", Origem);
        using var response = await client.GetAsync(Rota);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(Origem, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(500, problem.Status);
        Assert.Contains("identificador do erro", problem.Detail);
        Assert.False(string.IsNullOrWhiteSpace(problem.Extensions["traceId"]?.ToString()));
        Assert.DoesNotContain(MensagemInterna, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task StatusSemCorpoTambemRetornaProblemDetailsComCors()
    {
        await using var app = await IniciarAsync(sqlState: null);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", Origem);
        using var response = await client.GetAsync("/api/rota-ausente");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(Origem, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(404, problem.Status);
        Assert.False(string.IsNullOrWhiteSpace(problem.Extensions["traceId"]?.ToString()));
    }

    [Fact]
    public async Task RespostaDeErroContinuaRestritaAOrigemCadastrada()
    {
        await using var app = await IniciarAsync(PostgresErrorCodes.UndefinedTable);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", "https://outra-origem.exemplo.test");
        using var response = await client.GetAsync(Rota);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static async Task<WebApplication> IniciarAsync(string? sqlState, bool tratarErros = true)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Configuration["ConnectionStrings:DefaultConnection"] = "Host=offline.invalid;Database=offline;Username=offline";
        builder.Services.AddControllers(opcoes => opcoes.Filters.Add(new SimularFalha(sqlState)))
            .AddApplicationPart(typeof(SisnetsulController).Assembly);
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("Administrador", politica => politica.RequireAssertion(_ => true));
        builder.Services.AddCors(opcoes =>
            opcoes.AddDefaultPolicy(cors => cors.WithOrigins(Origem).AllowAnyHeader().AllowAnyMethod()));
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ErrosApi>();
        builder.Services.AddHttpClient<SisnetsulWhatsAppClient>();
        builder.Services.AddScoped<WhatsAppServico>();

        var app = builder.Build();
        app.UseCors();
        if (tratarErros)
        {
            app.UseExceptionHandler();
            app.UseStatusCodePages(ErrosApi.ResponderStatusAsync);
        }
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private sealed class SimularFalha(string? sqlState) : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context) =>
            throw (sqlState is { } codigo
                ? new PostgresException(MensagemInterna, "ERROR", "ERROR", codigo)
                : new InvalidOperationException(MensagemInterna));

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}
