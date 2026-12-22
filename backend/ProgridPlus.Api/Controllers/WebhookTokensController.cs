using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Webhooks;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/integracoes/webhooks/tokens")]
[Authorize(Policy = "Administrador")]
public sealed class WebhookTokensController(WebhookTokens tokens, ILogger<WebhookTokensController> logger) : ControllerBase
{
    [HttpGet]
    public Task<IEnumerable<WebhookTokenDto>> Listar(CancellationToken ct) => tokens.ListarAsync(ct);

    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Criar([FromBody] CriarWebhookTokenRequest request, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return StatusCode(StatusCodes.Status500InternalServerError);

        var nome = request.Nome?.Trim();
        if (string.IsNullOrEmpty(nome) || nome.Length > 100 || nome.Any(char.IsControl))
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Informe um nome de serviço de até 100 caracteres.",
                Extensions = { ["traceId"] = HttpContext.TraceIdentifier },
            });

        var (credencial, token) = await tokens.CriarAsync(nome, usuarioId, ct);
        logger.LogInformation("Operação {Operacao}, HTTP {Status}, tokenId {TokenId}, usuário {UsuarioId}, traceId {TraceId}.",
            "CriarWebhookToken", StatusCodes.Status201Created, credencial.Id, usuarioId, HttpContext.TraceIdentifier);
        return StatusCode(StatusCodes.Status201Created, new { credencial, token });
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<WebhookTokenDto>> Revogar(Guid id, CancellationToken ct)
    {
        var credencial = await tokens.RevogarAsync(id, ct);
        if (credencial is null)
            return NotFound();

        logger.LogInformation("Operação {Operacao}, HTTP {Status}, tokenId {TokenId}, usuário {UsuarioId}, traceId {TraceId}.",
            "RevogarWebhookToken", StatusCodes.Status200OK, id, HttpContext.Items["UsuarioId"], HttpContext.TraceIdentifier);
        return Ok(credencial);
    }
}

public sealed record CriarWebhookTokenRequest(string? Nome);
