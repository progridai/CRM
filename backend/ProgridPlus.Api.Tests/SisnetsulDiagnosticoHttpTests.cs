using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Infraestrutura;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SisnetsulDiagnosticoHttpTests
{
    private static readonly WhatsAppConfiguracaoInterna Configuracao = new(
        1, Guid.Empty, "Teste", "Sisnetsul", "https://sisnetsul.example.test:4270//", "/Central/disparoMeta",
        "550000000000", "teste", "pt_BR", "", "", false, null, null, 10, default, null);

    private static readonly IHttpContextAccessor Contexto = new ContextoFicticio
    {
        HttpContext = new DefaultHttpContext { TraceIdentifier = "trace-simulado" },
    };

    private static IConfiguration CredencialFicticia() => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["Integracoes:Sisnetsul:ApiKey"] = "VALOR_RESTRITO_DE_TESTE" }).Build();

    [Theory]
    [InlineData("""[{"name":"teste","idioma":"pt_BR","status":"APPROVED","corpo":{"texto":"Olá"}}]""")]
    [InlineData("""{"SUCCESS":true,"DATA":{"ITEMS":[{"NAME":"teste","LANGUAGE":"pt_BR","STATUS":"APPROVED","BODY":"Olá"}]},"TOTAL":"1"}""")]
    [InlineData("""{"sucesso":true,"CANAL":550000000000,"modelos":[{"nome":"teste","idioma":"pt_BR","status":"APPROVED","components":[{"type":"BODY","text":"Olá"}]}]}""")]
    public async Task AceitaVariacoesDoCatalogoEMandaCanalComoString(string resposta)
    {
        using var http = new HttpClient(new TransporteFicticio(async (pedido, ct) =>
        {
            Assert.Equal("VALOR_RESTRITO_DE_TESTE", Assert.Single(pedido.Headers.GetValues("x-api-key")));
            if (pedido.Method == HttpMethod.Post)
            {
                Assert.Equal("/central/integracao/templates", pedido.RequestUri!.AbsolutePath);
                Assert.Equal(4270, pedido.RequestUri.Port);
                Assert.Equal("application/json", pedido.Content!.Headers.ContentType!.MediaType);
                using var json = JsonDocument.Parse(await pedido.Content.ReadAsStringAsync(ct));
                Assert.Equal(Configuracao.Canal, json.RootElement.GetProperty("canal").GetString());
                return Resposta(HttpStatusCode.OK, resposta);
            }

            return Resposta(HttpStatusCode.OK, CorpoDiretorio(pedido));
        }));
        var client = new SisnetsulCatalogoClient(http, CredencialFicticia(), NullLogger<SisnetsulCatalogoClient>.Instance, Contexto);

        var catalogo = await client.ConsultarAsync(Configuracao, default);

        var template = Assert.Single(catalogo.Templates).Modelo;
        Assert.Equal("teste", template.Nome);
        Assert.Equal("Olá", template.Corpo);
    }

    [Theory]
    [InlineData("""{"success":false,"data":[]}""", "RespostaNegativa", "$.success")]
    [InlineData("""{"items":[{"name":"teste","idioma":"pt_BR","status":"APPROVED"}]}""", "ContratoJson", "$.items[0].corpo.texto")]
    [InlineData("""{"canal":"559999999999","templates":[]}""", "ContratoJson", "$.canal")]
    [InlineData("""{"templates": [""", "JsonException", "$")]
    public async Task RegistraStatusECaminhoDeFalhaAoInterpretarResposta(string json, string tipo, string caminho)
    {
        using var http = TransporteCatalogo(HttpStatusCode.OK, json);
        var erro = await ObterFalhaAsync(http);
        var detalhe = Assert.Single(erro.Detalhes);

        Assert.Equal(tipo, detalhe.Tipo);
        Assert.Equal(caminho, detalhe.CaminhoJson);
        Assert.Equal(200, detalhe.StatusHttpExterno);
        Assert.Equal("trace-simulado", detalhe.TraceId);
        Assert.NotNull(detalhe.TrechoResposta);
    }

    [Fact]
    public async Task DevolveProblemDetails422ComTraceETrechoMascaradoDaResposta()
    {
        using var http = TransporteCatalogo(HttpStatusCode.Forbidden,
            """{"status":403,"message":"VALOR_RESTRITO_DE_TESTE","x-api-key":"VALOR_RESTRITO_DE_TESTE","headers":{"Authorization":"VALOR_RESTRITO_DE_TESTE"}}""");
        var falha = await ObterFalhaAsync(http);
        var detalhe = Assert.Single(falha.Detalhes);
        Assert.Equal(403, detalhe.StatusHttpExterno);
        Assert.InRange(detalhe.TempoMs, 0, long.MaxValue);
        Assert.Equal(Configuracao.Canal, detalhe.CorpoEnviado?.GetProperty("canal").GetString());

        var controller = new SisnetsulController(NullLogger<SisnetsulController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = Contexto.HttpContext! },
        };
        var resultado = controller.FalhaSincronizacao(falha.Message, falha.Detalhes);
        var problema = Assert.IsType<ProblemDetails>(resultado.Value);
        Assert.Equal(422, resultado.StatusCode);
        Assert.Contains("application/problem+json", resultado.ContentTypes);
        Assert.Equal("trace-simulado", problema.Extensions["traceId"]);
        var serializado = JsonSerializer.Serialize(problema);
        Assert.DoesNotContain("VALOR_RESTRITO_DE_TESTE", serializado);
        Assert.DoesNotContain("x-api-key", serializado, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Authorization", serializado, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError, "DNS")]
    [InlineData(HttpRequestError.SecureConnectionError, "TLS")]
    [InlineData(HttpRequestError.Unknown, "Timeout")]
    public async Task DistingueFalhasDeTransporteSemExporMensagemBruta(HttpRequestError categoria, string tipo)
    {
        using var http = new HttpClient(new TransporteFicticio((pedido, _) => pedido.Method == HttpMethod.Post
            ? Task.FromException<HttpResponseMessage>(categoria == HttpRequestError.Unknown
                ? new TaskCanceledException("Valor interno de teste")
                : new HttpRequestException(categoria, "Valor interno de teste"))
            : Task.FromResult(Resposta(HttpStatusCode.OK, CorpoDiretorio(pedido)))));
        var erro = await ObterFalhaAsync(http);
        var detalhe = Assert.Single(erro.Detalhes);
        Assert.Equal(tipo, detalhe.Tipo);
        Assert.Null(detalhe.StatusHttpExterno);
        Assert.DoesNotContain("Valor interno", detalhe.Mensagem);
    }

    [Fact]
    public async Task DisparoNegadoDevolveFalhaComRecipienteEQueryOmitidos()
    {
        using var http = new HttpClient(new TransporteFicticio((pedido, _) =>
        {
            Assert.Equal("/Central/disparoMeta", pedido.RequestUri!.AbsolutePath);
            return Task.FromResult(Resposta(HttpStatusCode.OK, """{"success":false,"message":"Mensagem interna"}"""));
        }));
        var client = new SisnetsulWhatsAppClient(http, CredencialFicticia(), NullLogger<SisnetsulWhatsAppClient>.Instance, Contexto);
        var template = new WhatsAppTemplateDto(null, "teste", Configuracao.Canal, "pt_BR", null, "POSITIONAL",
            null, "Texto", null, [], true);
        var destinatario = new WhatsAppDestinatarioPreparado(1, Guid.Empty, [1], "Nome simulado", "550000000001", "Texto", new Dictionary<string, string>());
        var resultado = await client.DispararAsync(Configuracao with { EndpointDisparo = "/Central/disparoMeta?token=OMITIR" },
            template, "Título simulado", [destinatario], default);

        Assert.False(resultado.Sucesso);
        Assert.Equal("RespostaNegativa", resultado.Falha?.Tipo);
        Assert.Equal("https://sisnetsul.example.test:4270/Central/disparoMeta", resultado.Falha?.UrlExterna);
        var json = JsonSerializer.Serialize(resultado.Falha);
        Assert.DoesNotContain(destinatario.Numero, json);
        Assert.DoesNotContain("OMITIR", json);
        Assert.DoesNotContain("Mensagem interna", json);
    }

    private static Task<FalhaIntegracaoHttpException> ObterFalhaAsync(HttpClient http)
    {
        var client = new SisnetsulCatalogoClient(http, CredencialFicticia(), NullLogger<SisnetsulCatalogoClient>.Instance, Contexto);
        return Assert.ThrowsAsync<FalhaIntegracaoHttpException>(() => client.ConsultarAsync(Configuracao, default));
    }

    private static HttpClient TransporteCatalogo(HttpStatusCode status, string json) =>
        new(new TransporteFicticio((pedido, _) => Task.FromResult(pedido.Method == HttpMethod.Post
            ? Resposta(status, json) : Resposta(HttpStatusCode.OK, CorpoDiretorio(pedido)))));

    private static string CorpoDiretorio(HttpRequestMessage pedido) => pedido.RequestUri!.AbsolutePath switch
    {
        "/Central/integracao/usuarios" => """{"success":true,"usuarios":[]}""",
        "/Central/integracao/filas" => """{"success":true,"filas":[]}""",
        _ => throw new InvalidOperationException("Rota fictícia inesperada."),
    };

    private static HttpResponseMessage Resposta(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class ContextoFicticio : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }

    private sealed class TransporteFicticio(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            responder(request, ct);
    }
}
