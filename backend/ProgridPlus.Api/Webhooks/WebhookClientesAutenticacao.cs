using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace ProgridPlus.Api.Webhooks;

internal sealed class WebhookClientesAutenticacao(IOptionsMonitor<AuthenticationSchemeOptions> opcoes,
    ILoggerFactory logs, UrlEncoder encoder, WebhookTokens tokens) : AuthenticationHandler<AuthenticationSchemeOptions>(opcoes, logs, encoder)
{
    internal const string NomeEsquema = "WebhookClientes";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = LerToken(Request.Headers);
        if (token is null || token.Length != WebhookTokens.TamanhoToken || !token.All(Uri.IsHexDigit))
            return AuthenticateResult.Fail("Token de webhook inválido ou ausente.");

        var id = await tokens.AutenticarClientesAsync(token, Context.RequestAborted);
        if (id is null)
            return AuthenticateResult.Fail("Token de webhook inválido ou ausente.");

        var identidade = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.Value.ToString())], Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidade), Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Logger.LogWarning("Operação {Operacao}, HTTP {Status}, traceId {TraceId}.",
            "WebhookClientes", StatusCodes.Status401Unauthorized, Context.TraceIdentifier);
        Response.Headers.WWWAuthenticate = "Bearer";
        return base.HandleChallengeAsync(properties);
    }

    private static string? LerToken(IHeaderDictionary headers)
    {
        if (headers.TryGetValue("X-Webhook-Token", out var direto))
            return direto.Count == 1 && !headers.ContainsKey("Authorization") ? direto[0]?.Trim() : null;

        return headers.Authorization.Count == 1
            && AuthenticationHeaderValue.TryParse(headers.Authorization[0], out var bearer)
            && string.Equals(bearer.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            ? bearer.Parameter
            : null;
    }
}
