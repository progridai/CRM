using System.Text.Json;

namespace ProgridPlus.Api.WhatsApp;

internal static class SisnetsulCatalogoParser
{
    internal static IReadOnlyList<SisnetsulAgente> Agentes(JsonElement json) =>
        LerLista(json, "success", "usuarios", item =>
            new SisnetsulAgente(Id(item), Obrigatorio(item, "nome"), Strings(item, "filas")), a => a.Id);

    internal static IReadOnlyList<SisnetsulFila> Filas(JsonElement json) =>
        LerLista(json, "success", "filas", item =>
            new SisnetsulFila(Id(item), Obrigatorio(item, "nome"), Strings(item, "canais"),
                Campo(item, "padrao").ValueKind == JsonValueKind.True), f => f.Id);

    internal static IReadOnlyList<SisnetsulTemplate> Templates(JsonElement json, string canal)
    {
        if (Texto(json, "canal") != canal) throw new JsonException();
        return LerLista(json, "sucesso", "templates", item => Template(item, canal),
            t => (t.Modelo.Nome, t.Modelo.Idioma));
    }

    private static SisnetsulTemplate Template(JsonElement item, string canal)
    {
        var nome = Obrigatorio(item, "name", 160);
        var idioma = Obrigatorio(item, "idioma", 20);
        var status = Obrigatorio(item, "status", 32).ToUpperInvariant();
        var categoria = Texto(item, "categoria")?.ToUpperInvariant();
        var id = Campo(item, "id");
        var externo = id.ValueKind == JsonValueKind.Number ? id.GetRawText() : Texto(item, "id");
        if (categoria?.Length > 32 || externo?.Length > 100) throw new JsonException();

        var componentes = Campo(item, "componentes");
        if (componentes.ValueKind != JsonValueKind.Array) componentes = Campo(item, "components");
        JsonElement Componente(string tipo) => componentes.ValueKind == JsonValueKind.Array
            ? componentes.EnumerateArray().FirstOrDefault(c =>
                string.Equals(Texto(c, "type") ?? Texto(c, "tipo"), tipo, StringComparison.OrdinalIgnoreCase))
            : default;

        var cabecalho = Campo(item, "cabecalho");
        var corpo = Campo(item, "corpo");
        var corpoMeta = Componente("BODY");
        var cabecalhoMeta = Componente("HEADER");
        var texto = Texto(corpo, "texto") ?? Texto(corpoMeta, "text") ?? Texto(corpoMeta, "texto");
        if (string.IsNullOrWhiteSpace(texto)) throw new JsonException();
        var inicio = Texto(item, "cabecalho") ?? Texto(cabecalho, "texto") ?? Texto(cabecalhoMeta, "text");
        var rodape = Texto(corpo, "rodape") ?? Texto(item, "rodape")
            ?? Texto(Campo(item, "rodape"), "texto") ?? Texto(Componente("FOOTER"), "text");
        var botoes = Campo(item, "botoes");
        if (botoes.ValueKind != JsonValueKind.Array) botoes = Campo(item, "buttons");
        if (botoes.ValueKind != JsonValueKind.Array) botoes = Campo(corpo, "botoes");
        if (botoes.ValueKind != JsonValueKind.Array) botoes = Campo(Componente("BUTTONS"), "buttons");
        var botoesJson = botoes.ValueKind == JsonValueKind.Array ? botoes.GetRawText() : "[]";

        var regex = WhatsAppTemplateMensagem.Marcadores();
        var chaves = regex.Matches(inicio + "\n" + texto).Select(m => m.Groups[1].Value).ToArray();
        var formato = Texto(item, "parameterFormat") ?? Texto(item, "parameter_format");
        formato ??= chaves.Any(chave => char.IsAsciiLetter(chave[0])) ? "NAMED" : "POSITIONAL";
        formato = formato.ToUpperInvariant();
        var formatoCabecalho = Texto(item, "formatoCabecalho") ?? Texto(cabecalhoMeta, "format");
        var variaveis = new List<WhatsAppTemplateVariavelDto>();
        var suportado = (formato is "POSITIONAL" or "NAMED")
            && (formatoCabecalho is null || formatoCabecalho.Equals("TEXT", StringComparison.OrdinalIgnoreCase))
            && !(rodape?.Contains("{{", StringComparison.Ordinal) ?? false)
            && !botoesJson.Contains("{{", StringComparison.Ordinal)
            && WhatsAppTemplateCsv.AdicionarVariaveis(cabecalhoMeta.ValueKind == JsonValueKind.Object ? cabecalhoMeta : cabecalho, "header", inicio, nome, formato, variaveis)
            && WhatsAppTemplateCsv.AdicionarVariaveis(corpoMeta.ValueKind == JsonValueKind.Object ? corpoMeta : corpo, "body", texto, nome, formato, variaveis)
            && (formato != "POSITIONAL" || chaves.Distinct().Count() == variaveis.Count);

        if (suportado)
        {
            for (var i = 0; i < variaveis.Count; i++)
            {
                var variavel = variaveis[i];
                var componente = variavel.Componente == "header" ? cabecalho : corpo;
                var exemplo = variavel.Exemplo ?? Exemplo(componente, variavel.Chave);
                if (exemplo is null) continue;
                variaveis[i] = variavel with
                {
                    Exemplo = exemplo,
                    CampoPadrao = WhatsAppTemplateMensagem.CampoPadrao(nome, formato, variavel.Chave,
                        variavel.Componente == "header" ? inicio : texto, exemplo, variavel.CampoPadrao),
                };
            }
        }

        return new(new(canal, nome, externo, idioma, categoria, status,
            formato == "NAMED" ? "NAMED" : "POSITIONAL", inicio, texto, rodape, botoesJson,
            suportado ? variaveis : [], item.GetRawText(), suportado, 0),
            Texto(item, "motivoRejeicao"), Texto(item, "qualidade"));
    }

