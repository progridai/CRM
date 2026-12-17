using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Comtele;
using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/sms")]
[Authorize(Policy = "Comtele")]
public sealed class SmsController(ComteleServico sms) : ControllerBase
{
    [HttpGet("/api/integracoes/comtele")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> ObterConfiguracao(CancellationToken ct) =>
        ExecutarAsync(() => sms.ObterConfiguracaoAsync(ct));

    [HttpPut("/api/integracoes/comtele")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> SalvarConfiguracao(SalvarComteleRequest request, CancellationToken ct) =>
        ExecutarAsync(() => sms.SalvarConfiguracaoAsync(request, UsuarioId, ct));

    [HttpGet("negocios/{negocioId:guid}/telefones")]
    public Task<IActionResult> ObterTelefones(Guid negocioId, CancellationToken ct) =>
        ExecutarAsync(() => sms.ObterFichaAsync(negocioId, ct));

    [HttpPost("negocios/{negocioId:guid}/enviar")]
    public Task<IActionResult> EnviarFicha(Guid negocioId, SmsFichaRequest request, CancellationToken ct) =>
        ExecutarAsync(() => sms.EnviarFichaAsync(negocioId, request, UsuarioId, ct));

    [HttpGet("clientes/{clienteId:guid}/historico")]
    public Task<IActionResult> HistoricoCliente(Guid clienteId, int pagina = 1, CancellationToken ct = default) =>
        ExecutarAsync(() => sms.ListarHistoricoClienteAsync(clienteId, pagina, ct));

    [HttpPost("disparos/preview")]
    public Task<IActionResult> Preparar(SmsSelecaoRequest request, CancellationToken ct) =>
        ExecutarAsync(() => sms.PrepararAsync(request, ct));

    [HttpPost("disparos")]
    public Task<IActionResult> EnviarMassa(SmsMassaRequest request, CancellationToken ct) =>
        ExecutarAsync(() => sms.EnviarMassaAsync(request, UsuarioId, ct));

    [HttpGet("disparos")]
    public Task<IActionResult> ListarDisparos(int pagina = 1, CancellationToken ct = default) =>
        ExecutarAsync(() => sms.ListarDisparosAsync(pagina, ct));

    [HttpGet("disparos/{id:guid}")]
    public Task<IActionResult> ObterDisparo(Guid id, CancellationToken ct) =>
        ExecutarAsync(() => sms.ObterDisparoAsync(id, ct));

    private long UsuarioId => HttpContext.Items["UsuarioId"] is long id ? id
        : throw new ComteleFalha(403, "Contexto do usuário indisponível.");

    private async Task<IActionResult> ExecutarAsync<T>(Func<Task<T>> acao)
    {
        try
        {
            var resultado = await acao();
            if (resultado is SmsDisparoDto { Falhas.Count: > 0 } envio)
                return IntegracaoHttp.Problema(HttpContext, 502, "Um ou mais lotes do SMS falharam ou ficaram sem confirmação.",
                    "Consulte o resultado do disparo antes de enviar novamente.", envio.Falhas,
                    new Dictionary<string, object?> { ["disparo"] = envio });

            return Ok(resultado);
        }
        catch (ComteleFalha ex)
        {
            return IntegracaoHttp.Problema(HttpContext, ex.Status, ex.Message, null, null,
                new Dictionary<string, object?> { ["message"] = ex.Message });
        }
    }
}
