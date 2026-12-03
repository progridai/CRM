using System.Globalization;
using ProgridPlus.Api.Importacoes;
using Xunit;
using static ProgridPlus.Api.Importacoes.ImportacaoNegociosServico;

namespace ProgridPlus.Api.Tests;

public class ImportacaoValidacaoTests
{
    private const string Cpf = "12345678901";

    [Fact]
    public void AcumulaMotivosIndependentesPorColuna()
    {
        var linha = Ler(estipulante: "", cpf: "", competencia: "13/2026", ano: "2026", premio: "-10",
            matricula: new string('x', 51), negocioPublicId: "incorreto");
        var erros = ValidarCampos(linha, null, 0, false, out var valor);

        Assert.Null(valor);
        Assert.Equal(6, erros.Count);
        Assert.Contains("CPF (coluna CPF) vazio.", erros);
        Assert.Contains("Estipulante (coluna ESTIPULANTE) vazio.", erros);
        Assert.Contains(erros, erro => erro.Contains("MATRI") && erro.Contains("mais de 50 caracteres"));
        Assert.Contains(erros, erro => erro.Contains("COMPETENCIA: “13/2026”") && erro.Contains("Coluna ANO: “2026”"));
        Assert.Contains(erros, erro => erro.Contains("Prêmio zero ou negativo (coluna PREMIO: “-10”)"));
        Assert.Contains(erros, erro => erro.Contains("ID inválido na coluna ID NEGÓCIO CRM"));
    }

    [Theory]
    [InlineData("abc", null, 0, "CPF inválido (coluna CPF).")]
    [InlineData("12345678901", "12345678901", 0, "CPF (coluna CPF) não encontrado no cadastro.")]
    [InlineData("12345678901", "12345678901", 2, "CPF (coluna CPF) associado a mais de um cliente no cadastro.")]
    public void DistingueProblemasDeCpf(string cpf, string? normalizado, int encontrados, string esperado)
    {
        var linha = Ler(cpf: cpf);
        Assert.Equal(esperado, Assert.Single(ValidarCampos(linha, normalizado, encontrados, false, out _)));
    }

    [Theory]
    [InlineData("sucesso")]
    [InlineData("vinculado")]
    public void MatriculaAusenteNaoBloqueiaENaoAlteraStatus(string status)
    {
        var linha = Ler(matricula: "");
        Assert.Empty(ValidarCampos(linha, Cpf, 1, false, out var valor));
        var log = Log(linha, status, "Negócio apto.", valor, 42);
        Assert.Equal(status, log.Status);
        Assert.Equal("42", log.ClienteChave);
        Assert.Equal("Matrícula não informada — a linha será importada sem referência de contrato.", Assert.Single(log.Alertas));
    }

    [Fact]
    public void MatriculaLongaRejeitaMesmoComOsOutrosCamposValidos()
    {
        var linha = Ler(matricula: new string('1', 51));
        Assert.Contains("mais de 50 caracteres", Assert.Single(ValidarCampos(linha, Cpf, 1, false, out _)));
    }

    [Theory]
    [InlineData("", "Prêmio (coluna PREMIO) vazio.")]
    [InlineData("abc", "Prêmio inválido (coluna PREMIO: “abc”).")]
    [InlineData("0", "Prêmio zero ou negativo (coluna PREMIO: “0”).")]
    [InlineData("0,001", "Prêmio fora do limite (coluna PREMIO: “0,001”).")]
    public void DistingueProblemasDePremio(string premio, string esperado)
    {
        var linha = Ler(premio: premio);
        Assert.StartsWith(esperado, Assert.Single(ValidarCampos(linha, Cpf, 1, false, out var valor)));
        Assert.Null(valor);
    }

    [Fact]
    public void DistingueEstipulanteLongoDeCompetenciaAusente()
    {
        var linha = Ler(estipulante: new string('a', 151), competencia: "");
        Assert.Equal(["Estipulante (coluna ESTIPULANTE) com mais de 150 caracteres.",
            "Competência (coluna COMPETENCIA) vazia. Informe mês e ano da parcela."],
            ValidarCampos(linha, Cpf, 1, false, out _));
    }

    [Fact]
    public void DuasLinhasSemMatriculaDaMesmaIdentidadeSaoAmbiguasMesmoComPremioInvalido()
    {
        var primeira = Ler(matricula: "");
        var segunda = Ler(matricula: "", estipulante: "  carteira  ", cpf: "123.456.789-01", premio: "x") with { Ordem = 2 };
        var outraCompetencia = Ler(matricula: "", competencia: "12/2026") with { Ordem = 3 };
        var identificada = Ler(matricula: "0001") with { Ordem = 4 };

        var repetidas = IdentificarLinhasRepetidasSemMatricula([primeira, segunda, outraCompetencia, identificada]);
        Assert.Equal([1, 2], repetidas.Order());
        foreach (var linha in new[] { primeira, segunda })
        {
            var erros = ValidarCampos(linha, Cpf, 1, repetidas.Contains(linha.Ordem), out var valor);
            Assert.Contains(erros, erro => erro.Contains("sem matrícula. Preencha a coluna MATRICULA"));
            Assert.Empty(Log(linha, "nao_importado", string.Join("; ", erros), valor, 42).Alertas);
        }
    }

    [Theory]
    [InlineData("03/11/2026", "", 11, 2026)]
    [InlineData("2026-11-03T12:00:00", "", 11, 2026)]
    [InlineData("11/2026", "", 11, 2026)]
    [InlineData("202611", "", 11, 2026)]
    [InlineData("11", "2026", 11, 2026)]
    [InlineData("31/11/2026", "", 0, 0)]
    [InlineData("   ", "", 0, 0)]
    public void LeFormatosDeCompetenciaEPreservaOTextoOriginal(string texto, string ano, int mesEsperado, int anoEsperado)
    {
        var linha = Ler(competencia: texto, ano: ano);
        Assert.Equal((mesEsperado, anoEsperado), (linha.CompetenciaMes, linha.CompetenciaAno));
        var log = Log(linha, "nao_importado", "Motivo", 20, 42);
        Assert.Equal(texto, log.CompetenciaTexto);
        Assert.Equal(mesEsperado == 0 ? null : new PeriodoCompetenciaDto(mesEsperado, anoEsperado), log.Competencia);
    }

    [Fact]
    public void LeSerialExcelComFracaoDeDia()
    {
        var serial = new DateTime(2026, 11, 3, 12, 0, 0).ToOADate().ToString(CultureInfo.InvariantCulture);
        var linha = Ler(competencia: serial);
        Assert.Equal((11, 2026), (linha.CompetenciaMes, linha.CompetenciaAno));
    }

    private static ImportacaoPlanilhaLinha Ler(string estipulante = "Carteira", string cpf = Cpf,
        string competencia = "11/2026", string ano = "", string premio = "20", string matricula = "0001", string negocioPublicId = "")
    {
        var original = new ImportacaoLinhaOriginal(estipulante, matricula, "Cliente", cpf, competencia, ano, "", premio, "", negocioPublicId);
        using var stream = new MemoryStream(PlanilhaPendenciasXlsx.Gerar([new ImportacaoPendenciaLinha(original, "")]));
        return Assert.Single(PlanilhaXlsxLeitor.Ler(stream).Linhas);
    }
}
