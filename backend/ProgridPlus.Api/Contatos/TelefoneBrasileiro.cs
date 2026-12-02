using System.Text.RegularExpressions;

namespace ProgridPlus.Api.Contatos;

internal static partial class TelefoneBrasileiro
{
    public static string? Normalizar(string? telefone)
    {
        var digitos = NaoDigitos().Replace(telefone ?? string.Empty, string.Empty);
        if (digitos.StartsWith("55", StringComparison.Ordinal) && digitos.Length is 12 or 13)
            return digitos;
        if (digitos.Length is 10 or 11)
            return "55" + digitos;
        return null;
    }

    [GeneratedRegex(@"\D+")]
    private static partial Regex NaoDigitos();
}
