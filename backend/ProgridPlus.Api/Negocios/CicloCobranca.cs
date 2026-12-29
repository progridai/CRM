using System.Globalization;

namespace ProgridPlus.Api.Negocios;

internal static class CicloCobranca
{
    internal const string BloquearViradaSql = "SELECT pg_advisory_xact_lock(67394821);";
    internal const string OperacaoMensalSql = "o.resultado = 'SUCESSO' AND o.ano_cobranca IS NOT NULL";
    internal const string PeriodoSql = "(o.ano_cobranca * 100 + o.mes_cobranca)";
    internal const string VinculosSql = """
        FROM crm.importacao_negocio i
        JOIN crm.importacao_operacao o ON o.id = i.importacao_operacao_id
        """;

    // Um mês importado continua sendo o ciclo atual mesmo se sua carteira ficar vazia.
    internal const string AtualSql = $"""
        (SELECT MAX({PeriodoSql})
         FROM crm.importacao_operacao o
         WHERE {OperacaoMensalSql}
           AND EXISTS (SELECT 1 FROM crm.importacao_negocio i WHERE i.importacao_operacao_id = o.id))
        """;

    internal static bool TentarLerMes(string? mes, out DateOnly? periodo)
    {
        periodo = null;
        if (mes is null) return true;
        if (!DateOnly.TryParseExact($"{mes}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
            return false;
        periodo = data;
        return true;
    }

    internal static int? Numero(DateOnly? periodo) =>
        periodo is { } mes ? mes.Year * 100 + mes.Month : null;

    // Negócios legados compartilhados não identificam o ciclo da atividade.
    // Atribua uma única vez ao primeiro ciclo vinculado ao negócio.
    internal static string PrimeiroPeriodo(string negocio) => $"""
        (SELECT MIN({PeriodoSql}) {VinculosSql}
         WHERE {OperacaoMensalSql} AND i.negocio_id = {negocio}.id)
        """;

    internal static string NoPeriodo(string negocio, string periodo, bool aberto = true) => $"""
        EXISTS (SELECT 1 {VinculosSql}
            WHERE {OperacaoMensalSql} AND i.negocio_id = {negocio}.id AND {PeriodoSql} = {periodo}
            {(aberto ? "AND i.encerrado_por_operacao_id IS NULL" : "")})
        """;

    internal static string TemOutroPeriodo(string negocio, string periodo) => $"""
        EXISTS (SELECT 1 {VinculosSql}
            WHERE {OperacaoMensalSql} AND i.negocio_id = {negocio}.id AND {PeriodoSql} <> {periodo})
        """;

    internal static string SemPeriodo(string negocio) => $"""
        NOT EXISTS (SELECT 1 {VinculosSql} WHERE {OperacaoMensalSql} AND i.negocio_id = {negocio}.id)
        """;

    internal static string NoPeriodoOuSemCiclo(string negocio, string periodo) => $"""
        ({NoPeriodo(negocio, periodo)} OR ({periodo} IS NULL AND {SemPeriodo(negocio)}))
        """;

    // Há negócios legados com o mesmo ID em vários meses. Uma escrita nesses IDs
    // alteraria também a ficha dos ciclos anteriores.
    internal static string Operavel(string negocio) => $"""
        ({NoPeriodoOuSemCiclo(negocio, AtualSql)} AND NOT {TemOutroPeriodo(negocio, AtualSql)})
        """;
    internal static string PermiteAlteracaoManual(string negocio) =>
        $"({SemPeriodo(negocio)} OR {Operavel(negocio)})";
}
