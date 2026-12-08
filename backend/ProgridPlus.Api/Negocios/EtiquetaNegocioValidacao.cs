using System.Globalization;
using System.Text;

namespace ProgridPlus.Api.Negocios;

public static class EtiquetaNegocioValidacao
{
    public static (string Nome, string NomeNormalizado, string Cor) Normalizar(SalvarEtiquetaNegocioCommand cmd)
    {
        var nome = cmd.Nome?.Trim();
        if (string.IsNullOrEmpty(nome) || nome.Length > 60)
            throw new ArgumentException("Informe um nome de até 60 caracteres para a etiqueta.");

        if (cmd.Cor is not ("indigo" or "azul" or "verde" or "ambar" or "roxo" or "rosa" or "turquesa" or "cinza"))
            throw new ArgumentException("Escolha uma cor da paleta de etiquetas.");

        var chave = new StringBuilder();
        foreach (var letra in nome.Normalize(NormalizationForm.FormD).EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(letra) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark))
                chave.Append(Rune.ToLowerInvariant(letra).ToString());
        }

        if (string.IsNullOrWhiteSpace(chave.ToString()))
            throw new ArgumentException("Informe um nome válido para a etiqueta.");

        return (nome, chave.ToString(), cmd.Cor);
    }
}
