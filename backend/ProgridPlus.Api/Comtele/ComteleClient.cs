using System.Net.Http.Json;
using System.Text.Json;
using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.Comtele;

public sealed class ComteleClient(HttpClient http, ILogger<ComteleClient> logger, IHttpContextAccessor contexto)
{
    internal const string BasePadrao = "https://sms.comtele.com.br/api/v2/";
    internal const int MaxPorLote = 100;

    internal static Uri ValidarBase(string? baseUrl)
    {
        var valor = string.IsNullOrWhiteSpace(baseUrl) ? BasePadrao : baseUrl.Trim();
        if (!Uri.TryCreate(valor, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.Host != "sms.comtele.com.br" || !uri.IsDefaultPort ||
            uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0 ||
            uri.AbsolutePath.TrimEnd('/') != "/api/v2")
        {
            throw new ComteleFalha(400, "Informe a URL HTTPS da API v2 do painel antigo da Comtele.");
        }

        return new Uri(uri.GetLeftPart(UriPartial.Path).TrimEnd('/') + "/");
    }

    internal async Task<ComteleResultado> EnviarAsync(
        Uri baseUri, string chave, string? sender, string conteudo, IReadOnlyList<string> telefones, CancellationToken ct)
    {
        var payload = new
        {
            Sender = sender ?? string.Empty,
            Receivers = string.Join(',', telefones),
            Content = conteudo,
        };
        string? id = null;
        try
        {
            var (status, _) = await IntegracaoHttp.ExecutarAsync(http, logger, "Comtele", "Enviar lote de SMS",
                HttpMethod.Post, new Uri(baseUri, "send"), chave, payload, 12, IntegracaoHttp.TraceId(contexto), pedido =>
                {
                    pedido.Headers.Add("auth-key", chave);
                    pedido.Content = JsonContent.Create(payload, options: JsonSerializerOptions.Default);
                }, (_, resposta) =>
                {
                    var dados = JsonSerializer.Deserialize<ComteleResposta>(resposta ?? string.Empty, JsonSerializerOptions.Web);
                    id = dados?.Object?.RequestUniqueId;
                    if (id is not { Length: > 0 and <= 128 } || id.Equals(chave, StringComparison.OrdinalIgnoreCase)
                        || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
                        id = null;

                    if (dados?.Success == false)
                        throw new RespostaIntegracaoException("RespostaNegativa", "A Comtele informou falha no lote.", "$.Success");
                    if (dados?.Success is null)
                        throw new RespostaIntegracaoException("ContratoJson", "A resposta da Comtele não confirmou o aceite.", "$.Success");
                    return true;
                }, ct, aceitarStatus: status => status == 200, registrarCancelamento: true);
            return new("aceito", status, id, "Lote aceito pela Comtele.");
        }
        catch (FalhaIntegracaoHttpException ex)
        {
            var falha = ex.Detalhes[0];
            var codigo = falha.StatusHttpExterno;
            var resultado = falha.Tipo switch
            {
                "HttpStatus" => codigo switch
                {
                    400 => new ComteleResultado("erro", codigo, null, "A Comtele rejeitou os dados do lote."),
                    401 or 403 => new("erro", codigo, null, "A Comtele recusou a credencial.", Interromper: true),
                    429 => new("erro", codigo, null, "Limite de requisições da Comtele atingido.", Interromper: true),
                    >= 500 => new("resultado_incerto", codigo, null, "Falha na Comtele durante o envio."),
                    _ => new("erro", codigo, null, "A Comtele recusou o lote."),
                },
                "RespostaNegativa" => new("erro", codigo, id, falha.Mensagem),
                "JsonException" => new("resultado_incerto", codigo, null, "A Comtele retornou uma resposta inválida."),
                "Timeout" or "Cancelamento" => new("resultado_incerto", codigo, null, "A chamada terminou sem confirmação da Comtele."),
                _ => new("resultado_incerto", codigo, null, falha.Mensagem),
            };
            return resultado with { Falha = falha };
        }
    }

    private sealed record ComteleResposta(bool? Success, ComteleObjeto? Object);
    private sealed record ComteleObjeto(string? RequestUniqueId);
}
