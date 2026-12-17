using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ProgridPlus.Api.Assertiva;
using ProgridPlus.Api.Comtele;
using ProgridPlus.Api.Infraestrutura;
using ProgridPlus.Api.Suporte;
using ProgridPlus.Api.Voip;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class IntegracoesDiagnosticoHttpTests
{
    private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;
    private static readonly Uri Base = new("https://integracao.example.test/");
    private const string Trace = "trace-ficticio";

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"Success":true,"Object":{"RequestUniqueId":"lote_1"}}""", "aceito", null)]
    [InlineData(HttpStatusCode.OK, """{"Success":false}""", "erro", "RespostaNegativa")]
    [InlineData(HttpStatusCode.OK, """{"Success":[]}""", "resultado_incerto", "JsonException")]
    [InlineData(HttpStatusCode.Forbidden, """{"status":403}""", "erro", "HttpStatus")]
    public async Task ComtelePreservaResultadoDoLoteEFormataDiagnostico(HttpStatusCode status, string resposta,
        string situacao, string? tipo)
    {
        var chave = Guid.NewGuid().ToString();
        using var http = new HttpClient(new Transporte(async (pedido, ct) =>
        {
            Assert.Equal("/send", pedido.RequestUri?.AbsolutePath);
            Assert.Equal(chave, Assert.Single(pedido.Headers.GetValues("auth-key")));
            using var json = JsonDocument.Parse(await pedido.Content!.ReadAsStringAsync(ct));
            Assert.Equal("5500000000000", json.RootElement.GetProperty("Receivers").GetString());
            return Responder(status, resposta);
        }));
        var client = new ComteleClient(http, NullLogger<ComteleClient>.Instance, Contexto());

        var resultado = await client.EnviarAsync(Base, chave, "Remetente Fictício", "Texto fictício", ["5500000000000"], default);

        Assert.Equal(situacao, resultado.Status);
        Assert.Equal(tipo, resultado.Falha?.Tipo);
        if (resultado.Falha is { } falha)
        {
            Assert.Equal((int)status, falha.StatusHttpExterno);
            Assert.Equal(Trace, falha.TraceId);
            Assert.Equal("[omitido]", falha.CorpoEnviado?.GetProperty("receivers").GetString());
            Assert.DoesNotContain(chave, JsonSerializer.Serialize(falha, Json));
            Assert.DoesNotContain("5500000000000", JsonSerializer.Serialize(falha, Json));
        }

        if (tipo == "JsonException") Assert.Equal("$.Success", resultado.Falha?.CaminhoJson);
        if (status == HttpStatusCode.Forbidden) Assert.True(resultado.Interromper);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AssertivaValidaCamposSemExporDadosDaAutenticacaoOuCpf(bool cpfInvalido)
    {
        var segredo = new AssertivaSegredo(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Integracoes:Assertiva:ChaveProtecao"] = Convert.ToBase64String(new byte[32]) }).Build());
        var valor = Guid.NewGuid().ToString("N");
        var config = new AssertivaConfiguracao("cliente-ficticio", segredo.Proteger(valor), true, 3, 30, 100, Guid.Empty);
        var fabrica = new Fabrica(new Transporte((pedido, _) =>
        {
            if (pedido.Method == HttpMethod.Post)
            {
                Assert.Equal("/oauth2/v3/token", pedido.RequestUri?.AbsolutePath);
                Assert.Equal("Basic", pedido.Headers.Authorization?.Scheme);
                var resposta = JsonSerializer.Serialize(new { access_token = valor, expires_in = cpfInvalido ? 3600 : 0 });
                return Task.FromResult(Responder(HttpStatusCode.OK, resposta));
            }
            Assert.Equal("Bearer", pedido.Headers.Authorization?.Scheme);
            Assert.Contains("cpf=00000000000", pedido.RequestUri?.Query);
            return Task.FromResult(Responder(HttpStatusCode.OK, """{"resposta": []}"""));
        }));
        var client = new AssertivaClient(fabrica, segredo, NullLogger<AssertivaClient>.Instance, Contexto());

        var erro = await Assert.ThrowsAsync<AssertivaFalha>(() => client.ConsultarCpfAsync(config, "00000000000", default));

        var falha = Assert.IsType<FalhaIntegracaoHttp>(erro.Falha);
        Assert.Equal(cpfInvalido ? "$.resposta" : "$.expires_in", falha.CaminhoJson);
        Assert.Equal(200, falha.StatusHttpExterno);
        Assert.Empty(new Uri(falha.UrlExterna!).Query);
        Assert.DoesNotContain(valor, JsonSerializer.Serialize(falha, Json));
        Assert.DoesNotContain("00000000000", JsonSerializer.Serialize(falha, Json));
    }

    [Fact]
    public async Task AssertivaMantemResultadoVazioEm204()
    {
        var segredo = new AssertivaSegredo(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Integracoes:Assertiva:ChaveProtecao"] = Convert.ToBase64String(new byte[32]) }).Build());
        var valor = Guid.NewGuid().ToString("N");
        var config = new AssertivaConfiguracao("cliente-ficticio", segredo.Proteger(valor), true, 3, 30, 100, Guid.Empty);
        var fabrica = new Fabrica(new Transporte((pedido, _) => Task.FromResult(pedido.Method == HttpMethod.Post
            ? Responder(HttpStatusCode.OK, JsonSerializer.Serialize(new { access_token = valor, expires_in = 3600 }))
            : Responder(HttpStatusCode.NoContent, ""))));
        var client = new AssertivaClient(fabrica, segredo, NullLogger<AssertivaClient>.Instance, Contexto());

        var resultado = await client.ConsultarCpfAsync(config, "00000000000", default);

        Assert.Equal(204, resultado.StatusHttp);
        Assert.Empty(resultado.Contatos.Telefones);
        Assert.Empty(resultado.Contatos.Emails);
    }

    [Theory]
    [InlineData(null, 202, null)]
    [InlineData(HttpRequestError.NameResolutionError, 0, "DNS")]
    [InlineData(HttpRequestError.SecureConnectionError, 0, "TLS")]
    [InlineData(HttpRequestError.Unknown, 0, "Timeout")]
    public async Task VoipPreservaSucessoSemJsonEDiagnosticaTransporte(HttpRequestError? erro, int status, string? tipo)
    {
        var fabrica = new Fabrica(new Transporte((pedido, _) =>
        {
            Assert.Equal("/ligar/", pedido.RequestUri?.AbsolutePath);
            return erro switch
            {
                null => Task.FromResult(Responder((HttpStatusCode)status, "")),
                HttpRequestError.Unknown => Task.FromException<HttpResponseMessage>(new TaskCanceledException()),
                _ => Task.FromException<HttpResponseMessage>(new HttpRequestException(erro.Value, "Informação interna")),
            };
        }));
        var client = new VoipClient(fabrica, NullLogger<VoipClient>.Instance, Contexto());
        Task<int> Disparar() => client.DispararAsync(new Uri(Base, "ligar?parametro=privado").AbsoluteUri,
            Guid.NewGuid().ToString(), "100", "00000000000", default);

        if (erro is null)
        {
            Assert.Equal(status, await Disparar());
            return;
        }

        var falha = (await Assert.ThrowsAsync<VoipFalha>(Disparar)).Falha!;
        Assert.Equal(tipo, falha.Tipo);
        Assert.Equal("https://integracao.example.test/ligar/", falha.UrlExterna);
        Assert.Equal("[omitido]", falha.CorpoEnviado?.GetProperty("destino").GetString());
        Assert.DoesNotContain("Informação interna", falha.Mensagem);
    }

    [Fact]
    public async Task WebhookMantemDetalhesDaFalhaAssincronaSemExporCaminhoOuConversa()
    {
        using var http = new HttpClient(new Transporte((_, _) => Task.FromResult(Responder(HttpStatusCode.BadGateway,
            """{"status":502,"message":"Eco de conversa","username":"Operador Fictício","code":"opaque-value"}"""))));
        var erro = await Assert.ThrowsAsync<FalhaIntegracaoHttpException>(() => IntegracaoHttp.ExecutarAsync(
            http, NullLogger.Instance, "Suporte", "Enviar mensagem ao webhook", HttpMethod.Post, new Uri(Base, "rota-privada?sig=mascarar"),
            null, new { mensagens = new[] { "Eco de conversa" } }, 1, Trace, _ => { }, (_, _) => true, default,
            lerSucesso: false, ocultarCaminho: true));

        var falha = Assert.Single(erro.Detalhes);
        var mensagem = new SuporteMensagemDto(Guid.Empty, "usuario", "", null, default, null, "erro",
            null, null, [], JsonSerializer.Serialize(falha));
        Assert.Equal(Trace, mensagem.Detalhes?.TraceId);
        var serializado = JsonSerializer.Serialize(mensagem, Json);
        Assert.Contains("detalhes", serializado);
        Assert.DoesNotContain("rota-privada", serializado);
        Assert.DoesNotContain("Eco de conversa", serializado);
        Assert.DoesNotContain("Operador Fictício", serializado);
        Assert.DoesNotContain("opaque-value", serializado);
    }

    [Fact]
    public async Task KeycloakMantemDesafio401EIncluiProblemDetailsParaFalhaDoBackchannel()
    {
        var contexto = Contexto();
        using var http = new HttpClient(new KeycloakBackchannel(new Transporte((_, _) =>
            Task.FromResult(Responder(HttpStatusCode.ServiceUnavailable, """{"error":"Informação interna"}"""))),
            NullLogger<KeycloakBackchannel>.Instance, contexto));
        using var resposta = await http.GetAsync(new Uri(Base, ".well-known/openid-configuration?parametro=privado"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);

        var requisicao = contexto.HttpContext!;
        requisicao.Response.Body = new MemoryStream();
        var desafio = new JwtBearerChallengeContext(requisicao,
            new AuthenticationScheme("Bearer", null, typeof(JwtBearerHandler)), new JwtBearerOptions(),
            new AuthenticationProperties()) { AuthenticateFailure = new InvalidOperationException() };
        await KeycloakBackchannel.ResponderFalhaAsync(desafio);

        requisicao.Response.Body.Position = 0;
        using var corpo = await JsonDocument.ParseAsync(requisicao.Response.Body);
        Assert.Equal(401, requisicao.Response.StatusCode);
        Assert.Equal("Bearer", requisicao.Response.Headers.WWWAuthenticate);
        Assert.Equal(Trace, corpo.RootElement.GetProperty("traceId").GetString());
        var detalhe = corpo.RootElement.GetProperty("detalhes")[0];
        Assert.Equal(503, detalhe.GetProperty("statusHttpExterno").GetInt32());
        Assert.DoesNotContain("Informação interna", corpo.RootElement.GetRawText());
        Assert.DoesNotContain("privado", corpo.RootElement.GetRawText());
    }

    private static IHttpContextAccessor Contexto() =>
        new ContextoFicticio { HttpContext = new DefaultHttpContext { TraceIdentifier = Trace } };

    private static HttpResponseMessage Responder(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json) };

    private sealed class Transporte(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request, cancellationToken);
    }

    private sealed class Fabrica(HttpMessageHandler transporte) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(transporte, disposeHandler: false) { BaseAddress = Base };
    }

    private sealed class ContextoFicticio : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }
}
