using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProgridPlus.Api.Comtele;

public sealed class ComteleClient(HttpClient http)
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
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, "send"));
        request.Headers.Add("auth-key", chave);
        request.Content = JsonContent.Create(new
        {
            Sender = sender ?? string.Empty,
            Receivers = string.Join(',', telefones),
            Content = conteudo,
        }, options: JsonSerializerOptions.Default);

        try
        {
            using var response = await http.SendAsync(request, ct);
            var codigo = (int)response.StatusCode;
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return response.StatusCode switch
                {
                    HttpStatusCode.BadRequest => new("erro", codigo, null, "A Comtele rejeitou os dados do lote."),
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                        new("erro", codigo, null, "A Comtele recusou a credencial.", Interromper: true),
                    HttpStatusCode.TooManyRequests =>
                        new("erro", codigo, null, "Limite de requisições da Comtele atingido.", Interromper: true),
                    _ when codigo >= 500 => new("resultado_incerto", codigo, null, "Falha na Comtele durante o envio."),
                    _ => new("erro", codigo, null, "A Comtele recusou o lote."),
                };
            }

            ComteleResposta? dados;
            try
            {
                dados = await response.Content.ReadFromJsonAsync<ComteleResposta>(cancellationToken: ct);
            }
            catch (JsonException)
            {
                return new("resultado_incerto", codigo, null, "A Comtele retornou uma resposta inválida.");
            }

            var id = dados?.Object?.RequestUniqueId;
            // O campo é um identificador. A mensagem livre do fornecedor pode incluir dados da requisição.
            if (id is not { Length: > 0 and <= 128 } || id.Equals(chave, StringComparison.OrdinalIgnoreCase) ||
                id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
            {
                id = null;
            }

            return dados?.Success switch
            {
                true => new("aceito", codigo, id, "Lote aceito pela Comtele."),
                false => new("erro", codigo, id, "A Comtele informou falha no lote."),
                _ => new("resultado_incerto", codigo, id, "A resposta da Comtele não confirmou o aceite."),
            };
        }
        catch (OperationCanceledException)
        {
            return new("resultado_incerto", null, null, "A chamada terminou sem confirmação da Comtele.");
        }
        catch (HttpRequestException)
        {
            return new("resultado_incerto", null, null, "Falha de comunicação com a Comtele.");
        }
    }

    private sealed record ComteleResposta(bool? Success, ComteleObjeto? Object);
    private sealed record ComteleObjeto(string? RequestUniqueId);
}
