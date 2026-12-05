using ProgridPlus.Api.Importacoes;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class ComparacaoNomePessoaTests
{
    [Theory]
    [InlineData("José da Silva", "JOSE SILVA")]
    [InlineData("  âna   clara\t Souza  ", "ANA CLARA SOUZA")]
    [InlineData("Maria-Anna dos Santos", "Maria Anna Santos")]
    [InlineData("Maria Clara de Souza", "Maria Souza")]
    [InlineData("João Pedro de Almeida", "Joao P. Almeida")]
    [InlineData("Rosa e das Neves", "ROSA NEVES")]
    [InlineData("Davi Filho", "DAVI FILHO")]
    [InlineData("Aline", "ALINE")]
    [InlineData("da ...", "")]
    public void AceitaTokensIguaisOuMesmosExtremos(string nomePlanilha, string nomeCadastrado) =>
        Assert.True(ComparacaoNomePessoa.Compativel(nomePlanilha, nomeCadastrado));

    [Theory]
    [InlineData("ANTONIO TERCILIO BECKER", "Mauro Antonio Mastrogiacomo")]
    [InlineData("JOSE MANOEL RIBEIRO", "Claimar Jose Lorenzi")]
    [InlineData("Fernanda Lima", "Fernanda Souza")]
    [InlineData("Silva José", "José Silva")]
    [InlineData("Ada Ramos", "A Ramos")]
    [InlineData("João", "João Silva")]
    [InlineData("", "José Silva")]
    public void RejeitaNomesComExtremosDiferentes(string nomePlanilha, string nomeCadastrado) =>
        Assert.False(ComparacaoNomePessoa.Compativel(nomePlanilha, nomeCadastrado));

    [Fact]
    public void MotivoDaRejeicaoMostraOsDoisNomes()
    {
        var motivo = ImportacaoNegociosServico.MotivoNomeDivergente(
            "ANTONIO TERCILIO BECKER", "Mauro Antonio Mastrogiacomo");

        Assert.Equal("Nome diferente do cadastro (planilha: “ANTONIO TERCILIO BECKER”; cadastro: “Mauro Antonio Mastrogiacomo”).", motivo);
        Assert.Null(ImportacaoNegociosServico.MotivoNomeDivergente("José da Silva", "JOSE SILVA"));
    }
}
