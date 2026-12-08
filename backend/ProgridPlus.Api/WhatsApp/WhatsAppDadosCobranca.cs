using System.Globalization;
using System.Text.RegularExpressions;

namespace ProgridPlus.Api.WhatsApp;

internal static partial class WhatsAppDadosCobranca
{
    internal const int LimiteParcela = 60;
    private static readonly TextInfo TextoPtBr = CultureInfo.GetCultureInfo("pt-BR").TextInfo;

    internal static string FormatarParcelas(IEnumerable<(short Mes, short Ano)> competencias)
    {
        var parcelas = competencias.Distinct().OrderBy(parcela => parcela.Ano).ThenBy(parcela => parcela.Mes).ToArray();
        if (parcelas.Length == 1)
            return FormattableString.Invariant($"{parcelas[0].Mes:00}/{parcelas[0].Ano:0000}");

        var mesmoAno = parcelas.Length > 1 && parcelas[0].Ano == parcelas[^1].Ano;
        var rotulos = parcelas.Select(parcela => mesmoAno
            ? FormattableString.Invariant($"{parcela.Mes:00}")
            : FormattableString.Invariant($"{parcela.Mes:00}/{parcela.Ano % 100:00}")).ToArray();
        var lista = Juntar(rotulos);
        return mesmoAno ? FormattableString.Invariant($"{lista}/{parcelas[0].Ano % 100:00}") : lista;
    }

    internal static string FormatarSeguro(IEnumerable<string?> origens, string seguroPadrao)
    {
        var nomes = origens.Select(NomeEstipulante).Where(nome => nome.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return nomes.Length == 0 ? seguroPadrao : Juntar(nomes);
    }

    private static string NomeEstipulante(string? origem)
    {
        if (string.IsNullOrWhiteSpace(origem))
            return string.Empty;

        var numero = Digito().Match(origem);
        var prefixo = numero.Success ? origem[..numero.Index] : origem;
        var palavras = prefixo.Trim().TrimEnd('-', '–', '—', '/', '.', ',', ';', ':', '(', '[', '#')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        return string.Join(' ', palavras.Select((palavra, indice) =>
        {
            var minuscula = TextoPtBr.ToLower(palavra);
            if (indice > 0 && minuscula is "de" or "da" or "do" or "das" or "dos" or "e")
                return minuscula;
            if (palavra.Length is >= 2 and <= 3 && palavra.All(char.IsUpper))
                return palavra;
            return TextoPtBr.ToTitleCase(minuscula);
        }));
    }

    private static string Juntar(string[] valores) => valores.Length switch
    {
        0 => string.Empty,
        1 => valores[0],
        _ => $"{string.Join(", ", valores[..^1])} e {valores[^1]}",
    };

    [GeneratedRegex(@"\d")]
    private static partial Regex Digito();
}
