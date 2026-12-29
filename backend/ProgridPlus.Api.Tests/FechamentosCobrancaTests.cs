using ProgridPlus.Api.Negocios;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class FechamentosCobrancaTests
{
    [Fact]
    public void MensagemDeMesFechadoUsaOHorarioDeSaoPaulo()
    {
        var fechamento = new FechamentoCobrancaDto("2026-12", "Fulano",
            new DateTime(2026, 12, 30, 1, 30, 0, DateTimeKind.Utc));

        Assert.Contains("12/2026 foi fechado para importação em 29/12/2026 às 22:30 por Fulano",
            FechamentosCobranca.MensagemMesFechado(fechamento));
    }
}
