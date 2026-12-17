using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Infraestrutura;
using ProgridPlus.Api.Seguranca;
using ProgridPlus.Api.WhatsApp;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/integracoes/sisnetsul")]
[Authorize(Policy = "CrmAcesso")]
public sealed class SisnetsulAlertasController(
    SisnetsulAlertas alertas, ILogger<SisnetsulAlertasController> logger) : ControllerBase
{
    private const string HostHomologacao = "bravito-crm-backend-dev.lchoyg.easypanel.host";

    [HttpGet("alertas")]
    public Task<IActionResult> Notificacoes(CancellationToken ct) => Listar(kanban: false, ct);

    [HttpGet("alertas/kanban")]
    public Task<IActionResult> Kanban(CancellationToken ct) => Listar(kanban: true, ct);

    private async Task<IActionResult> Listar(bool kanban, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return Forbid();

        var administrador = HttpContext.Items["UsuarioAcesso"] is UsuarioAcesso { AcessoTotal: true };
        try
        {
            return Ok(await alertas.ListarAsync(usuarioId, administrador, kanban, ct));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return Falha(ex, "Não foi possível carregar os alertas da Sisnetsul.");
        }
    }

    [HttpPost("alertas/{id:guid}/visto")]
    public async Task<IActionResult> MarcarVisto(Guid id, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return Forbid();

        try
        {
            await alertas.MarcarVistoAsync(id, usuarioId, ct);
            return NoContent();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return Falha(ex, "Não foi possível marcar o alerta da Sisnetsul como visto.");
        }
    }

    [HttpPost("webhook/simular")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> Simular(SimularEventoSisnetsul pedido,
        [FromServices] CrmDbContext db, [FromServices] SisnetsulProcessadorWebhook processador, CancellationToken ct)
    {
        if (!string.Equals(Request.Host.Host, HostHomologacao, StringComparison.OrdinalIgnoreCase))
            return NotFound();

        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return Forbid();

        var payload = JsonSerializer.Serialize(new
        {
            id = Guid.NewGuid(),
            data = DateTimeOffset.UtcNow,
            evento = pedido.Evento,
            simuladoPor = usuarioId,
            dados = new
            {
                numero = pedido.Numero,
                canal = pedido.Canal,
                agente = pedido.Agente,
                fila = pedido.Fila,
                protocolo = pedido.Protocolo,
            },
        });
        if (SisnetsulEventoConversa.Ler(payload) is null)
            return IntegracaoHttp.Problema(HttpContext, 400, "Dados inválidos para simular um evento da Sisnetsul.", null, null);

        var evento = new SisnetsulWebhookEvento { Payload = payload };
        db.Add(evento);
        try
        {
            await db.SaveChangesAsync(ct);
            var processado = await processador.TentarProcessarAsync(evento.Id, HttpContext.TraceIdentifier, ct);
            if (!processado)
                return IntegracaoHttp.Problema(HttpContext, 503,
                    "O evento da Sisnetsul foi salvo e aguarda reprocessamento.", null, null);
            return Ok(new { id = evento.Id });
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return Falha(ex, "Não foi possível salvar o evento simulado da Sisnetsul.");
        }
    }

    private ObjectResult Falha(Exception ex, string mensagem)
    {
        logger.LogError("Operação de alertas da Sisnetsul falhou ({Tipo}). TraceId {TraceId}.",
            ex.GetType().Name, HttpContext.TraceIdentifier);
        return IntegracaoHttp.Problema(HttpContext, 500, mensagem, null, null);
    }
}

public sealed record SimularEventoSisnetsul(
    [Required, StringLength(20)] string Evento,
    [Required, StringLength(30)] string Numero,
    [Required, StringLength(20)] string Canal,
    [StringLength(250)] string? Agente,
    [StringLength(250)] string? Fila,
    [StringLength(250)] string? Protocolo);
