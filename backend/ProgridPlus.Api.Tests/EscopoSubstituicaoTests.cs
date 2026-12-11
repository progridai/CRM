using ProgridPlus.Api.Importacoes;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class EscopoSubstituicaoTests
{
    [Fact]
    public void EncerraSomenteVinculosAusentesDosEstipulantesSelecionados()
    {
        var escopo = EscopoSubstituicao.Ler("substituir",
            """{"tipo":"estipulantes","estipulantes":["Postalis Vida"]}""")!;
        var vinculosDoMes = new[]
        {
            (Id: 1, Origem: "  postalis   VIDA ", ConstaNaCarga: false),
            (Id: 2, Origem: "POSTALIS VIDA", ConstaNaCarga: true),
            (Id: 3, Origem: "FAEC", ConstaNaCarga: false),
            (Id: 4, Origem: "FAEC", ConstaNaCarga: true),
        };

        Assert.Equal([1], vinculosDoMes
            .Where(v => escopo.DeveEncerrar(v.Origem, v.ConstaNaCarga))
            .Select(v => v.Id));
        Assert.False(escopo.DeveEncerrar(null, constaNaCarga: false));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{"tipo":"mes_inteiro"}""")]
    public void MesInteiroEncerraTodosOsVinculosAusentes(string? json)
    {
        var escopo = EscopoSubstituicao.Ler("substituir", json)!;

        Assert.True(escopo.DeveEncerrar("FAEC", constaNaCarga: false));
        Assert.True(escopo.DeveEncerrar(null, constaNaCarga: false));
        Assert.False(escopo.DeveEncerrar("Postalis", constaNaCarga: true));
        Assert.Empty(escopo.Estipulantes);
    }

    [Fact]
    public void AgrupaLinhasEValidaEscopoComAMesmaNormalizacao()
    {
        var estipulantes = EscopoSubstituicao.Agrupar([" Postalis  Vida ", "POSTALIS\tVIDA", "FAEC", " "]);
        var escopo = EscopoSubstituicao.Ler("substituir",
            """{"tipo":"estipulantes","estipulantes":["postalis vida"," POSTALIS\tVIDA "," faec "]}""")!;

        Assert.Equal([
            new ImportacaoEstipulanteDto("FAEC", "FAEC", 1),
            new ImportacaoEstipulanteDto("POSTALIS VIDA", "Postalis Vida", 2),
        ], estipulantes);
        Assert.Equal(["FAEC", "POSTALIS VIDA"], escopo.Estipulantes);
        escopo.ValidarEstipulantesDoArquivo(estipulantes);
    }

    [Theory]
    [InlineData("{}", "Escolha substituir")]
    [InlineData("""{"tipo":"invalido"}""", "Escolha substituir")]
    [InlineData("""{"tipo":"estipulantes"}""", "Selecione pelo menos")]
    [InlineData("""{"tipo":"estipulantes","estipulantes":[null,"  "]}""", "Selecione pelo menos")]
    [InlineData("""{"tipo":"mes_inteiro","estipulantes":["FAEC"]}""", "não recebe uma lista")]
    [InlineData(" ", "escopo de substituição válido")]
    [InlineData("""{"tipo":"estipulantes","estipulantes":[42]}""", "escopo de substituição válido")]
    public void RejeitaEntradaInvalida(string json, string mensagem)
    {
        Assert.Contains(mensagem, Assert.Throws<ArgumentException>(() => EscopoSubstituicao.Ler("substituir", json)).Message);
    }

    [Fact]
    public void RejeitaEstipulanteQueNaoConstaNoArquivo()
    {
        var escopo = EscopoSubstituicao.Ler("substituir",
            """{"tipo":"estipulantes","estipulantes":["FAEC","Cursan"]}""")!;

        Assert.Contains("presentes na planilha", Assert.Throws<ArgumentException>(
            () => escopo.ValidarEstipulantesDoArquivo(EscopoSubstituicao.Agrupar(["FAEC"]))).Message);
    }

    [Fact]
    public void OutrosModosContinuamSemEscopo()
    {
        Assert.Null(EscopoSubstituicao.Ler("limpar", null));
        Assert.Throws<ArgumentException>(() => EscopoSubstituicao.Ler("adicionar", """{"tipo":"mes_inteiro"}"""));
    }
}
