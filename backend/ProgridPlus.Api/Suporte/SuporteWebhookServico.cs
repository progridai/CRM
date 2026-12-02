using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProgridPlus.Api.Data;

namespace ProgridPlus.Api.Suporte;

internal sealed class SuporteWebhookServico(
    IServiceScopeFactory scopes,
    IHttpClientFactory clients,
    IOptions<SuporteOpcoes> opcoes,
    ILogger<SuporteWebhookServico> logger) : BackgroundService
{
    public const string NomeHttpClient = "SuporteWebhook";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!opcoes.Value.Disponivel)
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await ProcessarProximaAsync(stoppingToken))
                    continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning("Falha na fila de suporte ({TipoErro}).", ex.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task<bool> ProcessarProximaAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        if (!await db.Set<SuporteMensagem>().AnyAsync(m => m.StatusEnvio == "pendente", ct))
            return false;

        // O bloqueio só abrange a mensagem em processamento. Outras instâncias podem consumir a fila.
        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var pendentes = await db.Set<SuporteMensagem>().FromSqlRaw("""
            SELECT * FROM crm.suporte_mensagem
            WHERE status_envio = 'pendente'
            ORDER BY criado_em, id
            LIMIT 1 FOR NO KEY UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        if (pendentes.Count == 0)
            return false;

        var mensagem = pendentes[0];
        var conversa = await db.Set<SuporteConversa>().SingleAsync(c => c.Id == mensagem.ConversaId, ct);
        var historico = await db.Set<SuporteMensagem>().Where(m => m.ConversaId == conversa.Id)
            .OrderBy(m => m.CriadoEm).ThenBy(m => m.Id).Select(SuporteMensagemDto.Projetar).ToListAsync(ct);

        mensagem.ErroEnvio = await DispararAsync(conversa, mensagem, historico, ct);
        mensagem.StatusEnvio = mensagem.ErroEnvio is null ? "enviado" : "erro";
        await db.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        if (mensagem.ErroEnvio is not null)
            logger.LogWarning("Falha no envio da mensagem de suporte {MensagemId} ({Motivo}).", mensagem.Id, mensagem.ErroEnvio);
        return true;
    }

    private async Task<string?> DispararAsync(SuporteConversa conversa, SuporteMensagem mensagem,
        List<SuporteMensagemDto> historico, CancellationToken ct)
    {
        try
        {
            var contexto = JsonSerializer.Deserialize<SuporteContextoEnvio>(mensagem.ContextoEnvio ?? "null");
            if (contexto is null)
                return "Contexto do envio indisponível.";

            var payload = SuportePayloadBuilder.Criar(conversa, mensagem, contexto, historico);
            using var client = clients.CreateClient(NomeHttpClient);
            using var request = new HttpRequestMessage(HttpMethod.Post, opcoes.Value.WebhookUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opcoes.Value.WebhookSecret);
            request.Content = JsonContent.Create(payload);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            return response.IsSuccessStatusCode ? null : $"Webhook HTTP {(int)response.StatusCode}.";
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return "Tempo limite do webhook excedido.";
        }
        catch (HttpRequestException)
        {
            return "Falha de comunicação com o webhook.";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or JsonException or FormatException)
        {
            return "Configuração ou dados de envio inválidos.";
        }
    }
}
