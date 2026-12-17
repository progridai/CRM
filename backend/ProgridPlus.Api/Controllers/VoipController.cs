using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Voip;
using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/voip")]
[Authorize(Policy = "DiscadorVoip")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VoipController(VoipServico servico, ILogger<VoipController> logger) : ControllerBase
{
    [HttpGet("configuracao")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> ObterConfiguracao(CancellationToken ct) =>
        ExecutarAsync(async () => Ok(await servico.ObterAsync(ct)));

    [HttpPut("configuracao")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> SalvarConfiguracao(SalvarVoipRequest request, CancellationToken ct) =>
        ExecutarAsync(async () => Ok(await servico.SalvarAsync(request, UsuarioId, ct)));

    [HttpGet("clientes/{clienteId:guid}/historico")]
    public Task<IActionResult> Historico(Guid clienteId, [FromQuery] int pagina = 1, CancellationToken ct = default) =>
        ExecutarAsync(async () => Ok(await servico.HistoricoAsync(clienteId, pagina, ct)));

    [HttpPost("ligar")]
    public async Task<IActionResult> Ligar(LigarVoipRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await servico.LigarAsync(request, UsuarioId, ct));
        }
        catch (VoipFalha ex)
        {
            return Falha(ex);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError("Erro interno ao iniciar a ligação VoIP. Tipo={TipoExcecao} TraceId={TraceId}",
                ex.GetType().Name, HttpContext.TraceIdentifier);
            return Falha(new VoipFalha(500, "erro_interno", "Erro interno ao iniciar a ligação."));
        }
    }

    private long UsuarioId => HttpContext.Items["UsuarioId"] is long id ? id
        : throw new VoipFalha(401, "usuario_ausente", "Usuário não identificado.");

    private async Task<IActionResult> ExecutarAsync(Func<Task<IActionResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (VoipFalha ex)
        {
            return Falha(ex);
        }
    }

    private ObjectResult Falha(VoipFalha ex) =>
        IntegracaoHttp.Problema(HttpContext, ex.Status, ex.Message, null, ex.Falha is null ? null : [ex.Falha],
            new Dictionary<string, object?> { ["codigo"] = ex.Codigo, ["message"] = ex.Message });
}
