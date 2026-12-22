using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SisnetsulEventoConversaTests
{
    [Theory]
    [InlineData("+55 (51) 98474-0807")]
    [InlineData("51984740807")]
    [InlineData("555184740807")]
    [InlineData("5184740807")]
    public void CasaFormatosNacionalInternacionalEComOuSemNonoDigito(string entrada)
    {
        var numeros = SisnetsulEventoConversa.VariantesTelefone(entrada);
        Assert.Equal(new[] { "5184740807", "51984740807", "555184740807", "5551984740807" }, numeros.Order());
    }

    [Fact]
    public void PreservaDdd55ETelefoneFixoSemAdicionarNonoDigito()
    {
        Assert.Equal(new[] { "5533221100", "555533221100" }, SisnetsulEventoConversa.VariantesTelefone("5533221100"));
        Assert.Empty(SisnetsulEventoConversa.VariantesTelefone("123"));
    }

    [Theory]
    [InlineData("atendimento", true)]
    [InlineData("encerramento", false)]
    public void LeFormatoDaSisnetsul(string tipo, bool atendimento)
    {
        var entrada = SisnetsulEventoConversa.Ler($$"""
            {"id":"evento-123","data":"2026-12-17T17:40:26.017Z","evento":"{{tipo}}","dados":
              {"fila":"Cobrança","nome":null,"canal":"551140002908","agente":"Agente Teste",
               "numero":"5551984740807","protocolo":"73535"} }
            """);
        Assert.NotNull(entrada);
        Assert.Equal(atendimento, entrada.Atendimento);
        Assert.Equal(new DateTime(2026, 12, 17, 17, 40, 26, 17, DateTimeKind.Utc), entrada.OcorridoEm);
        Assert.Equal("Agente Teste", entrada.Agente);
        Assert.Equal("Cobrança", entrada.Fila);
        Assert.Equal("73535", entrada.Protocolo);
    }

    [Theory]
    [InlineData("mensagem", "2026-12-17T18:00:00Z", """ "fromMe":true """, true)]
    [InlineData("mensagem", "2026-12-17T15:00:00-03:00", """ "direcao":"outbound" """, true)]
    [InlineData("mensagem", "2026-12-17T18:00:00Z", """ "fromMe":false """, false)]
    [InlineData("mensagem", "2026-12-17T18:00:00Z", """ "fromMe":"true" """, false)]
    [InlineData("mensagem", "2026-12-17T18:00:00Z", """ "fromMe":false,"direcao":"outbound" """, false)]
    [InlineData("mensagem", "2026-12-17T18:00:00Z", """ "fromMe":true,"direcao":"inbound" """, false)]
    [InlineData("mensagem", "2026-12-17T18:00:00", """ "fromMe":true """, false)]
    [InlineData("status", "2026-12-17T18:00:00Z", """ "fromMe":true """, false)]
    public void SaidaExigeTipoDeMensagemDirecaoExplicitaEDataComFuso(
        string tipo, string data, string direcao, bool esperada)
    {
        var evento = SisnetsulEventoConversa.Ler($$"""
            {"id":"msg-1","data":"{{data}}","evento":"{{tipo}}","dados":
              {"numero":"5551984740807","canal":"551140002908",{{direcao}}} }
            """);
        Assert.Equal(esperada, evento?.MensagemEnviada == true);
    }

    [Theory]
    [InlineData("""{"teste":true}""")]
    [InlineData("""{"raw":""}""")]
    [InlineData("""{"id":"evento-123","evento":"mensagem","dados":{}}""")]
    public void IgnoraPayloadsForaDoContrato(string payload) => Assert.Null(SisnetsulEventoConversa.Ler(payload));
}
