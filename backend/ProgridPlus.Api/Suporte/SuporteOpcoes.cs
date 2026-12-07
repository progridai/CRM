using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace ProgridPlus.Api.Suporte;

public sealed class SuporteOpcoes
{
    public string? WebhookUrl { get; init; }
    public string? WebhookSecret { get; init; }
    public string? CallbackKey { get; init; }
    public string? PublicBaseUrl { get; init; }
    public int HistoricoMaxMensagens { get; init; } = 10;
    public int TextoHistoricoMaxChars { get; init; } = 800;
    public int TextoNovaMaxChars { get; init; } = 16_000;
    public int PayloadMaxBytes { get; init; } = 24_000;

    public bool Disponivel =>
        !string.IsNullOrWhiteSpace(WebhookUrl) &&
        !string.IsNullOrWhiteSpace(WebhookSecret) &&
        !string.IsNullOrWhiteSpace(CallbackKey);
}

public static class SuporteBearer
{
    public static int Validar(string? authorization, string? chave)
    {
        if (string.IsNullOrWhiteSpace(chave))
            return StatusCodes.Status503ServiceUnavailable;

        if (!AuthenticationHeaderValue.TryParse(authorization, out var header) ||
            !header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(header.Parameter))
            return StatusCodes.Status401Unauthorized;

        var recebido = SHA256.HashData(Encoding.UTF8.GetBytes(header.Parameter));
        var esperado = SHA256.HashData(Encoding.UTF8.GetBytes(chave));
        return CryptographicOperations.FixedTimeEquals(recebido, esperado)
            ? StatusCodes.Status200OK
            : StatusCodes.Status401Unauthorized;
    }
}

[AttributeUsage(AttributeTargets.Method)]
internal class SuporteAnonimoAttribute : AllowAnonymousAttribute;

internal sealed class SuporteCallbackAttribute : SuporteAnonimoAttribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var opcoes = http.RequestServices.GetRequiredService<IOptions<SuporteOpcoes>>();
        var status = SuporteBearer.Validar(http.Request.Headers.Authorization, opcoes.Value.CallbackKey);
        if (status != StatusCodes.Status200OK)
            context.Result = new StatusCodeResult(status);
    }
}
