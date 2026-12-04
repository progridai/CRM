using System.Globalization;
using System.Text;

namespace ProgridPlus.Api.Importacoes;

internal static class ComparacaoNomePessoa
{
    public static bool Compativel(string nomePlanilha, string nomeCadastrado)
    {
        var planilha = Normalizar(nomePlanilha);
        var cadastro = Normalizar(nomeCadastrado);

        return planilha.SequenceEqual(cadastro, StringComparer.Ordinal)
            || (planilha.Length > 0 && cadastro.Length > 0
                && planilha[0] == cadastro[0] && planilha[^1] == cadastro[^1]);
    }

    private static string[] Normalizar(string nome)
    {
        var texto = new StringBuilder(nome.Length);
        Span<char> caracteres = stackalloc char[2];
        foreach (var rune in nome.Normalize(NormalizationForm.FormD).EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
                continue;

            if (Rune.IsLetterOrDigit(rune))
            {
                var tamanho = Rune.ToUpperInvariant(rune).EncodeToUtf16(caracteres);
                texto.Append(caracteres[..tamanho]);
            }
            else
                texto.Append(' ');
        }

        return texto.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(token => token is not ("DE" or "DA" or "DO" or "DOS" or "DAS" or "E"))
            .ToArray();
    }
}
