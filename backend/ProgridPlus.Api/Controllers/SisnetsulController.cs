using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.WhatsApp;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/whatsapp/sisnetsul")]
[Authorize(Policy = "Administrador")]
public sealed class SisnetsulController(ILogger<SisnetsulController> logger) : ControllerBase
{
    [HttpGet]
    public Task<SisnetsulDiretorio> ObterDiretorio(
        [FromServices] SisnetsulDiretorioConsulta diretorio, CancellationToken ct) => diretorio.ObterAsync(ct);

    [HttpPost("sincronizar")]
    public async Task<IActionResult> Sincronizar(
        [FromServices] SisnetsulSincronizador sincronizador, CancellationToken ct)
    {
        try
        {
            return Ok(await sincronizador.SincronizarAsync(null, ct));
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning("Sincronização manual Sisnetsul não concluída: {Motivo}", ex.Message);
            return UnprocessableEntity(new { message = ex.Message });
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError("Sincronização manual Sisnetsul falhou ({Tipo}).", ex.GetType().Name);
            return StatusCode(500, new { message = "Não foi possível salvar a sincronização com a Sisnetsul." });
        }
    }

    [HttpGet("operadores/{operadorId:long}")]
    public async Task<IActionResult> ObterVinculo(
        long operadorId, [FromServices] WhatsAppServico whatsapp, CancellationToken ct)
    {
        try { return Ok(new { vinculo = await whatsapp.ObterVinculoSisnetsulAsync(operadorId, ct) }); }
        catch (InvalidOperationException ex) { return UnprocessableEntity(new { message = ex.Message }); }
    }

    [HttpPut("operadores/{operadorId:long}")]
    public async Task<IActionResult> SalvarVinculo(
        long operadorId, SalvarSisnetsulVinculo pedido, [FromServices] WhatsAppServico whatsapp, CancellationToken ct)
    {
        try
        {
            await whatsapp.SalvarVinculoSisnetsulAsync(operadorId, pedido, ct);
            return NoContent();
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return UnprocessableEntity(new { message = ex.Message }); }
    }
}
