using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Indicadores;
using ProgridPlus.Api.Seguranca;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/indicadores")]
public sealed class IndicadoresController(IndicadoresServico servico) : ControllerBase
{
    [HttpGet("{aba}")]
    public Task<IActionResult> Consultar(string aba, [FromQuery] IndicadoresFiltro filtro, CancellationToken ct) =>
        ExecutarAsync(aba, filtro, exportar: false, ct);

    [HttpGet("{aba}/excel")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> Exportar(string aba, [FromQuery] IndicadoresFiltro filtro, CancellationToken ct) =>
        ExecutarAsync(aba, filtro, exportar: true, ct);

    [HttpPut("meta")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> SalvarMeta(MetaIndicadores meta, CancellationToken ct)
    {
        try
        {
            return Ok(await servico.SalvarMetaAsync(meta, ct));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("meta-estipulante")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> SalvarMetaEstipulante(SalvarMetaEstipulante meta, CancellationToken ct) =>
        AlterarMetaEstipulante(() => servico.SalvarMetaEstipulanteAsync(meta, ct));

    [HttpDelete("meta-estipulante")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> RemoverMetaEstipulante([FromQuery] string chaveEmpresa, [FromQuery] string mesCobranca,
        CancellationToken ct) =>
        AlterarMetaEstipulante(() => servico.RemoverMetaEstipulanteAsync(chaveEmpresa, mesCobranca, ct));

    private async Task<IActionResult> AlterarMetaEstipulante(Func<Task> alterar)
    {
        try
        {
            await alterar();
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private async Task<IActionResult> ExecutarAsync(string aba, IndicadoresFiltro filtro, bool exportar, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioAcesso"] is not UsuarioAcesso acesso)
            return Unauthorized();

        try
        {
            var relatorio = await servico.ConsultarAsync(aba, filtro, acesso, exportar, ct);
            if (!exportar)
                return Ok(relatorio);

            return File(IndicadoresXlsx.Gerar(aba, relatorio, filtro),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"indicadores-{aba}-{relatorio.Corte:yyyy-MM-dd}.xlsx");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
