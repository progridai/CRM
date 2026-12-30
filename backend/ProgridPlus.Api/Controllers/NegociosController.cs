using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Negocios;
using ProgridPlus.Api.Seguranca;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NegociosController : ControllerBase
{
    private readonly NegociosConsulta _consulta;
    private readonly NegocioComando   _comando;
    private readonly ILogger<NegociosController> _logger;

    public NegociosController(
        NegociosConsulta consulta,
        NegocioComando   comando,
        ILogger<NegociosController> logger)
    {
        _consulta = consulta;
        _comando  = comando;
        _logger   = logger;
    }

    /// <summary>
    /// Lista as etapas ativas do Kanban ordenadas por ordem.
    /// </summary>
    [HttpGet("etapas")]
    public async Task<IActionResult> ListarEtapas(CancellationToken ct)
    {
        var etapas = await _consulta.ListarEtapasAsync(ct);
        return Ok(etapas);
    }

    /// <summary>
    /// Lista os negócios ativos da carteira, com filtro opcional por mês (AAAA-MM).
    /// Sem mês, recorte=ocultos lista só os ocultos e recorte=sem-mes lista a carteira sem carga mensal.
    /// O padrão é o mês mais recente. Use recorte=todos para consultar todos os meses.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ListarNegocios([FromQuery] string? mesCobranca, [FromQuery] bool incluirOcultos,
        [FromQuery] string? recorte, CancellationToken ct,
        [FromQuery] string[]? estipulantes = null, [FromQuery] string? estipulante = null)
    {
        if (recorte is not null && (mesCobranca is not null || recorte is not ("ocultos" or "sem-mes" or "todos" or "whatsapp")))
            return BadRequest(new { message = "Informe um mês ou um recorte válido (ocultos, sem-mes, todos ou whatsapp)." });

        if (!CicloCobranca.TentarLerMes(mesCobranca, out var periodo))
            return BadRequest(new { message = "Informe o mês de cobrança no formato AAAA-MM." });

        var negocios = await _consulta.ListarNegociosAsync(periodo, ct, incluirOcultos, recorte,
            FiltroEstipulantes.Normalizar(estipulantes is { Length: > 0 } ? estipulantes : null, estipulante));
        return Ok(negocios);
    }

    [HttpGet("{publicId:guid}/carteira-cliente")]
    public async Task<IActionResult> ListarCarteiraCliente(Guid publicId, CancellationToken ct, [FromQuery] string? mesCobranca = null,
        [FromQuery] bool todos = false)
    {
        if (!CicloCobranca.TentarLerMes(mesCobranca, out var periodo))
            return BadRequest(new { message = "Informe o mês de cobrança no formato AAAA-MM." });

        var carteira = await _consulta.ListarCarteiraClienteAsync(publicId, ct, periodo, todos);
        return carteira.Any(negocio => negocio.PublicId == publicId) ? Ok(carteira) : NotFound();
    }

    [HttpGet("origens")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> ListarOrigens(CancellationToken ct) =>
        Ok(await _consulta.ListarOrigensAsync(ct));

    [HttpGet("meses-cobranca")]
    public async Task<IActionResult> ListarMesesCobranca(CancellationToken ct)
    {
        var meses = await _consulta.ListarMesesCobrancaAsync(ct);
        var fechamentos = await _consulta.ListarFechamentosAsync(ct);
        return Ok(new { meses, maisRecente = meses.FirstOrDefault(), fechamentos });
    }

    /// <summary>
    /// Cria um novo negócio no CRM.
    /// O operador é resolvido pelo usuário autenticado se não informado no body.
    /// CPF, nome e telefone NÃO são aceitos — o backend resolve pelo cliente selecionado.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CriarNegocio(
        [FromBody] CriarNegocioCommand cmd,
        CancellationToken ct)
    {
        // UsuarioId injetado pelo CrmAcessoHandler após autenticação
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
        {
            _logger.LogWarning("POST /api/negocios: UsuarioId ausente no contexto.");
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });
        }

        // Validação básica — o serviço também valida, mas retornamos 400 aqui
        if (cmd.ClientePublicId == Guid.Empty)
            return BadRequest(new { message = "clientePublicId é obrigatório." });

        if (cmd.EtapaPublicId == Guid.Empty)
            return BadRequest(new { message = "etapaPublicId é obrigatório." });

        try
        {
            var resultado = await _comando.CriarAsync(cmd, usuarioLogadoId, ct);
            return CreatedAtAction(
                nameof(ListarEtapas),   // rota de referência (sem recurso individual por enquanto)
                new { },
                resultado);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning("POST /api/negocios: {Erro}", ex.Message);
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Altera a etapa de um negócio no Kanban.
    /// </summary>
    [HttpPatch("{publicId}/etapa")]
    public async Task<IActionResult> AlterarEtapa(
        [FromRoute] Guid publicId,
        [FromBody] AlterarEtapaCommand cmd,
        CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
        {
            _logger.LogWarning("PATCH /api/negocios/{Id}/etapa: UsuarioId ausente no contexto.", publicId);
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });
        }

        if (cmd.NovaEtapaPublicId == Guid.Empty)
            return BadRequest(new { message = "novaEtapaPublicId é obrigatório." });

        try
        {
            await _comando.MoverEtapaAsync(publicId, cmd.NovaEtapaPublicId, usuarioLogadoId, ct);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning("PATCH /api/negocios/{Id}/etapa: {Erro}", publicId, ex.Message);
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    [HttpPatch("{publicId:guid}/operador")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> AlterarOperador(
        [FromRoute] Guid publicId,
        [FromBody] AlterarOperadorCommand cmd,
        CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        try
        {
            var encontrado = await _comando.AlterarOperadorAsync(publicId, cmd.OperadorId, usuarioLogadoId, ct);
            return encontrado ? NoContent() : NotFound(new { message = "Negócio não encontrado." });
        }
        catch (ArgumentException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    [HttpPatch("{publicId:guid}/valor")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> AlterarValor(
        [FromRoute] Guid publicId,
        [FromBody] AlterarValorCommand cmd,
        CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        try
        {
            var encontrado = await _comando.AlterarValorAsync(publicId, cmd.Valor, usuarioLogadoId, ct);
            return encontrado ? NoContent() : NotFound(new { message = "Negócio não encontrado." });
        }
        catch (ArgumentException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    [HttpPatch("{publicId:guid}/origem")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> AlterarOrigem(
        [FromRoute] Guid publicId,
        [FromBody] AlterarOrigemCommand cmd,
        CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        try
        {
            var encontrado = await _comando.AlterarOrigemAsync(publicId, cmd.Origem, usuarioLogadoId, ct);
            return encontrado ? NoContent() : NotFound(new { message = "Negócio não encontrado." });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPatch("{publicId:guid}/ocultar")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> Ocultar(Guid publicId, [FromBody] OcultarNegocioCommand cmd, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        try
        {
            return await _comando.OcultarAsync(publicId, cmd, usuarioLogadoId, ct)
                ? NoContent() : NotFound(new { message = "Negócio não encontrado." });
        }
        catch (ArgumentException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    [HttpPatch("{publicId:guid}/reexibir")]
    [Authorize(Policy = "Administrador")]
    public async Task<IActionResult> Reexibir(Guid publicId, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        return await _comando.ReexibirAsync(publicId, usuarioLogadoId, ct)
            ? NoContent() : NotFound(new { message = "Negócio não encontrado." });
    }

    [HttpPatch("{publicId:guid}/notas")]
    public async Task<IActionResult> AlterarNotas(
        [FromRoute] Guid publicId,
        [FromBody] AlterarNotasCommand cmd,
        CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        try
        {
            var encontrado = await _comando.AlterarNotasAsync(publicId, cmd.Notas, usuarioLogadoId, ct);
            return encontrado ? NoContent() : NotFound(new { message = "Negócio não encontrado." });
        }
        catch (ArgumentException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Lista as atividades de um ou mais negócios.
    /// Para o Kanban consolidado, pode receber múltiplos IDs separados por vírgula.
    /// </summary>
    [HttpGet("atividades")]
    public async Task<IActionResult> ListarAtividades([FromQuery] string negocioIds, CancellationToken ct, [FromQuery] string? mesCobranca = null)
    {
        if (string.IsNullOrWhiteSpace(negocioIds))
            return BadRequest(new { message = "negocioIds é obrigatório." });

        var idsArray = negocioIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => Guid.TryParse(id.Trim(), out var parsed) ? parsed : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToArray();

        if (idsArray.Length == 0)
            return BadRequest(new { message = "IDs de negócios inválidos." });

        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        if (!CicloCobranca.TentarLerMes(mesCobranca, out var periodo))
            return BadRequest(new { message = "Informe um mês de cobrança no formato AAAA-MM." });
        var atividades = await _consulta.ListarAtividadesAsync(idsArray, usuarioId, Administrador, ct, periodo);
        return Ok(atividades);
    }

    [HttpGet("{publicId:guid}/atividades-anteriores")]
    public async Task<IActionResult> ListarAtividadesAnteriores(Guid publicId, [FromQuery] string mesCobranca, CancellationToken ct)
    {
        if (!CicloCobranca.TentarLerMes(mesCobranca, out var periodo) || periodo is null)
            return BadRequest(new { message = "Informe um mês de cobrança no formato AAAA-MM." });
        return Ok(await _consulta.ListarAtividadesAnterioresAsync(publicId, periodo.Value, ct));
    }

    private bool Administrador => HttpContext.Items["UsuarioAcesso"] is UsuarioAcesso { AcessoTotal: true };

    [HttpDelete("{publicId:guid}/atividades/{atividadePublicId:guid}")]
    public async Task<IActionResult> ExcluirAtividade(
        Guid publicId, Guid atividadePublicId, [FromBody] ExcluirAtividadeCommand cmd, CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioId)
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });

        try
        {
            var resultado = await _comando.ExcluirAtividadeAsync(publicId, atividadePublicId, cmd.Motivo, usuarioId, Administrador, ct);
            return resultado switch
            {
                ResultadoExcluirAtividade.Proibida => Forbid(),
                ResultadoExcluirAtividade.NaoEncontrada => NotFound(new { message = "Atividade não encontrada neste negócio." }),
                _ => NoContent()
            };
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Lista o histórico de alterações de um negócio específico.
    /// </summary>
    [HttpGet("{publicId}/historico")]
    public async Task<IActionResult> ListarHistorico([FromRoute] Guid publicId, CancellationToken ct)
    {
        var historico = await _consulta.ListarHistoricoAsync(publicId, ct);
        return Ok(historico);
    }

    [HttpGet("{publicId:guid}/importacoes")]
    public async Task<ActionResult<IReadOnlyList<NegocioImportacaoDto>>> ListarImportacoes(
        [FromRoute] Guid publicId, CancellationToken ct) =>
        Ok(await _consulta.ListarImportacoesAsync(publicId, ct));

    [HttpPost("atividades")]
    public async Task<IActionResult> RegistrarAtividadeLote(
        [FromBody] RegistrarAtividadeLoteCommand cmd,
        CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
        {
            _logger.LogWarning("POST /api/negocios/atividades: UsuarioId ausente no contexto.");
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });
        }

        try
        {
            var atividades = await _comando.RegistrarAtividadeLoteAsync(cmd, usuarioLogadoId, ct);
            return CreatedAtAction(
                nameof(ListarAtividades),
                new { negocioIds = string.Join(",", atividades.Select(atividade => atividade.NegocioPublicId)) },
                atividades);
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

    /// <summary>
    /// Registra uma nova atividade num negócio.
    /// </summary>
    [HttpPost("{publicId}/atividades")]
    public async Task<IActionResult> RegistrarAtividade(
        [FromRoute] Guid publicId,
        [FromBody] RegistrarAtividadeCommand cmd,
        CancellationToken ct)
    {
        if (HttpContext.Items["UsuarioId"] is not long usuarioLogadoId)
        {
            _logger.LogWarning("POST /api/negocios/{Id}/atividades: UsuarioId ausente no contexto.", publicId);
            return StatusCode(500, new { message = "Contexto de usuário não disponível." });
        }

        try
        {
            var resultado = await _comando.RegistrarAtividadeAsync(publicId, cmd, usuarioLogadoId, ct);
            return CreatedAtAction(
                nameof(ListarAtividades),
                new { negocioIds = publicId.ToString() },
                resultado);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning("POST /api/negocios/{Id}/atividades: {Erro}", publicId, ex.Message);
            return UnprocessableEntity(new { message = ex.Message });
        }
    }
}
