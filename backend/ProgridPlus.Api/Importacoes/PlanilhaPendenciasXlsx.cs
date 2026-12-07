using ProgridPlus.Api.Planilhas;

namespace ProgridPlus.Api.Importacoes;

internal static class PlanilhaPendenciasXlsx
{
    public static byte[] Gerar(IReadOnlyList<ImportacaoPendenciaLinha> linhas) =>
        PlanilhaXlsx.Gerar("Pendências", Linhas(linhas));

    private static IEnumerable<object?[]> Linhas(IEnumerable<ImportacaoPendenciaLinha> linhas)
    {
        yield return ["Estipulante", "Matrícula", "Nome", "CPF", "Competência", "Ano", "Situação", "Prêmio",
            "Cobrador", "ID Negócio CRM", "Motivo"];
        foreach (var (original, motivo) in linhas)
            yield return [original.Estipulante, original.Matricula, original.Nome, original.Cpf,
                original.CompetenciaTexto, original.AnoTexto, original.Situacao, original.Premio, original.Cobrador,
                original.NegocioPublicId, motivo];
    }
}
