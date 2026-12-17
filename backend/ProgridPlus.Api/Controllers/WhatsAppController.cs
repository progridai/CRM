using ProgridPlus.Api.Infraestrutura;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Seguranca;
using ProgridPlus.Api.WhatsApp;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class WhatsAppController(
    WhatsAppServico whatsAppServico,
    ILogger<WhatsAppController> logger) : ControllerBase
{
    [HttpGet("atalho-configuracao")]
    public async Task<ActionResult<WhatsAppAtalhoConfiguracaoDto>> ObterAtalhoConfiguracao(
        CancellationToken ct)
    {
        return Ok(await whatsAppServico.ObterAtalhoConfiguracaoAsync(ct));
    }

    [HttpGet("sisnetsul/acesso-disparo")]
    public async Task<ActionResult<SisnetsulAcessoDisparoDto>> ObterAcessoDisparo(
        [FromServices] SisnetsulDiretorioConsulta diretorio, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long operadorId)
            return Forbid();

        return Ok(await diretorio.ObterAcessoDisparoAsync(operadorId, ct));
    }

    [HttpGet("contatos/{clientePublicId:guid}/negocio")]
    public async Task<ActionResult<WhatsAppNegocioContatoDto>> ObterNegocioDoContato(Guid clientePublicId, CancellationToken ct)
    {
        var negocio = await whatsAppServico.ObterNegocioDoContatoAsync(clientePublicId, ct);
        if (negocio is null) return NoContent();

        return Ok(negocio);
    }

    [HttpGet("templates")]
    public async Task<ActionResult<IReadOnlyList<WhatsAppTemplateDto>>> ListarTemplates(CancellationToken ct)
    {
        try
        {
            return Ok(await whatsAppServico.ListarTemplatesAsync(ct));
        }
        catch (InvalidOperationException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    [HttpGet("templates/mapeamentos")]
    [Authorize(Policy = "Administrador")]
    public async Task<ActionResult<IReadOnlyList<WhatsAppTemplateDeParaDto>>> ListarDePara(CancellationToken ct)
    {
        try
        {
            return Ok(await whatsAppServico.ListarDeParaAsync(ct));
        }
        catch (InvalidOperationException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    [HttpPut("templates/mapeamentos/{id}")]
    [Authorize(Policy = "Administrador")]
    public async Task<ActionResult<WhatsAppTemplateDeParaDto>> SalvarDePara(
        string id, [FromBody] WhatsAppSalvarDeParaRequest request, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return Forbid();

        Guid? templateId = null;
        if (id != "padrao")
        {
            if (!Guid.TryParse(id, out var publicId))
                return BadRequest(new { message = "Modelo inválido." });
            templateId = publicId;
        }

        try
        {
            var resultado = await whatsAppServico.SalvarDeParaAsync(templateId, request, usuarioId, ct);
            return resultado is null ? NotFound(new { message = "Modelo não encontrado no canal configurado." }) : Ok(resultado);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    [HttpPost("templates/importar")]
    [Authorize(Policy = "Administrador")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteArquivo + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteArquivo + 65536)]
    public async Task<ActionResult<WhatsAppImportacaoTemplatesDto>> ImportarTemplates(
        [FromForm] IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0 || arquivo.Length > LimiteArquivo)
            return BadRequest(new { message = "Selecione um arquivo CSV de até 5 MB." });

        try
        {
            await using var stream = arquivo.OpenReadStream();
            return Ok(await whatsAppServico.ImportarTemplatesAsync(stream, ct));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    private const long LimiteArquivo = 5 * 1024 * 1024;

    [HttpGet("disparos")]
    public async Task<ActionResult<IReadOnlyList<WhatsAppDisparoResumoDto>>> ListarDisparos(
        [FromQuery] int limite = 100,
        CancellationToken ct = default)
    {
        return Ok(await whatsAppServico.ListarDisparosAsync(limite, ct));
    }

    [HttpGet("disparos/{publicId:guid}")]
    public async Task<ActionResult<WhatsAppDisparoDetalheDto>> ObterDisparo(
        Guid publicId,
        CancellationToken ct)
    {
        var detalhe = await whatsAppServico.ObterDisparoAsync(publicId, ct);
        return detalhe is null
            ? NotFound(new { message = "Disparo não encontrado." })
            : Ok(detalhe);
    }

    [HttpPost("disparos/preview")]
    public async Task<ActionResult<WhatsAppPreviewDto>> PrepararPreview(
        [FromBody] CriarDisparoWhatsAppRequest request,
        CancellationToken ct)
    {
        if (request.NegocioIds is null || request.NegocioIds.Count == 0)
            return BadRequest(new { message = "Selecione pelo menos um negócio." });

        try
        {
            return Ok(await whatsAppServico.PrepararPreviewAsync(request, NomeOperador, ct));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    [HttpPost("disparos")]
    public async Task<ActionResult<WhatsAppDisparoResumoDto>> CriarDisparo(
        [FromBody] CriarDisparoWhatsAppRequest request,
        CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        try
        {
            var resultado = await whatsAppServico.CriarDisparoAsync(
                request,
                usuarioId,
                NomeOperador,
                ct);

            if (resultado.Status == "aceito_fornecedor")
            {
                return CreatedAtAction(
                    nameof(ObterDisparo),
                    new { publicId = resultado.PublicId },
                    resultado);
            }

            return IntegracaoHttp.Problema(HttpContext, StatusCodes.Status502BadGateway,
                "Não foi possível confirmar o envio pelo WhatsApp.", resultado.Erro, resultado.FalhasIntegracao,
                new Dictionary<string, object?> { ["disparo"] = resultado with { FalhasIntegracao = null } });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning("Disparo de WhatsApp recusado por configuração/regra: {Erro}", ex.Message);
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    private string NomeOperador => HttpContext.Items["UsuarioAcesso"] is UsuarioAcesso acesso
        ? (string.IsNullOrWhiteSpace(acesso.Nome) ? acesso.Username : acesso.Nome)
        : "Sistema";
}
