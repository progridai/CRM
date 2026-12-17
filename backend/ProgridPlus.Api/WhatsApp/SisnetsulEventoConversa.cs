using System.Globalization;
using System.Text.Json;
using ProgridPlus.Api.Contatos;

namespace ProgridPlus.Api.WhatsApp;

internal sealed record SisnetsulEventoConversa(
    string Id, bool Atendimento, DateTime OcorridoEm, string Numero, string Canal,
    string? Agente, string? Fila, string? Protocolo)
{
    internal static SisnetsulEventoConversa? Ler(string payload)
    {
        using var json = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = int.MaxValue });
        var raiz = json.RootElement;
        if (raiz.ValueKind != JsonValueKind.Object ||
            raiz.TryGetProperty("teste", out var teste) && teste.ValueKind == JsonValueKind.True ||
            !raiz.TryGetProperty("dados", out var dados) || dados.ValueKind != JsonValueKind.Object)
            return null;

        var id = Texto(raiz, "id");
        var evento = Texto(raiz, "evento");
        var numero = TelefoneBrasileiro.Normalizar(Texto(dados, "numero"));
        var canal = Texto(dados, "canal");
        if (id is null || evento is not ("atendimento" or "encerramento") || numero is null ||
            VariantesTelefone(numero).Length == 0 || canal is null || canal.Any(c => !char.IsAsciiDigit(c)) ||
            !DateTimeOffset.TryParse(Texto(raiz, "data"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var data))
            return null;

        return new(id, evento == "atendimento", data.UtcDateTime, numero, canal,
            Texto(dados, "agente"), Texto(dados, "fila"), Texto(dados, "protocolo"));
    }

    internal static string[] VariantesTelefone(string? numero)
    {
        var normalizado = TelefoneBrasileiro.Normalizar(numero);
        if (normalizado is null || normalizado.Any(c => !char.IsAsciiDigit(c)))
            return [];

        var nacional = normalizado[2..];
        string? variante = nacional.Length switch
        {
            11 when nacional[2] == '9' && nacional[3] is >= '6' and <= '9' => nacional.Remove(2, 1),
            10 when nacional[2] is >= '6' and <= '9' => nacional.Insert(2, "9"),
            _ => null,
        };
        return variante is null ? [nacional, normalizado] : [nacional, normalizado, variante, "55" + variante];
    }

    private static string? Texto(JsonElement obj, string chave) =>
        obj.TryGetProperty(chave, out var valor) && valor.ValueKind == JsonValueKind.String &&
        valor.GetString()?.Trim() is { Length: > 0 and <= 250 } texto ? texto : null;
}
