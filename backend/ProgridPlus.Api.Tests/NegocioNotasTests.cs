using ProgridPlus.Api.Negocios;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class NegocioNotasTests
{
    [Fact]
    public void AparaAsBordasEPreservaQuebrasDeLinha()
    {
        Assert.Equal("Primeira linha\nSegunda linha", NegocioNotas.Normalizar("  Primeira linha\nSegunda linha \t"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n ")]
    public void NormalizaNotasVaziasParaNulo(string? notas)
    {
        Assert.Null(NegocioNotas.Normalizar(notas));
    }

    [Fact]
    public void AceitaExatamenteDoisMilCaracteresAposAparar()
    {
        var texto = new string('a', 2000);
        Assert.Equal(texto, NegocioNotas.Normalizar($" {texto} "));
    }

    [Fact]
    public void RejeitaDoisMilEUmCaracteres()
    {
        var erro = Assert.Throws<ArgumentException>(() => NegocioNotas.Normalizar(new string('a', 2001)));
        Assert.Contains("2000 caracteres", erro.Message);
    }
}
