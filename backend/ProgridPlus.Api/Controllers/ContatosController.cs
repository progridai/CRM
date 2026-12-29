using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Contatos;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.Controllers;

/// <summary>
/// Consulta contatos e mantém os telefones compartilhados com o WebAPolice.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ContatosController : ControllerBase
{
    private readonly ContatosConsulta _consulta;
    private readonly ContatoTelefoneComando _telefoneComando;
    private readonly ContatoEmailComando _emailComando;
    private readonly CadastroClienteComando _cadastroComando;
    private readonly ILogger<ContatosController> _logger;

    public ContatosController(
        ContatosConsulta consulta,
        ContatoTelefoneComando telefoneComando,
        ContatoEmailComando emailComando,
        CadastroClienteComando cadastroComando,
        ILogger<ContatosController> logger)
    {
        _consulta = consulta;
        _telefoneComando = telefoneComando;
        _emailComando = emailComando;
        _cadastroComando = cadastroComando;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] CriarClienteRequest request, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        try
        {
            var cliente = await _cadastroComando.CriarAsync(request, usuarioId, ct);
            return Created($"/api/contatos/por-cliente/{cliente.ClientePublicId}", cliente);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (ClienteJaCadastradoException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Lista contatos paginados com busca opcional por nome, CPF/CNPJ ou telefone.
    /// </summary>
    /// <param name="busca">Texto de busca livre (parcial). Vazio retorna todos.</param>
    /// <param name="pagina">Número da página (base 1). Padrão: 1.</param>
    /// <param name="tamanhoPagina">Itens por página. Padrão: 50. Máximo: 200.</param>
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] string busca         = "",
        [FromQuery] int    pagina        = 1,
        [FromQuery] int    tamanhoPagina = 50,
        CancellationToken  ct            = default, [FromQuery] string? mesCobranca = null)
    {
        if (!CicloCobranca.TentarLerMes(mesCobranca, out var periodo))
            return BadRequest(new { message = "Informe um mês de cobrança no formato AAAA-MM." });
        var resultado = await _consulta.ListarAsync(busca, pagina, tamanhoPagina, ct, periodo);
        return Ok(resultado);
    }

    /// <summary>Busca compacta para seletores de contato, sem contagem total.</summary>
    [HttpGet("busca")]
    public async Task<IActionResult> Buscar(
        [FromQuery] string termo,
        [FromQuery] int limite = 8,
        CancellationToken ct = default)
    {
        var resultado = await _consulta.BuscarAsync(termo, limite, ct);
        return Ok(resultado);
    }

    [HttpGet("por-cliente/{clientePublicId:guid}")]
    public async Task<ActionResult<ContatoDto>> ObterPorCliente(Guid clientePublicId, CancellationToken ct,
        [FromQuery] string? mesCobranca = null)
    {
        if (!CicloCobranca.TentarLerMes(mesCobranca, out var periodo))
            return BadRequest(new { message = "Informe um mês de cobrança no formato AAAA-MM." });
        var contato = await _consulta.ObterPorClienteAsync(clientePublicId, ct, periodo);
        return contato is null ? NotFound() : Ok(contato);
    }

    [HttpPut("{pessoaId:long}/telefones")]
    public async Task<IActionResult> AtualizarTelefones(
        long pessoaId,
        [FromBody] AtualizarTelefonesRequest request,
        CancellationToken ct = default)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
        {
            _logger.LogWarning(
                "PUT /api/contatos/{PessoaId}/telefones: UsuarioId ausente no contexto.",
                pessoaId);
            return Unauthorized(new { message = "Usuário não identificado." });
        }

        try
        {
            await _telefoneComando.AtualizarAsync(pessoaId, request, usuarioId, ct);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    [HttpPut("{clienteId:guid}/observacao")]
    public async Task<IActionResult> AtualizarObservacao(Guid clienteId, AtualizarObservacaoClienteRequest request,
        [FromServices] ClienteObservacaoComando comando, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return Unauthorized(new { message = "Usuário não identificado." });

        try
        {
            var (encontrado, observacao) = await comando.AtualizarAsync(clienteId, request.Texto, usuarioId, ct);
            return encontrado ? Ok(new { observacao }) : NotFound(new { message = "Cliente não encontrado." });
        }
        catch (ArgumentException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    [HttpGet("{clienteId:guid}/email")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<ContatoEmailDto>> ObterEmail(Guid clienteId, CancellationToken ct)
    {
        var email = await _emailComando.ObterAsync(clienteId, ct);
        return email is null ? NotFound(new { message = "Cliente não encontrado." }) : Ok(email);
    }

    [HttpPut("{clienteId:guid}/email")]
    public async Task<ActionResult<ContatoEmailDto>> AtualizarEmail(Guid clienteId, AtualizarEmailRequest request, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return Unauthorized(new { message = "Usuário não identificado." });

        try
        {
            var email = await _emailComando.AtualizarAsync(clienteId, request.Email, usuarioId, ct);
            return email is null ? NotFound(new { message = "Cliente não encontrado." }) : Ok(email);
        }
        catch (FormatException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
