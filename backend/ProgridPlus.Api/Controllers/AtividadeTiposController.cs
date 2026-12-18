using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/atividade-tipos")]
[Authorize(Policy = "CrmAcesso")]
public sealed class AtividadeTiposController(AtividadeTipoServico servico) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken ct) => Ok(await servico.ListarAsync(false, ct));

    [HttpGet("todos")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> ListarTodos(CancellationToken ct) => Ok(await servico.ListarAsync(true, ct));

    [HttpPost]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> Criar(SalvarAtividadeTipoCommand cmd, CancellationToken ct) =>
        AlterarAsync(async usuarioId => StatusCode(StatusCodes.Status201Created, await servico.CriarAsync(cmd, usuarioId, ct)));

    [HttpPut("{publicId:guid}")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> Editar(Guid publicId, SalvarAtividadeTipoCommand cmd, CancellationToken ct) =>
        AlterarAsync(async usuarioId => Resultado(await servico.EditarAsync(publicId, cmd, usuarioId, ct)));

    [HttpPatch("{publicId:guid}/status")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> AlterarStatus(Guid publicId, AlterarStatusAtividadeTipoCommand cmd, CancellationToken ct) =>
        AlterarAsync(async usuarioId => Resultado(await servico.AlterarStatusAsync(publicId, cmd.Ativo, usuarioId, ct)));

    [HttpDelete("{publicId:guid}")]
    [Authorize(Policy = "Administrador")]
    public Task<IActionResult> Excluir(Guid publicId, CancellationToken ct) =>
        AlterarAsync(async _ => await servico.ExcluirAsync(publicId, ct) ? NoContent() : TipoNaoEncontrado());

    private IActionResult Resultado(AtividadeTipoDto? tipo) => tipo is null ? TipoNaoEncontrado() : Ok(tipo);

    private NotFoundObjectResult TipoNaoEncontrado() => NotFound(new { message = "Tipo de atividade não encontrado." });

    private async Task<IActionResult> AlterarAsync(Func<long, Task<IActionResult>> acao)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId) return Unauthorized();
        try
        {
            return await acao(usuarioId);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (AtividadeTipoConflitoException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return TipoNaoEncontrado();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(new { message = "Já existe um tipo com esse código. Escolha outro nome." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "fk_atividade_tipo" or "fk_atividade_atalho_tipo" })
        {
            return Conflict(new { message = "Este tipo está em uso por atividades ou atividades rápidas. Você pode desativá-lo." });
        }
    }
}

public sealed record AlterarStatusAtividadeTipoCommand(
    [property: System.Text.Json.Serialization.JsonRequired] bool Ativo);
