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

    internal const string MesesImportadosSql = $"""
        FROM crm.importacao_operacao o
        WHERE {OperacaoMensalSql} AND o.tipo_operacao = 'IMPORTACAO'
          AND EXISTS (SELECT 1 FROM crm.importacao_negocio i WHERE i.importacao_operacao_id = o.id)
        """;

    // Um mês importado continua sendo o ciclo atual mesmo se sua carteira ficar vazia.
    internal const string AtualSql = $"""
        (SELECT MAX({PeriodoSql})
         {MesesImportadosSql})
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

    // Um ID compartilhado tem uma única ficha. Use o último vínculo aberto,
    // ou o último histórico se todos já foram encerrados.
    internal static string PeriodoAtividade(string negocio) => $"""
        (SELECT COALESCE(MAX({PeriodoSql}) FILTER (WHERE i.encerrado_por_operacao_id IS NULL), MAX({PeriodoSql}))
         {VinculosSql}
         WHERE {OperacaoMensalSql} AND i.negocio_id = {negocio}.id)
        """;

    internal static string MesmoCiclo(string negocio, string origem) =>
        $"({PeriodoAtividade(negocio)} IS NOT DISTINCT FROM {PeriodoAtividade(origem)})";

    internal static string NoPeriodo(string negocio, string periodo, bool aberto = true, bool somenteImportacao = false) => $"""
        EXISTS (SELECT 1 {VinculosSql}
            WHERE {OperacaoMensalSql} AND i.negocio_id = {negocio}.id AND {PeriodoSql} = {periodo}
            {(aberto ? "AND i.encerrado_por_operacao_id IS NULL" : "")}
            {(somenteImportacao ? "AND o.tipo_operacao = 'IMPORTACAO'" : "")})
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

    // Campanhas e alertas automáticos continuam restritos ao ciclo atual sem vínculos compartilhados.
    internal static string Operavel(string negocio) => $"""
        ({NoPeriodoOuSemCiclo(negocio, AtualSql)} AND NOT {TemOutroPeriodo(negocio, AtualSql)})
        """;
}
