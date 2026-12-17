using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;

namespace ProgridPlus.Api.Infraestrutura;

public sealed record FalhaIntegracaoHttp(
    string Integracao, string Operacao, string Metodo, string? UrlExterna, int? StatusHttpExterno,
    long TempoMs, JsonElement? CorpoEnviado, string? TrechoResposta, string Tipo, string TipoExcecao, string Mensagem,
    string? CaminhoJson, string TraceId);

internal sealed class FalhaIntegracaoHttpException(IReadOnlyList<FalhaIntegracaoHttp> detalhes)
    : InvalidOperationException(detalhes[0].Mensagem)
{
    internal IReadOnlyList<FalhaIntegracaoHttp> Detalhes { get; } = detalhes;
}

internal sealed class RespostaIntegracaoException(string tipo, string mensagem, string? caminho = null) : Exception(mensagem)
{
    internal string Tipo { get; } = tipo;
    internal string? Caminho { get; } = caminho;
}

internal static partial class IntegracaoHttp
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const int LimiteResposta = 10 * 1024 * 1024;
    private const int LimiteTrecho = 2000;
    private static readonly HashSet<string> CamposDiagnostico = new(StringComparer.Ordinal)
    {
        "canal", "status", "statuscode", "httpstatus", "code", "total", "sucesso", "success",
        "templates", "modelos", "messagetemplates", "usuarios", "users", "filas", "queues", "canais",
        "data", "dados", "items", "results", "result", "records", "rows", "error", "errors",
        "corpo", "body", "texto", "text", "message", "mensagem", "detail", "name", "nome", "id",
        "language", "idioma", "template", "templatelanguage", "categoria", "category", "campanhaid",
        "titulo", "destinatarios", "abriratendimento", "filadisparo", "agentedisparo", "variaveis",
        "token", "password", "apikey", "secret",
    };

    internal static string TraceId(IHttpContextAccessor? accessor) =>
        accessor?.HttpContext?.TraceIdentifier ?? Activity.Current?.Id ?? Guid.NewGuid().ToString("N");

    internal static ObjectResult Problema(HttpContext contexto, int status, string titulo, string? mensagem,
        IReadOnlyList<FalhaIntegracaoHttp>? detalhes, IReadOnlyDictionary<string, object?>? extras = null)
    {
        var problema = new ProblemDetails { Status = status, Title = titulo, Detail = mensagem };
        problema.Extensions["traceId"] = contexto.TraceIdentifier;
        if (detalhes is not null) problema.Extensions["detalhes"] = detalhes;
        if (extras is not null)
            foreach (var (chave, valor) in extras)
                problema.Extensions.Add(chave, valor);

        return new ObjectResult(problema) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    internal static async Task<(int Status, T Conteudo)> ExecutarAsync<T>(
        HttpClient http, ILogger logger, string integracao, string operacao, HttpMethod metodo,
        string baseUrl, string rota, string? credencial, object? corpo, int timeoutSegundos,
        string traceId, Func<JsonElement, T> interpretar, CancellationToken ct)
    {
        var relogio = Stopwatch.StartNew();
        Uri? uri = null;
        int? status = null;
        string? respostaBruta = null;
        JsonElement? enviado = null;
        try
        {
            uri = ResolverUri(baseUrl, rota);
            if (uri is null)
                throw new RespostaIntegracaoException("Configuracao", $"Configure um endereço HTTPS válido para {integracao}.");

            if (corpo is not null) enviado = JsonSerializer.SerializeToElement(corpo, Json);
            if (string.IsNullOrWhiteSpace(credencial) || credencial.Any(char.IsControl))
                throw new RespostaIntegracaoException("Configuracao", $"Configure uma credencial válida para {integracao}.");
            if (timeoutSegundos <= 0)
                throw new RespostaIntegracaoException("Configuracao", $"Configure um tempo limite válido para {integracao}.");
            if (enviado is { } dados && dados.TryGetProperty("canal", out var canal)
                && (canal.ValueKind != JsonValueKind.String || canal.GetString() is not { Length: >= 10 and <= 30 } numero
                    || numero.Any(c => !char.IsAsciiDigit(c))))
                throw new RespostaIntegracaoException("Configuracao", "O canal configurado deve conter apenas dígitos.", "$.canal");

            using var pedido = new HttpRequestMessage(metodo, uri);
            pedido.Headers.Add("x-api-key", credencial);
            if (enviado is { } payload)
                pedido.Content = new StringContent(payload.GetRawText(), Encoding.UTF8, "application/json");

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSegundos));
            using var resposta = await http.SendAsync(pedido, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            status = (int)resposta.StatusCode;
            await resposta.Content.LoadIntoBufferAsync(LimiteResposta, timeout.Token);
            respostaBruta = await resposta.Content.ReadAsStringAsync(timeout.Token);
            if (!resposta.IsSuccessStatusCode)
                throw new RespostaIntegracaoException("HttpStatus", $"{integracao} respondeu com HTTP {status}.");

            using var json = JsonDocument.Parse(respostaBruta);
            return (status.Value, interpretar(json.RootElement));
        }
        catch (Exception ex) when ((ex is RespostaIntegracaoException or JsonException or HttpRequestException
            or IOException or OperationCanceledException or FormatException) && !ct.IsCancellationRequested)
        {
            var (tipo, mensagem, caminho) = Descrever(ex, integracao);
            var detalhe = new FalhaIntegracaoHttp(integracao, operacao, metodo.Method, UrlSegura(uri, credencial),
                status, relogio.ElapsedMilliseconds, enviado is { } corpoJson
                    ? JsonSerializer.SerializeToElement(Mascarar(corpoJson, credencial), Json) : null,
                TrechoSeguro(respostaBruta, credencial), tipo, ex.GetType().Name, mensagem,
                caminho is not null && CaminhoSeguro().IsMatch(caminho) ? Limpar(caminho, credencial) : null, traceId);
            logger.LogWarning("Falha em integração HTTP. TraceId {TraceId}. Detalhes {Detalhes}",
                traceId, JsonSerializer.Serialize(detalhe, Json));
            throw new FalhaIntegracaoHttpException([detalhe]);
        }
    }

    private static (string Tipo, string Mensagem, string? Caminho) Descrever(Exception ex, string integracao) => ex switch
    {
        RespostaIntegracaoException contrato => (contrato.Tipo, contrato.Message, contrato.Caminho),
        JsonException json => ("JsonException",
            $"JSON inválido na resposta de {integracao} (linha {(json.LineNumber ?? 0) + 1}, byte {json.BytePositionInLine ?? 0}).", json.Path ?? "$"),
        OperationCanceledException or HttpRequestException { InnerException: TimeoutException } =>
            ("Timeout", $"A chamada a {integracao} excedeu o tempo limite.", null),
        HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError } =>
            ("TLS", $"Falha ao estabelecer a conexão TLS com {integracao}.", null),
        HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } =>
            ("DNS", $"Falha ao resolver o endereço de {integracao}.", null),
        HttpRequestException transporte => ($"HttpRequestException/{transporte.HttpRequestError}",
            $"Falha HTTP ao comunicar com {integracao} ({transporte.HttpRequestError}).", null),
        IOException => ("IOException", $"Falha ao ler a resposta de {integracao}.", null),
        _ => ("FormatException", $"A requisição para {integracao} contém um formato inválido.", null),
    };

    internal static Uri? ResolverUri(string baseUrl, string rota) =>
        Uri.TryCreate(baseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var endereco)
        && endereco.Scheme == Uri.UriSchemeHttps && endereco.UserInfo.Length == 0
        && endereco.Query.Length == 0 && endereco.Fragment.Length == 0
        && Uri.TryCreate(endereco, rota.TrimStart('/'), out var uri)
        && uri.Scheme == endereco.Scheme && uri.Authority == endereco.Authority && uri.UserInfo.Length == 0
            ? uri : null;

    internal static string? UrlSegura(Uri? uri, string? credencial = null) =>
        uri is null ? null : Limpar(uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped), credencial);

    private static string? TrechoSeguro(string? corpo, string? credencial)
    {
        if (string.IsNullOrWhiteSpace(corpo)) return null;
        try
        {
            using var json = JsonDocument.Parse(corpo);
            var seguro = JsonSerializer.Serialize(Mascarar(json.RootElement, credencial), Json);
            return seguro.Length > LimiteTrecho ? seguro[..LimiteTrecho] : seguro;
        }
        catch (JsonException)
        {
            return $"[Resposta fora do formato JSON, {corpo.Length} caracteres. Conteúdo omitido.]";
        }
    }

    private static object? Mascarar(JsonElement valor, string? credencial, string campo = "", int profundidade = 0)
    {
        if (profundidade >= 6) return "[…]";
        if (campo is "destinatarios" or "recipients" or "numeros" or "telefones" or "variaveis"
            or "senha" or "password" or "secret" or "token" or "accesstoken" or "refreshtoken" or "idtoken"
            or "apikey" or "clientsecret" or "connectionstring")
            return "[omitido]";
        if (valor.ValueKind == JsonValueKind.Object)
        {
            var campos = new Dictionary<string, object?>();
            foreach (var item in valor.EnumerateObject().Take(30))
            {
                var chave = NormalizarCampo(item.Name);
                if (CamposDiagnostico.Contains(chave))
                    campos[Limpar(item.Name, credencial)] = Mascarar(item.Value, credencial, chave, profundidade + 1);
            }
            if (valor.EnumerateObject().Count() > campos.Count)
                campos["[outros campos]"] = "[omitidos]";
            return campos;
        }
        if (valor.ValueKind == JsonValueKind.Array)
            return valor.EnumerateArray().Take(8).Select(item => Mascarar(item, credencial, campo, profundidade + 1)).ToArray();
        if (valor.ValueKind is JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null)
            return valor.Clone();
        if (campo is "canal" or "status" or "total" or "httpstatus" or "statuscode" or "code" or "language" or "idioma"
            or "template" or "templatelanguage" or "categoria" or "category")
        {
            var texto = Limpar(valor.ToString(), credencial);
            return IdentificadorSeguro().IsMatch(texto) ? texto : "[omitido]";
        }
        return "[omitido]";
    }

    private static string NormalizarCampo(string nome) =>
        string.Concat(nome.Where(char.IsAsciiLetterOrDigit)).ToLowerInvariant();

    private static string Limpar(string texto, string? credencial)
    {
        if (string.IsNullOrEmpty(credencial)) return texto;
        return texto.Replace(credencial, "[omitido]", StringComparison.Ordinal)
            .Replace(Uri.EscapeDataString(credencial), "[omitido]", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"\A[$a-zA-Z0-9_ .:/\[\]-]{1,200}\z", RegexOptions.CultureInvariant)]
    private static partial Regex CaminhoSeguro();

    [GeneratedRegex(@"\A[a-zA-Z0-9_-]{1,100}\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdentificadorSeguro();
}
