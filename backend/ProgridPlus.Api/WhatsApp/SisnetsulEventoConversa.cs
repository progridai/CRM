using System.Globalization;
using System.Text.Json;
using ProgridPlus.Api.Contatos;

namespace ProgridPlus.Api.WhatsApp;

internal sealed record SisnetsulEventoConversa(
    string Id, string Tipo, DateTime OcorridoEm, string Numero, string Canal,
    string? Agente, string? Fila, string? Protocolo)
{
    internal bool Atendimento => Tipo == "atendimento";
    internal bool MensagemEnviada => Tipo == "mensagem";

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
        if (id is null || evento is not ("atendimento" or "encerramento" or "mensagem") || numero is null ||
            VariantesTelefone(numero).Length == 0 || canal is null || canal.Any(c => !char.IsAsciiDigit(c)) ||
            !DateTimeOffset.TryParse(Texto(raiz, "data"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var data))
            return null;

        if (evento == "mensagem" && (!EhMensagemEnviada(dados) || !DataComFuso(raiz)))
            return null;

        return new(id, evento, data.UtcDateTime, numero, canal,
            Texto(dados, "agente"), Texto(dados, "fila"), Texto(dados, "protocolo"));
    }

    private static bool EhMensagemEnviada(JsonElement dados)
    {
        var temFromMe = dados.TryGetProperty("fromMe", out var fromMe);
        var temDirecao = dados.TryGetProperty("direcao", out var direcao);
        return (temFromMe || temDirecao)
            && (!temFromMe || fromMe.ValueKind == JsonValueKind.True)
            && (!temDirecao || direcao.ValueKind == JsonValueKind.String && direcao.GetString() == "outbound");
    }

    private static bool DataComFuso(JsonElement raiz)
    {
        var data = raiz.GetProperty("data");
        var texto = Texto(raiz, "data");
        return data.TryGetDateTimeOffset(out _) && texto is { Length: >= 20 }
            && (texto.EndsWith('Z') || texto[^6] is '+' or '-');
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
