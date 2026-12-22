using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgridPlus.Api.Contatos;
using ProgridPlus.Api.Webhooks;

namespace ProgridPlus.Api.Controllers;

[ApiController]
[Route("api/webhooks/clientes")]
[Authorize(Policy = WebhookClientesAutenticacao.NomeEsquema)]
public sealed class WebhookClientesController(CadastroClienteComando cadastro, ILogger<WebhookClientesController> logger) : ControllerBase
{
    private static readonly JsonSerializerOptions OpcoesJson = new(JsonSerializerDefaults.Web);

    [HttpPost]
    public async Task<IActionResult> Cadastrar([FromBody] JsonElement payload, CancellationToken ct)
    {
        if (!TentarLerItens(payload, out var itens))
        {
            RegistrarStatus(400, 0, 0, 0);
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Envie um objeto de cliente, um array ou um objeto com o array clientes.",
                Extensions = { ["traceId"] = HttpContext.TraceIdentifier },
            });
        }

        var tokenId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var resultados = new List<ResultadoItem>(itens.Count);
        foreach (var item in itens)
        {
            ct.ThrowIfCancellationRequested();
            resultados.Add(await CadastrarItemAsync(item, resultados.Count, tokenId, ct));
        }

        var criados = resultados.Count(item => item.Status == "criado");
        var jaExistentes = resultados.Count(item => item.Status == "ja_existente");
        var errosValidacao = resultados.Count - criados - jaExistentes;
        RegistrarStatus(200, criados, jaExistentes, errosValidacao);
        return Ok(new { traceId = HttpContext.TraceIdentifier, total = resultados.Count, criados, jaExistentes, errosValidacao, resultados });
    }

    private async Task<ResultadoItem> CadastrarItemAsync(JsonElement item, int indice, Guid tokenId, CancellationToken ct)
    {
        try
        {
            if (item.ValueKind != JsonValueKind.Object)
                return new(indice, "erro_validacao", Mensagem: "Cada cliente deve ser um objeto JSON.");

            var request = item.Deserialize<CriarClienteRequest>(OpcoesJson)!;
            var cliente = await cadastro.CriarPorWebhookAsync(request, tokenId, ct);
            return new(indice, "criado", cliente.ClientePublicId);
        }
        catch (JsonException)
        {
            return new(indice, "erro_validacao", Mensagem: "Um ou mais campos possuem formato inválido.");
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            return new(indice, "erro_validacao", Mensagem: ex.Message);
        }
        catch (ClienteJaCadastradoException)
        {
            return new(indice, "ja_existente", Mensagem: "O CPF/CNPJ já existe no cadastro compartilhado.");
        }
    }

    private static bool TentarLerItens(JsonElement payload, out IReadOnlyList<JsonElement> itens)
    {
        itens = [];
        if (payload.ValueKind == JsonValueKind.Object)
        {
            if (!payload.TryGetProperty("clientes", out var lote))
            {
                itens = [payload];
                return true;
            }
            payload = lote;
        }

        if (payload.ValueKind != JsonValueKind.Array)
            return false;

        itens = payload.EnumerateArray().ToArray();
        return true;
    }

    private void RegistrarStatus(int status, int criados, int jaExistentes, int errosValidacao) =>
        logger.LogInformation("Operação {Operacao}, HTTP {Status}, criados {Criados}, existentes {JaExistentes}, inválidos {ErrosValidacao}, traceId {TraceId}.",
            "WebhookClientes", status, criados, jaExistentes, errosValidacao, HttpContext.TraceIdentifier);

    private sealed record ResultadoItem(int Indice, string Status, Guid? ClientePublicId = null, string? Mensagem = null);
}
