using System.Net.Http.Json;
using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.Voip;

public sealed class VoipClient(IHttpClientFactory factory, ILogger<VoipClient> logger, IHttpContextAccessor contexto)
{
    public const string NomeHttpClient = "VoipClick2Call";

    public async Task<int> DispararAsync(string url, string token, string ramal, string destino, CancellationToken ct)
    {
        using var client = factory.CreateClient(NomeHttpClient);
        Uri.TryCreate(GarantirBarraFinal(url), UriKind.Absolute, out var uri);
        var payload = new { ramal, destino };
        try
        {
            var (status, _) = await IntegracaoHttp.ExecutarAsync(client, logger, "Discador VoIP", "Iniciar ligação",
                HttpMethod.Post, uri, token, payload, 20, IntegracaoHttp.TraceId(contexto), pedido =>
                {
                    if (string.IsNullOrWhiteSpace(token) || token.Any(char.IsControl)
                        || !pedido.Headers.TryAddWithoutValidation("X-Api-Token", token))
                        throw new RespostaIntegracaoException("Configuracao", "O token salvo da integração não pôde ser enviado.");

                    pedido.Content = JsonContent.Create(payload);
                }, (_, _) => true, ct, lerSucesso: false);
            return status;
        }
        catch (FalhaIntegracaoHttpException ex)
        {
            var falha = ex.Detalhes[0];
            throw (falha.Tipo, falha.StatusHttpExterno) switch
            {
                ("Timeout", _) => new VoipFalha(504, "tempo_esgotado", "A Sisnetsul não respondeu a tempo. Tente novamente.", falha),
                ("Configuracao", _) => new VoipFalha(500, "token_invalido", falha.Mensagem, falha),
                ("HttpStatus", 401 or 403) => new VoipFalha(502, "provedor",
                    "A Sisnetsul recusou o token da integração. Confira a configuração do Discador VoIP.", falha),
                ("HttpStatus", 404) => new VoipFalha(502, "provedor", "A URL da API do Discador VoIP não foi encontrada.", falha),
                ("HttpStatus", 408 or 504) => new VoipFalha(502, "provedor", "A Sisnetsul não respondeu a tempo. Tente novamente.", falha),
                ("HttpStatus", _) => new VoipFalha(502, "provedor", "A Sisnetsul não concluiu a ligação. Tente novamente em instantes.", falha),
                _ => new VoipFalha(502, "provedor_indisponivel", "Não foi possível conectar à API do Discador VoIP.", falha),
            };
        }
    }

    internal static string GarantirBarraFinal(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return url;
        return GarantirBarraFinal(uri);
    }

    internal static string GarantirBarraFinal(Uri uri)
    {
        var builder = new UriBuilder(uri);
        if (builder.Path.EndsWith('/'))
            return uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.SafeUnescaped);

        builder.Path += "/";
        return builder.Uri.GetComponents(UriComponents.AbsoluteUri, UriFormat.SafeUnescaped);
    }

}
