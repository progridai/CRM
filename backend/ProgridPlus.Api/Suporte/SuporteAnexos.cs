using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace ProgridPlus.Api.Suporte;

internal static class SuporteAnexos
{
    public const int MaxArquivos = 5;
    public const int MaxPorArquivo = 10 * 1024 * 1024;
    public const int MaxRequisicao = MaxArquivos * MaxPorArquivo + 1024 * 1024;

    private const int BytesToken = 32;

    private static readonly Dictionary<string, string[]> Extensoes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = [".jpg", ".jpeg", ".jfif"],
        ["image/png"] = [".png"],
        ["image/apng"] = [".apng"],
        ["image/gif"] = [".gif"],
        ["image/webp"] = [".webp"],
        ["image/avif"] = [".avif"],
        ["image/bmp"] = [".bmp"],
        ["image/tiff"] = [".tif", ".tiff"],
        ["image/x-icon"] = [".ico"],
        ["image/vnd.microsoft.icon"] = [".ico"],
        ["image/heic"] = [".heic"],
        ["image/heif"] = [".heif"],
        ["image/svg+xml"] = [".svg"],
        ["application/pdf"] = [".pdf"],
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = [".xlsx"],
        ["application/vnd.ms-excel"] = [".xls", ".csv"],
        ["text/csv"] = [".csv"],
        ["application/csv"] = [".csv"],
        ["application/octet-stream"] = [".xlsx", ".xls", ".csv"],
        ["text/plain"] = [".csv"]
    };

    public static string GerarTokenPublico() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(BytesToken));

    public static bool TokenPublicoValido(string token) =>
        token.Length == 43 &&
        token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public static string NomeSeguro(IFormFile arquivo) => Path.GetFileName(arquivo.FileName.Replace('\\', '/'));

    public static string TipoDeConteudo(IFormFile arquivo) =>
        string.IsNullOrEmpty(arquivo.ContentType) ? "application/octet-stream" : arquivo.ContentType.ToLowerInvariant();

    public static bool Valido(IFormFile arquivo)
    {
        var nome = NomeSeguro(arquivo);
        return nome.Length is > 0 and <= 255 && !nome.Any(char.IsControl) &&
            arquivo.Length is > 0 and <= MaxPorArquivo &&
            Extensoes.TryGetValue(TipoDeConteudo(arquivo), out var extensoes) &&
            extensoes.Contains(Path.GetExtension(nome), StringComparer.OrdinalIgnoreCase);
    }
}
