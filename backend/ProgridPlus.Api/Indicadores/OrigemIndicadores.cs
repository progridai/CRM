using System.Text.RegularExpressions;
using ProgridPlus.Api.Importacoes;

namespace ProgridPlus.Api.Indicadores;

internal sealed partial record OrigemIndicadores(string Empresa, string ChaveEmpresa, string Apolice, string NomeApolice)
{
    internal const string SemVinculo = "SEM VÍNCULO";

    internal static OrigemIndicadores Ler(string? origem)
    {
        var texto = origem?.Trim() ?? "";
        var numeros = NumeroIsolado().Matches(texto);
        var nome = EspacosOuSeparadoresSoltos().Replace(NumeroIsolado().Replace(texto, " "), " ")
            .Trim(' ', '-', '/', '–', '—', '.', ',', ':', ';', '(', ')', '[', ']');
        var empresa = nome.Length == 0 ? "Sem vínculo" : nome;
        var chave = empresa.ToUpperInvariant();

        var apolice = numeros.Select(n => n.Value)
            .FirstOrDefault(n => n.Length == 10 && n[2] == '.' && n[6] == '.' && ImportacaoNegociosServico.ChaveApolice(n) == n)
            ?? numeros.LastOrDefault()?.Value;
        return new OrigemIndicadores(empresa, chave, apolice ?? chave, apolice ?? empresa);
    }

    [GeneratedRegex(@"(?<![\p{L}\p{M}\p{N}])\d+(?:\.\d+)*(?![\p{L}\p{M}\p{N}])", RegexOptions.CultureInvariant)]
    private static partial Regex NumeroIsolado();

    [GeneratedRegex(@"\s*(?:[-/–—]\s*){2,}|\s+", RegexOptions.CultureInvariant)]
    private static partial Regex EspacosOuSeparadoresSoltos();
}
