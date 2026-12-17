using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Infraestrutura;
using ProgridPlus.Api.WhatsApp;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/integracoes/sisnetsul/webhook")]
public sealed class SisnetsulWebhookController(
    CrmDbContext db,
    ILogger<SisnetsulWebhookController> logger,
    SisnetsulProcessadorWebhook? processador = null) : ControllerBase
{
    private const int LimiteCorpo = 1024 * 1024;
    private static readonly string[] CabecalhosPermitidos = ["content-type", "user-agent", "content-length"];

    [HttpPost]
    public async Task<IActionResult> Receber(CancellationToken ct)
    {
        var token = Environment.GetEnvironmentVariable("SISNETSUL_WEBHOOK_TOKEN");
        if (string.IsNullOrWhiteSpace(token))
            return Unauthorized();

        // Compara digests de tamanho fixo, inclusive quando os tokens têm comprimentos diferentes.
        var hash = CalcularHash(token);
        var tokenQuery = Request.Query["token"];
        var tokenHeader = Request.Headers["X-Webhook-Token"];
        var queryValida = tokenQuery.Count == 1 && CryptographicOperations.FixedTimeEquals(hash, CalcularHash(tokenQuery[0]!));
        var headerValido = tokenHeader.Count == 1 && CryptographicOperations.FixedTimeEquals(hash, CalcularHash(tokenHeader[0]!));
        if (!queryValida && !headerValido)
            return Unauthorized();

        if (Request.ContentLength > LimiteCorpo)
            return StatusCode(StatusCodes.Status413PayloadTooLarge);

        using var corpo = new MemoryStream();
        var buffer = new byte[8192];
        while (true)
        {
            var disponivel = Math.Min(buffer.Length, LimiteCorpo + 1 - (int)corpo.Length);
            var lidos = await Request.Body.ReadAsync(buffer.AsMemory(0, disponivel), ct);
            if (lidos == 0)
                break;

            if (corpo.Length + lidos > LimiteCorpo)
                return StatusCode(StatusCodes.Status413PayloadTooLarge);

            corpo.Write(buffer, 0, lidos);
        }

        var encoding = MediaTypeHeaderValue.TryParse(Request.ContentType, out var tipo)
            ? tipo.Encoding ?? Encoding.UTF8
            : Encoding.UTF8;
        corpo.Position = 0;
        using var leitor = new StreamReader(corpo, encoding);
        var texto = await leitor.ReadToEndAsync(ct);

        var headers = new Dictionary<string, string>();
        foreach (var nome in CabecalhosPermitidos)
        {
            if (Request.Headers.TryGetValue(nome, out var valor))
                headers.Add(nome, valor.ToString());
        }

        var evento = new SisnetsulWebhookEvento
        {
            Payload = PrepararPayload(texto),
            Headers = JsonSerializer.Serialize(headers),
            IpOrigem = HttpContext.Connection.RemoteIpAddress?.ToString(),
        };
        db.Add(evento);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            var tipoErro = ex.InnerException?.GetType().Name ?? ex.GetType().Name;
            logger.LogError("Falha ao gravar evento do webhook Sisnetsul ({TipoErro}). TraceId {TraceId}.",
                tipoErro, HttpContext.TraceIdentifier);
            return IntegracaoHttp.Problema(HttpContext, 500, "Não foi possível gravar o evento da Sisnetsul.", null, null);
        }

        if (processador is not null)
        {
            using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            prazo.CancelAfter(TimeSpan.FromSeconds(2));
            await processador.TentarProcessarAsync(evento.Id, HttpContext.TraceIdentifier, prazo.Token);
        }

        return Ok(new { ok = true });
    }

    private static byte[] CalcularHash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static string PrepararPayload(string texto)
    {
        try
        {
            using var json = JsonDocument.Parse(texto, new JsonDocumentOptions { MaxDepth = int.MaxValue });
            return texto;
        }
        catch (JsonException)
        {
            return JsonSerializer.Serialize(new { raw = texto });
        }
    }
}
