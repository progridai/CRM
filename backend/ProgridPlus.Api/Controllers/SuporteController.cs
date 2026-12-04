using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Seguranca;
using ProgridPlus.Api.Suporte;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/suporte")]
[Authorize(Policy = "CrmAcesso")]
public sealed class SuporteController(CrmDbContext db, IOptions<SuporteOpcoes> opcoes) : ControllerBase
{
    private const int MaxTexto = 16_000;
    private string UsuarioId => (User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"))!;
    private IQueryable<SuporteConversa> MinhasConversas => db.Set<SuporteConversa>().Where(c => c.UsuarioId == UsuarioId);
    private static readonly string? VersaoBuild = typeof(SuporteController).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

    public sealed record CriarConversaBody(string Modo);
    public sealed record MarcarLidasBody(Guid[] Ids);
    public sealed record RespostaBody(Guid ConversaId, Guid? EmRespostaA, string Texto, string? TrelloCardUrl);

    public sealed class MensagemForm
    {
        public string? Texto { get; init; }
        public string? Tela { get; init; }
        public string? Versao { get; init; }
    }

    [HttpGet("status")]
    public IActionResult Status() => Ok(new { disponivel = opcoes.Value.Disponivel });

    [HttpPost("conversas")]
    public async Task<IActionResult> CriarConversa(CriarConversaBody body, CancellationToken ct)
    {
        if (!opcoes.Value.Disponivel)
            return Indisponivel();
        if (body.Modo is not ("duvida" or "relato"))
            return BadRequest(new { mensagem = "Escolha um modo de atendimento válido." });

        var acesso = HttpContext.Items["UsuarioAcesso"] as UsuarioAcesso;
        var conversa = new SuporteConversa
        {
            UsuarioId = UsuarioId,
            UsuarioNome = acesso?.Nome ?? User.FindFirstValue("name") ?? User.Identity?.Name ?? "",
            UsuarioEmail = acesso?.Email ?? User.FindFirstValue(ClaimTypes.Email) ?? "",
            Modo = body.Modo
        };

        db.Add(conversa);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new { conversa.Id, conversa.Modo, conversa.Status, conversa.CriadoEm, conversa.AtualizadoEm });
    }

    [HttpGet("conversas")]
    public async Task<IActionResult> ListarConversas(CancellationToken ct) =>
        Ok(await MinhasConversas.OrderByDescending(c => c.AtualizadoEm).ThenByDescending(c => c.Id)
            .Select(c => new
            {
                c.Id, c.Modo, c.Status, c.CriadoEm, c.AtualizadoEm,
                Resumo = c.Mensagens.OrderByDescending(m => m.CriadoEm).ThenByDescending(m => m.Id)
                    .Select(m => m.Texto == "" ? "Anexo" : m.Texto.Substring(0, Math.Min(160, m.Texto.Length)))
                    .FirstOrDefault()
            }).ToListAsync(ct));

    [HttpGet("conversas/{id:guid}/mensagens")]
    public async Task<IActionResult> ListarMensagens(Guid id, CancellationToken ct)
    {
        if (!await MinhasConversas.AnyAsync(c => c.Id == id, ct))
            return NotFound();

        return Ok(await db.Set<SuporteMensagem>().Where(m => m.ConversaId == id)
            .OrderBy(m => m.CriadoEm).ThenBy(m => m.Id)
            .Select(SuporteMensagemDto.Projetar).ToListAsync(ct));
    }

    [HttpGet("nao-lidas")]
    public async Task<IActionResult> ListarNaoLidas(CancellationToken ct) =>
        Ok(await SuporteLeitura.ListarAsync(MinhasConversas, ct));

    [HttpPost("mensagens/marcar-lidas")]
    public async Task<IActionResult> MarcarLidas(MarcarLidasBody body, CancellationToken ct)
    {
        if (body.Ids.Length > 100)
            return BadRequest(new { mensagem = "Informe até 100 mensagens." });

        if (body.Ids.Length > 0)
        {
            var agora = DateTime.UtcNow;
            await SuporteLeitura.ParaMarcar(MinhasConversas, body.Ids)
                .ExecuteUpdateAsync(set => set.SetProperty(m => m.LidaEm, agora), ct);
        }
        return NoContent();
    }

