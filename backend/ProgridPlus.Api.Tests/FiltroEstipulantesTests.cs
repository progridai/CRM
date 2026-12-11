using System.Text.Json;
using ProgridPlus.Api.Comtele;
using ProgridPlus.Api.Negocios;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class FiltroEstipulantesTests
{
    [Fact]
    public void ListaNormalizadaTemPrecedenciaSobreCampoLegado()
    {
        var lista = FiltroEstipulantes.Normalizar(["  Associação A ", "Associação B", null, "\t", "Associação A"], "Legado");

        Assert.Equal(["Associação A", "Associação B"], lista);
        Assert.Empty(FiltroEstipulantes.Normalizar([], "Legado"));
        Assert.Empty(FiltroEstipulantes.Normalizar(null, null));
    }

    [Fact]
    public void ContratosDePreviaEEnvioAceitamListaECampoAnterior()
    {
        const string lista = """{"estipulantes":[" A ","B"],"estipulante":"Legado"}""";
        const string legado = """{"estipulante":" Antigo "}""";

        static T Ler<T>(string json) =>
            JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web)!;

        foreach (var (json, esperado) in new[] { (lista, new[] { "A", "B" }), (legado, new[] { "Antigo" }) })
        {
            var whatsApp = Ler<CriarDisparoWhatsAppRequest>(json);
            var smsPrevia = Ler<SmsSelecaoRequest>(json);
            var smsEnvio = Ler<SmsMassaRequest>(json);

            Assert.Equal(esperado, FiltroEstipulantes.Normalizar(whatsApp.Estipulantes, whatsApp.Estipulante));
            Assert.Equal(esperado, FiltroEstipulantes.Normalizar(smsPrevia.Estipulantes, smsPrevia.Estipulante));
            Assert.Equal(esperado, FiltroEstipulantes.Normalizar(smsEnvio.Estipulantes, smsEnvio.Estipulante));
        }
    }

    [Fact]
    public void ContagemUsaApenasNegociosDoRecorteSemDuplicarPelosContatos()
    {
        var primeiro = Guid.NewGuid();
        var segundo = Guid.NewGuid();
        var foraDoRecorte = Guid.NewGuid();
        Guid[] solicitados = [primeiro, segundo, foraDoRecorte];
        Guid[] encontrados = [primeiro, primeiro, segundo];

        Assert.Equal([primeiro, segundo], FiltroEstipulantes.IdsDoRecorte(["A", "B"], solicitados, encontrados));
        Assert.Empty(FiltroEstipulantes.IdsDoRecorte(["Outra"], solicitados, []));
        Assert.Equal(solicitados, FiltroEstipulantes.IdsDoRecorte([], solicitados, encontrados));
    }
}
