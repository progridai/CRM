using ProgridPlus.Api.Negocios;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class EtiquetasNegocioTests
{
    [Theory]
    [InlineData("  Retôrno Agendado  ", "Retôrno Agendado", "retorno agendado")]
    [InlineData("RETORNO AGENDADO", "RETORNO AGENDADO", "retorno agendado")]
    public void NormalizaNomeParaUnicidade(string nome, string exibicao, string chave)
    {
        Assert.Equal((exibicao, chave, "turquesa"),
            EtiquetaNegocioValidacao.Normalizar(new(nome, "turquesa")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void RejeitaNomeVazio(string? nome) =>
        Assert.Throws<ArgumentException>(() => EtiquetaNegocioValidacao.Normalizar(new(nome, "azul")));

    [Fact]
    public void RejeitaNomeLongo() =>
        Assert.Throws<ArgumentException>(() => EtiquetaNegocioValidacao.Normalizar(new(new string('a', 61), "azul")));

    [Theory]
    [InlineData(null)]
    [InlineData("#ffffff")]
    [InlineData("vermelho")]
    public void RejeitaCorForaDaPaleta(string? cor) =>
        Assert.Throws<ArgumentException>(() => EtiquetaNegocioValidacao.Normalizar(new("Nova etiqueta", cor)));
}
