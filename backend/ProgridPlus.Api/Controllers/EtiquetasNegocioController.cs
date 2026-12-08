using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/etiquetas-negocio")]
public sealed class EtiquetasNegocioController(EtiquetasNegocioServico servico) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken ct) => Ok(await servico.ListarAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Criar(SalvarEtiquetaNegocioCommand cmd, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return Unauthorized();

        try
        {
            var etiqueta = await servico.CriarAsync(cmd, usuarioId, ct);
            return StatusCode(StatusCodes.Status201Created, etiqueta);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (PostgresException ex) when (NomeDuplicado(ex))
        {
            return Conflict(new { message = "Já existe uma etiqueta com esse nome." });
        }
    }

    [HttpPut("{publicId:guid}")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> Editar(Guid publicId, SalvarEtiquetaNegocioCommand cmd, CancellationToken ct)
    {
        try
        {
            var etiqueta = await servico.EditarAsync(publicId, cmd, ct);
            return etiqueta is null ? NotFound(new { message = "Etiqueta ativa não encontrada." }) : Ok(etiqueta);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (PostgresException ex) when (NomeDuplicado(ex))
        {
            return Conflict(new { message = "Já existe uma etiqueta com esse nome." });
        }
    }

    [HttpDelete("{publicId:guid}")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> Desativar(Guid publicId, CancellationToken ct) =>
        await servico.DesativarAsync(publicId, ct) ? NoContent() : NotFound(new { message = "Etiqueta ativa não encontrada." });

    [HttpPut("~/api/negocios/{publicId:guid}/etiqueta")]
    public Task<IActionResult> Aplicar(Guid publicId, AplicarEtiquetaNegocioCommand cmd, CancellationToken ct) =>
        AlterarVinculo(publicId, cmd.EtiquetaPublicId, ct);

    [HttpDelete("~/api/negocios/{publicId:guid}/etiqueta")]
    public Task<IActionResult> Remover(Guid publicId, CancellationToken ct) => AlterarVinculo(publicId, null, ct);

    private async Task<IActionResult> AlterarVinculo(Guid publicId, Guid? etiquetaPublicId, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return Unauthorized();

        try
        {
            return await servico.AlterarVinculoAsync(publicId, etiquetaPublicId, usuarioId, ct)
                ? NoContent()
                : NotFound(new { message = "Negócio ativo não encontrado." });
        }
        catch (InvalidOperationException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    private static bool NomeDuplicado(PostgresException ex) =>
        ex.SqlState == PostgresErrorCodes.UniqueViolation && ex.ConstraintName == "uq_etiqueta_negocio_nome";
}
