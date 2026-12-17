using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.VisualBasic.FileIO;

namespace ProgridPlus.Api.WhatsApp;

internal static class WhatsAppTemplateCsv
{
    internal static (IReadOnlyList<WhatsAppTemplateImportado> Templates, int Ignorados) Ler(Stream arquivo)
    {
        using var csv = new TextFieldParser(arquivo, new UTF8Encoding(true, true), false, leaveOpen: true)
        {
            HasFieldsEnclosedInQuotes = true,
        };
        csv.SetDelimiters(",");

        var colunas = csv.ReadFields() ?? [];
        var posCanal = Array.IndexOf(colunas, "canal");
        var posJson = Array.IndexOf(colunas, "json_template");
        var posOrdem = Array.IndexOf(colunas, "ordem");
        if (posCanal < 0 || posJson < 0)
            throw new ArgumentException("O CSV deve conter as colunas canal e json_template, separadas por vírgula.");

        var templates = new List<WhatsAppTemplateImportado>();
        var chaves = new HashSet<(string Canal, string Nome, string Idioma)>();
        var ignorados = 0;
        while (!csv.EndOfData)
        {
            try
            {
                var campos = csv.ReadFields();
                if (campos is null || campos.Length != colunas.Length)
                {
                    ignorados++;
                    continue;
                }

                var ordem = posOrdem >= 0 && int.TryParse(campos[posOrdem], NumberStyles.Integer, CultureInfo.InvariantCulture, out var valor)
                    ? valor : 0;
                var template = LerTemplate(campos[posCanal], campos[posJson], ordem);
                if (template is null || !chaves.Add((template.Canal, template.Nome, template.Idioma)))
                    ignorados++;
                else
                    templates.Add(template);
            }
            catch (Exception ex) when (ex is JsonException or MalformedLineException)
            {
                ignorados++;
            }
        }
        return (templates, ignorados);
    }

    private static WhatsAppTemplateImportado? LerTemplate(string canal, string json, int ordem)
    {
        if (canal.Length is < 10 or > 30 || canal.Any(c => !char.IsAsciiDigit(c)) ||
            json.Contains(@"\u0000", StringComparison.OrdinalIgnoreCase))
            return null;

        using var doc = JsonDocument.Parse(json);
        var meta = doc.RootElement;
        var nome = Texto(meta, "name");
        var idioma = Texto(meta, "language");
        var status = Texto(meta, "status") ?? "APPROVED";
        var formato = Texto(meta, "parameter_format");
        var categoria = Texto(meta, "category");
        var idExterno = Texto(meta, "id");
        if (nome is not { Length: > 0 and <= 160 } || idioma is not { Length: > 0 and <= 20 } ||
            status is not { Length: > 0 and <= 32 } || formato is not ("POSITIONAL" or "NAMED") ||
            categoria?.Length > 32 || idExterno?.Length > 100)
            return null;

        var componentes = Itens(meta, "components").ToArray();
        var tipos = componentes.Select(c => Texto(c, "type")).ToArray();
        if (tipos.Length != tipos.Distinct().Count() ||
            tipos.Any(tipo => tipo is not ("HEADER" or "BODY" or "FOOTER" or "BUTTONS")))
            return null;

        var header = componentes.FirstOrDefault(c => Texto(c, "type") == "HEADER");
        var body = componentes.FirstOrDefault(c => Texto(c, "type") == "BODY");
        var footer = componentes.FirstOrDefault(c => Texto(c, "type") == "FOOTER");
        var buttons = componentes.FirstOrDefault(c => Texto(c, "type") == "BUTTONS");
        var cabecalho = Texto(header, "text");
        var corpo = Texto(body, "text");
        var rodape = Texto(footer, "text");
        if (string.IsNullOrWhiteSpace(corpo) ||
            (header.ValueKind != JsonValueKind.Undefined && (Texto(header, "format") != "TEXT" || cabecalho is null)) ||
            rodape?.Contains("{{", StringComparison.Ordinal) == true)
            return null;

        var botoes = Itens(buttons, "buttons").ToArray();
        if (botoes.Any(b => Texto(b, "type") is not ("QUICK_REPLY" or "URL") ||
                            b.GetRawText().Contains("{{", StringComparison.Ordinal)))
            return null;

        var variaveis = new List<WhatsAppTemplateVariavelDto>();
        if (!AdicionarVariaveis(header, "header", cabecalho, nome, formato, variaveis) ||
            !AdicionarVariaveis(body, "body", corpo, nome, formato, variaveis) ||
            (formato == "POSITIONAL" && variaveis.Count != variaveis.DistinctBy(v => v.Chave).Count()))
            return null;

        return new(canal, nome, idExterno, idioma, categoria, status, formato, cabecalho, corpo,
            rodape, JsonSerializer.Serialize(botoes), variaveis, json, status == "APPROVED", ordem);
    }

    internal static bool AdicionarVariaveis(
        JsonElement componente, string tipo, string? texto, string nome, string formato,
        List<WhatsAppTemplateVariavelDto> variaveis)
    {
        if (texto is null)
            return true;

        var regex = WhatsAppTemplateMensagem.Marcadores();
        if (regex.Replace(texto, "").Contains("{{", StringComparison.Ordinal))
            return false;

        var chaves = regex.Matches(texto).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();
        if (formato == "POSITIONAL")
        {
            if (chaves.Any(chave => !int.TryParse(chave, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
                || n < 1 || chave != n.ToString(CultureInfo.InvariantCulture)))
                return false;
            chaves = chaves.OrderBy(chave => int.Parse(chave, CultureInfo.InvariantCulture)).ToArray();
        }
        else if (chaves.Any(chave => !char.IsAsciiLetter(chave[0])))
            return false;

        var exemplos = Campo(componente, "example");
        foreach (var chave in chaves)
        {
            string? exemplo;
            if (formato == "NAMED")
            {
                exemplo = Itens(exemplos, tipo + "_text_named_params")
                    .Where(item => Texto(item, "param_name") == chave)
                    .Select(item => Texto(item, "example")).FirstOrDefault();
            }
            else
            {
                var valores = Itens(exemplos, tipo + "_text");
                if (tipo == "body")
                    valores = Itens(valores.FirstOrDefault());
                var item = valores.ElementAtOrDefault(int.Parse(chave, CultureInfo.InvariantCulture) - 1);
                exemplo = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
            }

            variaveis.Add(new(chave, tipo, exemplo, WhatsAppTemplateMensagem.CampoPadrao(nome, formato, chave, texto, exemplo)));
        }
        return true;
    }

    private static JsonElement Campo(JsonElement item, string chave) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(chave, out var valor) ? valor : default;

    private static string? Texto(JsonElement item, string chave) => Campo(item, chave) switch
    {
        { ValueKind: JsonValueKind.String } valor => valor.GetString(),
        _ => null,
    };

    private static IEnumerable<JsonElement> Itens(JsonElement item, string? chave = null)
    {
        var array = chave is null ? item : Campo(item, chave);
        return array.ValueKind == JsonValueKind.Array ? array.EnumerateArray() : [];
    }
}

internal sealed record WhatsAppTemplateImportado(
    string Canal,
    string Nome,
    string? IdExterno,
    string Idioma,
    string? Categoria,
    string Status,
    string ParameterFormat,
    string? Cabecalho,
    string Corpo,
    string? Rodape,
    string Botoes,
    IReadOnlyList<WhatsAppTemplateVariavelDto> Variaveis,
    string JsonOriginal,
    bool Ativo,
    int Ordem);
