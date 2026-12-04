using ProgridPlus.Api.Contatos;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class TelefoneBrasileiroTests
{
    [Theory]
    [InlineData("55991442151", "5555991442151")]
    [InlineData("51991442151", "5551991442151")]
    [InlineData("5532221234", "555532221234")]
    [InlineData("555591442151", "555591442151")]
    [InlineData("5551991442151", "5551991442151")]
    [InlineData("(55) 99144-2151", "5555991442151")]
    public void NormalizaTelefonesBrasileiros(string telefone, string esperado)
    {
        Assert.Equal(esperado, TelefoneBrasileiro.Normalizar(telefone));
    }

    [Theory]
    [InlineData("5155991442151")]
    [InlineData("32221234")]
    public void RejeitaTelefonesForaDoFormatoBrasileiro(string telefone)
    {
        Assert.Null(TelefoneBrasileiro.Normalizar(telefone));
    }
}
