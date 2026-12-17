using ProgridPlus.Api.Infraestrutura;
using System.Text.Json;

namespace ProgridPlus.Api.WhatsApp;

internal static class SisnetsulCatalogoParser
{
    internal static IReadOnlyList<SisnetsulAgente> Agentes(JsonElement json) =>
        LerLista(json, null, ["usuarios", "users"], (item, caminho) =>
            new SisnetsulAgente(Id(item, caminho), Obrigatorio(item, caminho + ".nome", "nome", "name"),
                Strings(item, "filas", caminho)), a => a.Id);

    internal static IReadOnlyList<SisnetsulFila> Filas(JsonElement json) =>
        LerLista(json, null, ["filas", "queues"], (item, caminho) =>
            new SisnetsulFila(Id(item, caminho), Obrigatorio(item, caminho + ".nome", "nome", "name"),
                Strings(item, "canais", caminho), Booleano(Campo(item, "padrao")) == true), f => f.Id);

    internal static IReadOnlyList<SisnetsulTemplate> Templates(JsonElement json, string canal) =>
        LerLista(json, canal, ["templates", "modelos", "message_templates", "messageTemplates"], (item, caminho) =>
            Template(item, canal, caminho), t => (t.Modelo.Nome, t.Modelo.Idioma));

    private static SisnetsulTemplate Template(JsonElement item, string canal, string caminho)
    {
        var nome = Obrigatorio(item, caminho + ".name", "name", "nome");
        var idioma = Obrigatorio(item, caminho + ".idioma", "idioma", "language");
        var status = Obrigatorio(item, caminho + ".status", "status").ToUpperInvariant();
        var categoria = (Texto(item, "categoria") ?? Texto(item, "category"))?.ToUpperInvariant();
        var externo = TextoOuNumero(Campo(item, "id"));
        if (nome.Length > 160) throw Invalido(caminho + ".name", "Nome do modelo excede o limite.");
        if (idioma.Length > 20) throw Invalido(caminho + ".idioma", "Idioma excede o limite.");
        if (status.Length > 32) throw Invalido(caminho + ".status", "Status excede o limite.");
        if (categoria?.Length > 32) throw Invalido(caminho + ".categoria", "Categoria excede o limite.");
        if (externo?.Length > 100) throw Invalido(caminho + ".id", "Identificador excede o limite.");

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
        var body = Campo(item, "body");
        var texto = Texto(item, "corpo") ?? Texto(corpo, "texto") ?? Texto(corpo, "text")
            ?? Texto(item, "body") ?? Texto(body, "text") ?? Texto(body, "texto")
            ?? Texto(corpoMeta, "text") ?? Texto(corpoMeta, "texto");
        if (string.IsNullOrWhiteSpace(texto)) throw Invalido(caminho + ".corpo.texto", "Texto do modelo ausente.");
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

    private static IReadOnlyList<T> LerLista<T, TChave>(JsonElement json, string? canal,
        string[] campos, Func<JsonElement, string, T> converter, Func<T, TChave> chave)
    {
        var caminho = "$";
        var caminhoTotal = "$.total";
        JsonElement total = default;
        var envelopes = campos.Concat(["data", "dados", "items", "results", "result", "records", "rows"]).ToArray();
        for (var nivel = 0; json.ValueKind == JsonValueKind.Object && nivel < 3; nivel++)
        {
            foreach (var flag in new[] { "success", "sucesso" })
            {
                var valor = Campo(json, flag);
                if (valor.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) continue;
                if (Booleano(valor) == false)
                    throw new RespostaIntegracaoException("RespostaNegativa",
                        "A Sisnetsul informou que a consulta não foi concluída.", caminho + "." + flag);
                if (Booleano(valor) is null)
                    throw Invalido(caminho + "." + flag, "Indicador de sucesso inválido.");
            }

            var canalRetornado = Campo(json, "canal");
            if (canal is not null && canalRetornado.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null)
                && TextoOuNumero(canalRetornado) != canal)
                throw Invalido(caminho + ".canal", "O canal da resposta diverge do canal solicitado.");

            var totalNesteNivel = Campo(json, "total");
            if (totalNesteNivel.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
            {
                total = totalNesteNivel;
                caminhoTotal = caminho + ".total";
            }

            var envelope = envelopes.FirstOrDefault(nome =>
                Campo(json, nome).ValueKind is JsonValueKind.Array or JsonValueKind.Object);
            if (envelope is null)
                throw Invalido(caminho + "." + campos[0], "Lista de resultados ausente.");
            json = Campo(json, envelope);
            caminho += "." + envelope;
        }

        if (json.ValueKind != JsonValueKind.Array) throw Invalido(caminho, "Esperava uma lista de resultados.");
        if (total.ValueKind != JsonValueKind.Undefined && Numero(total) != json.GetArrayLength())
            throw Invalido(caminhoTotal, "O total informado não coincide com a lista retornada.");

        var resultado = json.EnumerateArray().Select((item, indice) => converter(item, $"{caminho}[{indice}]")).ToArray();
        if (resultado.DistinctBy(chave).Count() != resultado.Length)
            throw Invalido(caminho, "A lista contém identificadores repetidos.");
        return resultado;
    }

    private static long Id(JsonElement item, string caminho) =>
        Numero(Campo(item, "id")) is > 0 and var id ? id : throw Invalido(caminho + ".id", "Identificador inválido.");

    private static long? Numero(JsonElement item) => long.TryParse(TextoOuNumero(item),
        System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var numero) ? numero : null;

    internal static bool? Booleano(JsonElement item) => item.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String when bool.TryParse(item.GetString(), out var valor) => valor,
        _ => null,
    };

    private static string? TextoOuNumero(JsonElement item) => item.ValueKind switch
    {
        JsonValueKind.String => item.GetString()?.Trim(),
        JsonValueKind.Number => item.GetRawText(),
        _ => null,
    };

    private static string[] Strings(JsonElement item, string campo, string caminho)
    {
        var valores = Campo(item, campo);
        if (valores.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return [];
        if (valores.ValueKind != JsonValueKind.Array) throw Invalido(caminho + "." + campo, "Esperava uma lista.");
        return valores.EnumerateArray().Where(v => v.ValueKind != JsonValueKind.Null)
            .Select(v => TextoOuNumero(v) ?? throw Invalido(caminho + "." + campo, "Valor da lista inválido."))
            .Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }

    private static string Obrigatorio(JsonElement item, string caminho, params string[] campos) =>
        campos.Select(campo => Texto(item, campo)?.Trim()).FirstOrDefault(texto => !string.IsNullOrEmpty(texto))
        ?? throw Invalido(caminho, "Campo obrigatório ausente ou inválido.");

    private static RespostaIntegracaoException Invalido(string caminho, string mensagem) =>
        new("ContratoJson", mensagem, caminho);

    internal static string? Texto(JsonElement item, string chave) =>
        Campo(item, chave) is { ValueKind: JsonValueKind.String } valor ? valor.GetString() : null;

    internal static JsonElement Campo(JsonElement item, string chave)
    {
        if (item.ValueKind != JsonValueKind.Object) return default;
        if (item.TryGetProperty(chave, out var valor)) return valor;
        foreach (var campo in item.EnumerateObject())
            if (campo.Name.Equals(chave, StringComparison.OrdinalIgnoreCase)) return campo.Value;
        return default;
    }
}
