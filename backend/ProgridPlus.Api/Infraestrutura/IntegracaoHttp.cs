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
        "sender", "receivers", "content", "ramal", "destino", "granttype", "mensagens", "anexos",
        "resposta", "expiresin", "usuario", "username", "senha", "token", "password", "apikey", "secret",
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
        var uri = ResolverUri(baseUrl, rota);
        return await ExecutarAsync(http, logger, integracao, operacao, metodo, uri, credencial, corpo,
            timeoutSegundos, traceId, pedido =>
            {
                if (string.IsNullOrWhiteSpace(credencial) || credencial.Any(char.IsControl))
                    throw new RespostaIntegracaoException("Configuracao", $"Configure uma credencial válida para {integracao}.");

                pedido.Headers.Add("x-api-key", credencial);
                if (corpo is null) return;
                var dados = JsonSerializer.SerializeToElement(corpo, Json);
                if (dados.TryGetProperty("canal", out var canal)
                    && (canal.ValueKind != JsonValueKind.String || canal.GetString() is not { Length: >= 10 and <= 30 } numero
                        || numero.Any(c => !char.IsAsciiDigit(c))))
                    throw new RespostaIntegracaoException("Configuracao", "O canal configurado deve conter apenas dígitos.", "$.canal");

                pedido.Content = new StringContent(dados.GetRawText(), Encoding.UTF8, "application/json");
            }, (_, resposta) =>
            {
                using var json = JsonDocument.Parse(resposta ?? string.Empty);
                return interpretar(json.RootElement);
            }, ct);
    }

    internal static async Task<(int Status, T Conteudo)> ExecutarAsync<T>(
        HttpClient http, ILogger logger, string integracao, string operacao, HttpMethod metodo,
        Uri? uri, string? credencial, object? corpo, int timeoutSegundos, string traceId,
        Action<HttpRequestMessage> preparar, Func<int, string?, T> interpretar, CancellationToken ct,
        bool lerSucesso = true, Func<int, bool>? aceitarStatus = null, int limiteResposta = LimiteResposta,
        bool registrarCancelamento = false, bool ocultarCaminho = false, bool permitirHttp = false)
    {
        var relogio = Stopwatch.StartNew();
        int? status = null;
        string? respostaBruta = null;
        try
        {
            if (uri is not { IsAbsoluteUri: true } || (uri.Scheme != Uri.UriSchemeHttps && !(permitirHttp && uri.Scheme == Uri.UriSchemeHttp)) || uri.UserInfo.Length != 0)
                throw new RespostaIntegracaoException("Configuracao", $"Configure um endereço HTTPS válido para {integracao}.");
            if (timeoutSegundos <= 0)
                throw new RespostaIntegracaoException("Configuracao", $"Configure um tempo limite válido para {integracao}.");

            using var pedido = new HttpRequestMessage(metodo, uri);
            preparar(pedido);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSegundos));
            using var resposta = await http.SendAsync(pedido, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            status = (int)resposta.StatusCode;
            if (!(aceitarStatus?.Invoke(status.Value) ?? resposta.IsSuccessStatusCode))
            {
                try
                {
                    respostaBruta = await LerPrefixoAsync(resposta.Content, timeout.Token);
                }
                catch (Exception ex) when ((ex is IOException or HttpRequestException or OperationCanceledException)
                    && !ct.IsCancellationRequested)
                {
                    throw new RespostaIntegracaoException("HttpStatus",
                        $"{integracao} respondeu com HTTP {status}. Não foi possível ler o corpo da resposta.");
                }

                throw new RespostaIntegracaoException("HttpStatus", $"{integracao} respondeu com HTTP {status}.");
            }

            if (lerSucesso && status != StatusCodes.Status204NoContent)
            {
                await resposta.Content.LoadIntoBufferAsync(limiteResposta, timeout.Token);
                try { respostaBruta = await resposta.Content.ReadAsStringAsync(timeout.Token); }
                catch (InvalidOperationException)
                {
                    throw new RespostaIntegracaoException("ContratoJson", "A resposta informa uma codificação de texto inválida.", "$");
                }
            }

            return (status.Value, interpretar(status.Value, respostaBruta));
        }
        catch (Exception ex) when ((ex is RespostaIntegracaoException or JsonException or HttpRequestException
            or IOException or OperationCanceledException or FormatException) && (registrarCancelamento || !ct.IsCancellationRequested))
        {
            throw new FalhaIntegracaoHttpException([RegistrarFalha(logger, integracao, operacao, metodo, uri,
                credencial, status, relogio.ElapsedMilliseconds, corpo, respostaBruta, traceId, ex,
                ct.IsCancellationRequested, ocultarCaminho)]);
        }
    }

    internal static async Task<string> LerPrefixoAsync(HttpContent conteudo, CancellationToken ct)
    {
        await using var stream = await conteudo.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        var prefixo = new char[16 * 1024];
        var lidos = await reader.ReadBlockAsync(prefixo.AsMemory(), ct);
        return new string(prefixo, 0, lidos);
    }

    internal static FalhaIntegracaoHttp RegistrarFalha(ILogger logger, string integracao, string operacao,
        HttpMethod metodo, Uri? uri, string? credencial, int? status, long tempoMs, object? corpo,
        string? respostaBruta, string traceId, Exception ex, bool cancelado = false, bool ocultarCaminho = false)
    {
        var (tipo, mensagem, caminho) = cancelado && ex is OperationCanceledException
            ? ("Cancelamento", "A chamada foi cancelada antes da confirmação.", null)
            : Descrever(ex, integracao);
        var urlDiagnostico = uri is { IsAbsoluteUri: true } && ocultarCaminho
            ? Limpar(uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped), credencial)
            : UrlSegura(uri, credencial);
        var detalhe = new FalhaIntegracaoHttp(integracao, operacao, metodo.Method, urlDiagnostico,
            status, tempoMs, corpo is null ? null
                : JsonSerializer.SerializeToElement(Mascarar(JsonSerializer.SerializeToElement(corpo, Json), credencial), Json),
            TrechoSeguro(respostaBruta, credencial), tipo, ex.GetType().Name, mensagem,
            caminho is not null && CaminhoSeguro().IsMatch(caminho) ? Limpar(caminho, credencial) : null, traceId);
        logger.LogWarning("Falha em integração HTTP. TraceId {TraceId}. Detalhes {Detalhes}",
            traceId, JsonSerializer.Serialize(detalhe, Json));
        return detalhe;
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
        uri is not { IsAbsoluteUri: true } ? null : Limpar(uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped), credencial);

    private static string? TrechoSeguro(string? corpo, string? credencial)
    {
        if (string.IsNullOrWhiteSpace(corpo)) return null;
        try
        {
            using var json = JsonDocument.Parse(corpo);
            var seguro = JsonSerializer.Serialize(Mascarar(json.RootElement, credencial, resposta: true), Json);
            return seguro.Length > LimiteTrecho ? seguro[..LimiteTrecho] : seguro;
        }
        catch (JsonException)
        {
            return $"[Resposta fora do formato JSON, {corpo.Length} caracteres. Conteúdo omitido.]";
        }
    }

    private static object? Mascarar(JsonElement valor, string? credencial, string campo = "", int profundidade = 0, bool resposta = false)
    {
        if (profundidade >= 6) return "[…]";
        if (campo is "destinatarios" or "recipients" or "numeros" or "telefones" or "variaveis"
            or "senha" or "password" or "secret" or "token" or "accesstoken" or "refreshtoken" or "idtoken"
            or "apikey" or "clientsecret" or "connectionstring" or "usuario" or "username" or "sender"
            or "receivers" or "content" or "ramal" or "destino" or "mensagens" or "anexos")
            return "[omitido]";
        if (valor.ValueKind == JsonValueKind.Object)
        {
            var campos = new Dictionary<string, object?>();
            foreach (var item in valor.EnumerateObject().Take(30))
            {
                var chave = NormalizarCampo(item.Name);
                if (CamposDiagnostico.Contains(chave))
                    campos[Limpar(item.Name, credencial)] = Mascarar(item.Value, credencial, chave, profundidade + 1, resposta);
            }
            if (valor.EnumerateObject().Count() > campos.Count)
                campos["[outros campos]"] = "[omitidos]";
            return campos;
        }
        if (valor.ValueKind == JsonValueKind.Array)
            return valor.EnumerateArray().Take(8).Select(item => Mascarar(item, credencial, campo, profundidade + 1, resposta)).ToArray();
        if (campo == "granttype")
            return valor.ValueKind == JsonValueKind.String && valor.GetString() == "client_credentials" ? "client_credentials" : "[omitido]";
        if (valor.ValueKind is JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null)
            return valor.Clone();
        if (campo is "canal" or "status" or "total" or "httpstatus" or "statuscode" or "code" or "language" or "idioma"
            or "template" or "templatelanguage" or "categoria" or "category")
        {
            var texto = Limpar(valor.ToString(), credencial);
            if (resposta)
                return campo is "status" or "httpstatus" or "statuscode" or "code" or "total"
                    && texto.Length is > 0 and <= 8 && texto.All(char.IsAsciiDigit)
                    ? texto : "[omitido]";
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
