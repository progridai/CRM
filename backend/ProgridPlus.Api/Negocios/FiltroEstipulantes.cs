namespace ProgridPlus.Api.Negocios;

internal static class FiltroEstipulantes
{
    internal const string Sql = """
        AND (cardinality(@Estipulantes) = 0
             OR regexp_replace(n.origem, '^[[:space:]]+|[[:space:]]+$', '', 'g') = ANY(@Estipulantes))
        """;

    // Uma lista informada tem precedência, inclusive quando vazia (todos).
    internal static string[] Normalizar(IReadOnlyList<string?>? lista, string? legado) =>
        (lista ?? [legado])
            .Where(valor => !string.IsNullOrWhiteSpace(valor))
            .Select(valor => valor!.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    internal static Guid[] IdsDoRecorte(string[] estipulantes, Guid[] solicitados, IEnumerable<Guid> encontrados) =>
        estipulantes.Length == 0 ? solicitados : encontrados.Distinct().ToArray();
}
