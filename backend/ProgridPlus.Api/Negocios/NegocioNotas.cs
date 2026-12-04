namespace ProgridPlus.Api.Negocios;

public static class NegocioNotas
{
    public static string? Normalizar(string? notas)
    {
        var normalizadas = notas?.Trim();
        if (normalizadas is { Length: > 2000 })
            throw new ArgumentException("As observações devem ter no máximo 2000 caracteres.");

        return string.IsNullOrEmpty(normalizadas) ? null : normalizadas;
    }
}
