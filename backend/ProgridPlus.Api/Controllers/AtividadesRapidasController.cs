using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "CrmAcesso")]
public class AtividadesRapidasController(
    AtividadeAtalhosConsulta consulta,
    AtividadeAtalhoComando comando,
    IAuthorizationService autorizacao) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListarTodos([FromQuery] bool somenteAtivos = true, CancellationToken ct = default)
    {
        if (!somenteAtivos && !(await autorizacao.AuthorizeAsync(User, "Administrador")).Succeeded)
            return Forbid();

        var atalhos = await consulta.ListarTodosAsync(somenteAtivos, ct);
        return Ok(atalhos);
    }

    [HttpPost]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> Criar([FromBody] SalvarAtividadeAtalhoCommand cmd, CancellationToken ct) =>
        ExecutarAsync(async () => Ok(new { publicId = await comando.CriarAsync(cmd, ct) }));

    [HttpPut("{publicId:guid}")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> Atualizar(Guid publicId, [FromBody] SalvarAtividadeAtalhoCommand cmd, CancellationToken ct) =>
        ExecutarAsync(async () =>
        {
            await comando.AtualizarAsync(publicId, cmd, ct);
            return NoContent();
        });

    [HttpDelete("{publicId:guid}")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> Excluir(Guid publicId, CancellationToken ct) =>
        ExecutarAsync(async () =>
        {
            await comando.ExcluirAsync(publicId, ct);
            return NoContent();
        });

    private async Task<IActionResult> ExecutarAsync(Func<Task<IActionResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}