    [HttpPost("conversas/{id:guid}/mensagens")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SuporteAnexos.MaxRequisicao)]
    [RequestFormLimits(MultipartBodyLengthLimit = SuporteAnexos.MaxPorArquivo, ValueLengthLimit = MaxTexto * 4)]
    public async Task<IActionResult> Enviar(Guid id, [FromForm] MensagemForm form, CancellationToken ct)
    {
        if (!opcoes.Value.Disponivel)
            return Indisponivel();

        var conversa = await MinhasConversas.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (conversa is null)
            return NotFound();
        if (conversa.Status != "aberta")
            return Conflict(new { mensagem = "Esta conversa está fechada." });

        var arquivos = (await Request.ReadFormAsync(ct)).Files;
        var texto = form.Texto?.Trim() ?? "";
        if (texto.Length == 0 && arquivos.Count == 0)
            return BadRequest(new { mensagem = "Escreva uma mensagem ou adicione um anexo." });
        if (texto.Length > MaxTexto || form.Tela?.Length > 2048 || form.Versao?.Length > 200)
            return BadRequest(new { mensagem = "A mensagem ou os dados da tela excedem o tamanho permitido." });
        if (arquivos.Count > SuporteAnexos.MaxArquivos ||
            arquivos.Any(arquivo => arquivo.Name is not ("arquivos" or "arquivos[]") || !SuporteAnexos.Valido(arquivo)))
            return BadRequest(new { mensagem = "Envie até 5 imagens, PDFs ou planilhas (.xlsx, .xls ou .csv), com até 10 MB por arquivo." });

        var mensagem = new SuporteMensagem
        {
            ConversaId = id,
            Autor = "usuario",
            Texto = texto,
            Tela = form.Tela,
            StatusEnvio = "pendente",
            ContextoEnvio = JsonSerializer.Serialize(CapturarContexto(form.Versao))
        };

        foreach (var arquivo in arquivos)
        {
            var conteudo = new byte[(int)arquivo.Length];
            await using var stream = arquivo.OpenReadStream();
            await stream.ReadExactlyAsync(conteudo, ct);
            mensagem.Anexos.Add(new SuporteAnexo
            {
                MensagemId = mensagem.Id,
                Nome = SuporteAnexos.NomeSeguro(arquivo),
                Tipo = SuporteAnexos.TipoDeConteudo(arquivo),
                Tamanho = arquivo.Length,
                Conteudo = conteudo,
                TokenPublico = SuporteAnexos.GerarTokenPublico()
            });
        }

        db.Add(mensagem);
        conversa.AtualizadoEm = mensagem.CriadoEm;
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, SuporteMensagemDto.DeEntidade(mensagem));
    }

    [HttpPost("mensagens/{id:guid}/reenviar")]
    public async Task<IActionResult> Reenviar(Guid id, CancellationToken ct)
    {
        if (!opcoes.Value.Disponivel)
            return Indisponivel();

        var mensagens = db.Set<SuporteMensagem>()
            .Where(m => m.Id == id && m.Autor == "usuario" && m.Conversa.UsuarioId == UsuarioId);
        var alteradas = await mensagens.Where(m => m.StatusEnvio == "erro")
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.StatusEnvio, "pendente")
                .SetProperty(m => m.ErroEnvio, (string?)null), ct);

        if (alteradas > 0)
            return Accepted();
        return await mensagens.AnyAsync(ct) ? Conflict(new { mensagem = "Esta mensagem não pode ser reenviada agora." }) : NotFound();
    }

    [HttpGet("anexos/{id:guid}")]
    public Task<IActionResult> BaixarAnexo(Guid id, CancellationToken ct) =>
        Baixar(id, UsuarioId, ct);

    [HttpGet("anexos/{id:guid}/assistente")]
    [SuporteCallback]
    public Task<IActionResult> BaixarAnexoAssistente(Guid id, CancellationToken ct) =>
        Baixar(id, null, ct);

    [HttpGet("anexos/publico/{token}")]
    [SuporteAnonimo]
    public async Task<IActionResult> AbrirAnexoPublico(string token, CancellationToken ct)
    {
        if (!SuporteAnexos.TokenPublicoValido(token))
            return NotFound();

        var anexo = await db.Set<SuporteAnexo>()
            .Where(a => a.TokenPublico == token)
            .Select(a => new { a.Conteudo, a.Tipo, a.Nome })
            .SingleOrDefaultAsync(ct);
        if (anexo is null)
            return NotFound();

        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(anexo.Nome);
        Response.GetTypedHeaders().ContentDisposition = disposition;
        Response.Headers.CacheControl = "private, max-age=3600";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (anexo.Tipo == "image/svg+xml")
            Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data:";

        return File(anexo.Conteudo, anexo.Tipo, enableRangeProcessing: true);
    }

    [HttpPost("respostas")]
    [SuporteCallback]
    [RequestSizeLimit(128 * 1024)]
    public async Task<IActionResult> RegistrarResposta(RespostaBody body, CancellationToken ct)
    {
        var texto = body.Texto.Trim();
        var trelloCardUrl = body.TrelloCardUrl?.Trim();
        if (texto.Length is 0 or > MaxTexto)
            return BadRequest(new { mensagem = "Informe um texto de resposta válido." });
        if (!string.IsNullOrEmpty(trelloCardUrl) &&
            (trelloCardUrl.Length > 2048 || !Uri.TryCreate(trelloCardUrl, UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https") || string.IsNullOrEmpty(uri.Host)))
            return BadRequest(new { mensagem = "Informe um link do Trello válido." });

        var conversa = await db.Set<SuporteConversa>().FindAsync([body.ConversaId], ct);
        if (conversa is null)
            return NotFound();
        if (body.EmRespostaA is Guid mensagemId && !await db.Set<SuporteMensagem>()
            .AnyAsync(m => m.Id == mensagemId && m.ConversaId == conversa.Id && m.Autor == "usuario", ct))
            return BadRequest(new { mensagem = "A mensagem original não pertence a esta conversa." });

        var resposta = new SuporteMensagem
        {
            ConversaId = conversa.Id,
            Autor = "assistente",
            Texto = texto,
            TrelloCardUrl = string.IsNullOrEmpty(trelloCardUrl) ? null : trelloCardUrl,
            EmRespostaA = body.EmRespostaA
        };

        db.Add(resposta);
        conversa.AtualizadoEm = resposta.CriadoEm;
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new { resposta.Id });
    }

    private async Task<IActionResult> Baixar(Guid id, string? usuarioId, CancellationToken ct)
    {
        var anexos = db.Set<SuporteAnexo>().Where(a => a.Id == id);
        if (usuarioId is not null)
            anexos = anexos.Where(a => a.Mensagem.Conversa.UsuarioId == usuarioId);
        var anexo = await anexos.Select(a => new { a.Conteudo, a.Tipo, a.Nome }).SingleOrDefaultAsync(ct);
        if (anexo is null)
            return NotFound();

        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(anexo.Conteudo, anexo.Tipo, anexo.Nome);
    }

    private SuporteContextoEnvio CapturarContexto(string? versaoFrontend)
    {
        var baseUrl = opcoes.Value.PublicBaseUrl?.Trim();
        if (string.IsNullOrEmpty(baseUrl))
            baseUrl = $"{Request.Scheme}://{Request.Host.ToUriComponent()}";

        var roles = User.Identities.SelectMany(i => i.FindAll(i.RoleClaimType)).Select(c => c.Value);
        if (HttpContext.Items["UsuarioAcesso"] is UsuarioAcesso { AcessoTotal: true })
            roles = roles.Append("admin");
        var versao = new[] { Environment.GetEnvironmentVariable("APP_VERSION"),
            Environment.GetEnvironmentVariable("GIT_COMMIT"), VersaoBuild, versaoFrontend }
            .FirstOrDefault(valor => !string.IsNullOrWhiteSpace(valor));

        return new SuporteContextoEnvio(baseUrl.TrimEnd('/'), versao, roles.Distinct(StringComparer.Ordinal).ToArray());
    }

    private ObjectResult Indisponivel() => StatusCode(StatusCodes.Status503ServiceUnavailable,
        new { mensagem = "O suporte está indisponível no momento. Tente novamente mais tarde." });
}