    private static string? Exemplo(JsonElement componente, string chave)
    {
        var exemplos = Campo(componente, "exemplos");
        var direto = Texto(exemplos, chave);
        if (direto is not null) return direto;

        var variaveis = Campo(componente, "variaveis");
        if (variaveis.ValueKind != JsonValueKind.Array) return null;
        return variaveis.EnumerateArray().Where(v =>
            (Texto(v, "chave") ?? Texto(v, "nome") ?? Texto(v, "param_name"))?.Trim('{', '}', ' ') == chave)
            .Select(v => Texto(v, "exemplo") ?? Texto(v, "example")).FirstOrDefault(v => v is not null);
    }

    private static IReadOnlyList<T> LerLista<T, TChave>(JsonElement json, string sucesso, string campo,
        Func<JsonElement, T> converter, Func<T, TChave> chave)
    {
        var itens = Campo(json, campo);
        var total = Campo(json, "total");
        if (Campo(json, sucesso).ValueKind != JsonValueKind.True || itens.ValueKind != JsonValueKind.Array ||
            (total.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null)
             && (total.ValueKind != JsonValueKind.Number || !total.TryGetInt32(out var quantidade)
                 || quantidade != itens.GetArrayLength())))
            throw new JsonException();

        var resultado = itens.EnumerateArray().Select(converter).ToArray();
        if (resultado.DistinctBy(chave).Count() != resultado.Length) throw new JsonException();
        return resultado;
    }

    private static long Id(JsonElement item) => Campo(item, "id") is { ValueKind: JsonValueKind.Number } id
        && id.TryGetInt64(out var valor) && valor > 0 ? valor : throw new JsonException();

    private static string[] Strings(JsonElement item, string campo)
    {
        var valores = Campo(item, campo);
        if (valores.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return [];
        if (valores.ValueKind != JsonValueKind.Array) throw new JsonException();
        return valores.EnumerateArray().Where(v => v.ValueKind != JsonValueKind.Null)
            .Select(v => v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : throw new JsonException())
            .Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }

    private static string Obrigatorio(JsonElement item, string chave, int limite = int.MaxValue) =>
        Texto(item, chave)?.Trim() is { Length: > 0 } texto && texto.Length <= limite ? texto : throw new JsonException();

    private static string? Texto(JsonElement item, string chave) =>
        Campo(item, chave) is { ValueKind: JsonValueKind.String } valor ? valor.GetString() : null;

    private static JsonElement Campo(JsonElement item, string chave) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(chave, out var valor) ? valor : default;
}
