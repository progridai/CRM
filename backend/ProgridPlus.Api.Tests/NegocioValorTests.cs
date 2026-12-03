using System.Globalization;
using ProgridPlus.Api.Negocios;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class NegocioValorTests
{
    [Theory]
    [InlineData("1234.56", "1234.56")]
    [InlineData("10.004", "10.00")]
    [InlineData("10.005", "10.01")]
    [InlineData("0.005", "0.01")]
    [InlineData("999999999999.99", "999999999999.99")]
    public void NormalizaValoresPositivos(string entrada, string esperado)
    {
        Assert.Equal(LerDecimal(esperado), NegocioValor.Normalizar(LerDecimal(entrada)));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.005")]
    [InlineData("-10")]
    [InlineData("0.004")]
    public void RejeitaValoresQueNaoGeramDebitoPositivo(string entrada)
    {
        var erro = Assert.Throws<ArgumentException>(() => NegocioValor.Normalizar(LerDecimal(entrada)));
        Assert.Contains("maior que zero", erro.Message);
    }

    [Theory]
    [InlineData("999999999999.995")]
    [InlineData("1000000000000")]
    public void RejeitaValorForaDaPrecisaoDoBanco(string entrada)
    {
        var erro = Assert.Throws<ArgumentException>(() => NegocioValor.Normalizar(LerDecimal(entrada)));
        Assert.Contains("999.999.999.999,99", erro.Message);
    }

    private static decimal LerDecimal(string valor) => decimal.Parse(valor, CultureInfo.InvariantCulture);
}
