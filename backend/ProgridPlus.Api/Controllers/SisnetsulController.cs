using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.WhatsApp;
using ProgridPlus.Api.Infraestrutura;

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
        catch (FalhaIntegracaoHttpException ex)
        {
            return FalhaSincronizacao(ex.Message, ex.Detalhes);
        }
        catch (SisnetsulSincronizacaoBloqueada ex)
        {
            logger.LogWarning("Sincronização manual Sisnetsul recusada. TraceId {TraceId}.", HttpContext.TraceIdentifier);
            return FalhaSincronizacao(ex.Message, null);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError("Sincronização manual Sisnetsul falhou ({Tipo}).", ex.GetType().Name);
            return IntegracaoHttp.Problema(HttpContext, 500,
                "Não foi possível salvar a sincronização com a Sisnetsul.", null, null);
        }
    }

    internal ObjectResult FalhaSincronizacao(string mensagem, IReadOnlyList<FalhaIntegracaoHttp>? detalhes) =>
        IntegracaoHttp.Problema(HttpContext, 422, "Não foi possível sincronizar com a Sisnetsul.", mensagem, detalhes);

    [HttpGet("operadores")]
    public Task<IReadOnlyList<SisnetsulOperadorDto>> ListarOperadores(
        [FromServices] SisnetsulDiretorioConsulta diretorio, CancellationToken ct) =>
        diretorio.ListarOperadoresAsync(ct);

    [HttpGet("operadores/{operadorId:long}")]
    public async Task<IActionResult> ObterVinculo(
        long operadorId, [FromServices] WhatsAppServico whatsapp, CancellationToken ct)
    {
        try { return Ok(new { vinculo = await whatsapp.ObterVinculoSisnetsulAsync(operadorId, ct) }); }
        catch (InvalidOperationException ex) { return IntegracaoHttp.Problema(HttpContext, 422, ex.Message, null, null); }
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
        catch (ArgumentException ex) { return IntegracaoHttp.Problema(HttpContext, 400, ex.Message, null, null); }
        catch (InvalidOperationException ex) { return IntegracaoHttp.Problema(HttpContext, 422, ex.Message, null, null); }
    }
}
