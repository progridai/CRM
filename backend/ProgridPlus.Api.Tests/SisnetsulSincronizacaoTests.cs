using Microsoft.Extensions.Logging.Abstractions;
using ProgridPlus.Api.Infraestrutura;
using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SisnetsulSincronizacaoTests
{
    private const string Canal = "551100000000";
    private static readonly WhatsAppConfiguracaoInterna Config = new(
        1, Guid.Empty, "Teste", "Sisnetsul", "https://sisnetsul.example.test", "/central/disparoMeta",
        Canal, "lembrete", "pt_BR", "Olá!", "Seguro Exemplo", true, "Antiga", "Agente legado", 10, default, null);

    [Fact]
    public async Task ConsultaAsTresRotasComOsMetodosEOCorpoEsperados()
    {
        using var handler = new SisnetsulFicticia();
        using var http = new HttpClient(handler);
        var client = new SisnetsulCatalogoClient(http, ConfigFicticia(), NullLogger<SisnetsulCatalogoClient>.Instance);
        var catalogo = await client.ConsultarAsync(Config, CancellationToken.None);

        Assert.Contains(("POST", "/central/integracao/templates"), handler.Pedidos);
        Assert.Contains(("GET", "/Central/integracao/usuarios"), handler.Pedidos);
        Assert.Contains(("GET", "/Central/integracao/filas"), handler.Pedidos);
        Assert.Equal("Cobrança", Assert.Single(Assert.Single(catalogo.Agentes).Filas));
        Assert.True(Assert.Single(catalogo.Filas).Padrao);
        var modelo = Assert.Single(catalogo.Templates);
        Assert.Equal("HIGH", modelo.Qualidade);
        Assert.Equal("APPROVED", modelo.Modelo.Status);
        Assert.Equal("Equipe Exemplo", modelo.Modelo.Rodape);
        Assert.Equal("2", Assert.Single(modelo.Modelo.Variaveis).Chave);
        Assert.Equal("01/2027", Assert.Single(modelo.Modelo.Variaveis).Exemplo);
    }

    [Fact]
    public async Task RespostaNegativaFalhaASincronizacaoSemDevolverCatalogoParcial()
    {
        using var handler = new SisnetsulFicticia(falharFilas: true);
        using var http = new HttpClient(handler);
        var client = new SisnetsulCatalogoClient(http, ConfigFicticia(), NullLogger<SisnetsulCatalogoClient>.Instance);
        var erro = await Assert.ThrowsAsync<FalhaIntegracaoHttpException>(
            () => client.ConsultarAsync(Config, CancellationToken.None));
        var detalhe = Assert.Single(erro.Detalhes);
        Assert.Contains("/Central/integracao/filas", detalhe.UrlExterna);
        Assert.Equal("RespostaNegativa", detalhe.Tipo);
        Assert.Equal("$.success", detalhe.CaminhoJson);
    }

    [Fact]
    public void ProibeListaIncompletaEDuplicadaEAceitaNulosNosCamposOpcionais()
    {
        using var incompleta = JsonDocument.Parse("""{"success":true,"total":2,"usuarios":[{"id":1,"nome":"Ana"}]}""");
        Assert.Throws<RespostaIntegracaoException>(() => SisnetsulCatalogoParser.Agentes(incompleta.RootElement));
        using var duplicada = JsonDocument.Parse("""
            {"success":true,"usuarios":[{"id":1,"nome":"Ana"},{"id":1,"nome":"Outra"}]}
            """);
        Assert.Throws<RespostaIntegracaoException>(() => SisnetsulCatalogoParser.Agentes(duplicada.RootElement));
        using var nulos = JsonDocument.Parse("""{"success":true,"filas":[{"id":1,"nome":"Fila","canais":null,"padrao":null}]}""");
        var fila = Assert.Single(SisnetsulCatalogoParser.Filas(nulos.RootElement));
        Assert.Empty(fila.Canais);
        Assert.False(fila.Padrao);
    }

    [Fact]
    public void VinculaNomeExatoSemAcentosOuCaixaEIgnoraHomônimos()
    {
        var operadores = new SisnetsulCatalogoStore.Operador[]
        {
            new(1, "Lía Exemplo"), new(2, "Maria Modelo"), new(3, "MARIA MODELO"), new(4, "Paulo Fictício"),
        };
        var agentes = new SisnetsulAgente[]
        {
            new(11, "LIA EXEMPLO", []), new(12, "Maria Modelo", []),
            new(13, "Paulo Fictício", []), new(14, "Paulo Ficticio", []),
        };
        var (vinculos, ambiguos) = SisnetsulCatalogoStore.Correspondencias(operadores, agentes);
        var vinculo = Assert.Single(vinculos);
        Assert.Equal(1, vinculo.Operador);
        Assert.Equal(11, vinculo.Agente.Id);
        Assert.Equal(2, ambiguos);
    }

    [Fact]
    public void PriorizaFilaDoOperadorEExigeAgenteEFilaAtivos()
    {
        var roteada = WhatsAppServico.AplicarRota(Config, new("Agente Exemplo", 1, "Cobrança", "Padrão"));
        Assert.Equal("Agente Exemplo", roteada.AgenteDisparo);
        Assert.Equal("Cobrança", roteada.FilaDisparo);
        Assert.False(roteada.AbrirAtendimento);
        Assert.Equal("Padrão", WhatsAppServico.AplicarRota(Config, new("Agente Exemplo", null, null, "Padrão")).FilaDisparo);
        Assert.Contains("não está vinculado a um agente Sisnetsul", Assert.Throws<InvalidOperationException>(
            () => WhatsAppServico.AplicarRota(Config, new(null, null, null, "Padrão"))).Message);
        Assert.Contains("Defina a fila padrão", Assert.Throws<InvalidOperationException>(
            () => WhatsAppServico.AplicarRota(Config, new("Agente Exemplo", null, null, null))).Message);
        Assert.Contains("fila do operador não está disponível", Assert.Throws<InvalidOperationException>(
            () => WhatsAppServico.AplicarRota(Config, new("Agente Exemplo", 1, null, "Padrão"))).Message);
    }

    [Theory]
    [InlineData(4, 16)]
    [InlineData(5, 17)]
    public void AgendaAsDuasHorasEmSaoPaulo(int horaUtc, int diaDaProximaExecucao)
    {
        var proxima = SisnetsulSincronizacaoWorker.ProximaExecucao(new(2026, 12, 16, horaUtc, 0, 0, DateTimeKind.Utc));
        Assert.Equal(new DateTime(2026, 12, diaDaProximaExecucao, 5, 0, 0, DateTimeKind.Utc), proxima);
    }

    private static IConfiguration ConfigFicticia() => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["Integracoes:Sisnetsul:ApiKey"] = "credencial-ficticia" }).Build();

    private sealed class SisnetsulFicticia(bool falharFilas = false) : HttpMessageHandler
    {
        internal ConcurrentBag<(string, string)> Pedidos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("sisnetsul.example.test", request.RequestUri!.Host);
            Assert.Equal("credencial-ficticia", Assert.Single(request.Headers.GetValues("X-API-Key")));
            var rota = request.RequestUri.AbsolutePath;
            Pedidos.Add((request.Method.Method, rota));
            if (request.Content is not null)
            {
                using var json = JsonDocument.Parse(await request.Content.ReadAsStringAsync(ct));
                Assert.Equal(Canal, json.RootElement.GetProperty("canal").GetString());
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(rota switch
            {
                "/central/integracao/templates" => """
                    {"sucesso":true,"canal":"551100000000","total":1,"templates":[
                      {"id":"11","name":"lembrete","idioma":"pt_BR","status":"APPROVED","categoria":"UTILITY",
                       "qualidade":"HIGH","formatoCabecalho":null,
                       "corpo":{"texto":"Parcela {{2}}","variaveis":["{{2}}"],"exemplos":{"2":"01/2027"},"rodape":"Equipe Exemplo"}}
                    ]}
                    """,
                "/Central/integracao/usuarios" => """
                    {"success":true,"total":1,"usuarios":[{"id":20,"nome":"Agente Exemplo","filas":["Cobrança",null]}]}
                    """,
                "/Central/integracao/filas" when falharFilas => """{"success":false,"total":0,"filas":[]}""",
                "/Central/integracao/filas" => """
                    {"success":true,"total":1,"filas":[{"id":21,"nome":"Cobrança","canais":["551100000000"],"padrao":true}]}
                    """,
                _ => throw new InvalidOperationException("Rota inesperada."),
            }) };
        }
    }
}
