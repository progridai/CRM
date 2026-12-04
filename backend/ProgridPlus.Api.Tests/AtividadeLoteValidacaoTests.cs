using ProgridPlus.Api.Negocios;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class AtividadeLoteValidacaoTests
{
    [Fact]
    public void RejeitaListaVaziaOuAusente()
    {
        Assert.Throws<ArgumentException>(() => AtividadeLoteValidacao.ValidarEntrada([], "anotacao", "Retorno"));
        Assert.Throws<ArgumentException>(() => AtividadeLoteValidacao.ValidarEntrada(null, "anotacao", "Retorno"));
    }

    [Fact]
    public void LimitaAQuantidadeDeIdsRecebidos()
    {
        var ids = Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToArray();

        Assert.Equal(50, AtividadeLoteValidacao.ValidarEntrada(ids[..50], "anotacao", "Retorno").Length);
        Assert.Throws<ArgumentException>(() => AtividadeLoteValidacao.ValidarEntrada(ids, "anotacao", "Retorno"));
    }

    [Fact]
    public void DeduplicaNegocios()
    {
        var primeiro = Guid.NewGuid();
        var segundo = Guid.NewGuid();

        Assert.Equal(
            [primeiro, segundo],
            AtividadeLoteValidacao.ValidarEntrada([primeiro, segundo, primeiro], "anotacao", "Retorno"));
    }

    [Theory]
    [InlineData("", "Retorno")]
    [InlineData("anotacao", "  ")]
    [InlineData(null, "Retorno")]
    public void ExigeTipoETitulo(string? tipo, string? titulo)
    {
        Assert.Throws<ArgumentException>(() => AtividadeLoteValidacao.ValidarEntrada([Guid.NewGuid()], tipo, titulo));
    }

    [Fact]
    public void RejeitaNegocioAusenteOuInativo()
    {
        Assert.Throws<InvalidOperationException>(() => AtividadeLoteValidacao.ValidarDestinos(2, [10]));
    }

    [Fact]
    public void RejeitaNegociosDeClientesDiferentes()
    {
        var erro = Assert.Throws<InvalidOperationException>(() => AtividadeLoteValidacao.ValidarDestinos(2, [10, 20]));
        Assert.Equal("Os negócios selecionados precisam ser do mesmo cliente.", erro.Message);
    }

    [Fact]
    public void AceitaNegociosDoMesmoCliente()
    {
        AtividadeLoteValidacao.ValidarDestinos(3, [10, 10, 10]);
    }
}
