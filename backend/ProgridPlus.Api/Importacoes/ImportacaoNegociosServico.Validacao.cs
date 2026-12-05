using System.Globalization;

namespace ProgridPlus.Api.Importacoes;

public sealed partial class ImportacaoNegociosServico
{
    private const string AlertaMatricula = "Matrícula não informada — a linha será importada sem referência de contrato.";
    private const string MatriculaRepetidaSemReferencia = "A planilha tem mais de uma linha do mesmo cliente, ESTIPULANTE e COMPETENCIA sem matrícula. Preencha a coluna MATRICULA para distinguir os contratos.";
    private const string CobradorInvalido = "O valor da coluna COBRADOR não identifica uma única cobradora ativa. Confira o nome no cadastro.";

    internal static List<string> ValidarCampos(ImportacaoPlanilhaLinha linha, string? cpfNormalizado, int clientesEncontrados,
        bool repetidaSemMatricula, out decimal? valor)
    {
        var erros = new List<string>();
        if (linha.Cpf.Length == 0)
            erros.Add("CPF (coluna CPF) vazio.");
        else if (cpfNormalizado is null)
            erros.Add("CPF inválido (coluna CPF).");
        else if (clientesEncontrados == 0)
            erros.Add("CPF (coluna CPF) não encontrado no cadastro.");
        else if (clientesEncontrados > 1)
            erros.Add("CPF (coluna CPF) associado a mais de um cliente no cadastro.");

        if (linha.Estipulante.Length == 0)
            erros.Add("Estipulante (coluna ESTIPULANTE) vazio.");
        else if (linha.Estipulante.Length > 150)
            erros.Add("Estipulante (coluna ESTIPULANTE) com mais de 150 caracteres.");

        if (linha.Matricula.Length > 50)
            erros.Add("Matrícula ou referência (coluna MATRICULA, APOLICE, CONTRATO ou REFERENCIA) com mais de 50 caracteres.");

        if (linha.CompetenciaMes == 0)
        {
            var competencia = linha.Original.CompetenciaTexto.Trim();
            var ano = linha.Original.AnoTexto.Trim();
            var anoLido = ano.Length == 0 ? "" : $" Coluna ANO: {ValorExibido(ano)}.";
            erros.Add(competencia.Length == 0
                ? "Competência (coluna COMPETENCIA) vazia. Informe mês e ano da parcela." + anoLido
                : $"Competência inválida (coluna COMPETENCIA: {ValorExibido(competencia)}). Use mês/ano, de 2000 a 2100." + anoLido);
        }

        valor = ValidarPremio(linha.Premio, erros);
        if (linha.NegocioPublicId.Length > 0 && !Guid.TryParse(linha.NegocioPublicId, out _))
            erros.Add("ID inválido na coluna ID NEGÓCIO CRM. Informe um ID de negócio válido ou deixe a coluna vazia.");
        if (repetidaSemMatricula && clientesEncontrados == 1)
            erros.Add(MatriculaRepetidaSemReferencia);
        return erros;
    }

    internal static string? MotivoNomeDivergente(string nomePlanilha, string nomeCadastrado) =>
        ComparacaoNomePessoa.Compativel(nomePlanilha, nomeCadastrado)
            ? null
            : $"Nome diferente do cadastro (planilha: {ValorExibido(nomePlanilha)}; cadastro: {ValorExibido(nomeCadastrado)}).";

    private static string ValorExibido(string valor) => $"“{(valor.Length <= 80 ? valor : valor[..80] + "…")}”";

    private static decimal? ValidarPremio(string texto, List<string> erros)
    {
        var limpo = texto.Replace("R$", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
        var cultura = limpo.LastIndexOf(',') > limpo.LastIndexOf('.')
            ? CultureInfo.GetCultureInfo("pt-BR") : CultureInfo.InvariantCulture;
        if (limpo.Length == 0)
            erros.Add("Prêmio (coluna PREMIO) vazio. Informe o valor individual da dívida.");
        else if (!decimal.TryParse(limpo, NumberStyles.Number | NumberStyles.AllowExponent, cultura, out var valor))
            erros.Add($"Prêmio inválido (coluna PREMIO: {ValorExibido(texto)}). Informe um valor numérico.");
        else if (valor <= 0)
            erros.Add($"Prêmio zero ou negativo (coluna PREMIO: {ValorExibido(texto)}). Informe um valor maior que zero.");
        else if (valor is < 0.005m or > 999_999_999_999.99m)
            erros.Add($"Prêmio fora do limite (coluna PREMIO: {ValorExibido(texto)}). Informe um valor que, arredondado para centavos, fique entre 0,01 e 999.999.999.999,99.");
        else
            return decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
        return null;
    }

    internal static HashSet<int> IdentificarLinhasRepetidasSemMatricula(IEnumerable<ImportacaoPlanilhaLinha> linhas) => linhas
        .Where(l => l.Matricula.Length == 0 && l.CompetenciaMes != 0 && l.Estipulante.Length is > 0 and <= 150)
        .Select(l => (Linha: l, Cpf: NormalizarCpf(l.Cpf)))
        .Where(l => l.Cpf is not null)
        .GroupBy(l => (l.Cpf, Estipulante: ChaveTexto(l.Linha.Estipulante), l.Linha.CompetenciaMes, l.Linha.CompetenciaAno))
        .Where(g => g.Count() > 1)
        .SelectMany(g => g.Select(l => l.Linha.Ordem)).ToHashSet();
}
