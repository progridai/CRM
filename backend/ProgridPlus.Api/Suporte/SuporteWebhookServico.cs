using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Infraestrutura;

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
        mensagem.ErroEnvio = await DispararAsync(db, conversa, mensagem, ct);
        mensagem.StatusEnvio = mensagem.ErroEnvio is null ? "enviado" : "erro";
        await db.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return true;
    }

    private async Task<string?> DispararAsync(CrmDbContext db, SuporteConversa conversa, SuporteMensagem mensagem,
        CancellationToken ct)
    {
        var cronometro = Stopwatch.StartNew();
        SuporteWebhookEnvio? envio = null;
        int? statusHttp = null;
        int? total = null;
        try
        {
            var contexto = JsonSerializer.Deserialize<SuporteContextoEnvio>(mensagem.ContextoEnvio ?? "null");
            if (contexto is null)
                return "Contexto do envio indisponível.";

            var mensagens = db.Set<SuporteMensagem>().Where(m => m.ConversaId == conversa.Id);
            var historico = await CarregarHistoricoAsync(mensagens, mensagem, opcoes.Value, ct);
            total = await mensagens.CountAsync(ct);
            envio = SuportePayloadBuilder.Criar(conversa, mensagem, contexto, historico, total.Value, opcoes.Value);
            if (envio.Payload.HistoricoParcial)
                logger.LogWarning("Payload de suporte parcial. ConversaId={ConversaId}, MensagemId={MensagemId}, Total={Total}, Enviadas={Enviadas}, TextosTruncados={TextosTruncados}, Bytes={Bytes}.",
                    conversa.Id, mensagem.Id, total, envio.Payload.MensagensEnviadas,
                    envio.Payload.Mensagens.Count(m => m.TextoTruncado), envio.Json.Length);

            if (envio.Payload.Mensagens.Length == 0)
                logger.LogWarning("Webhook de suporte sem histórico. ConversaId={ConversaId}, MensagemId={MensagemId}, BytesEssenciais={BytesEssenciais}, Bytes={Bytes}, LimiteBytes={LimiteBytes}.",
                    conversa.Id, mensagem.Id, envio.MedirBytesEssenciais(), envio.Json.Length, opcoes.Value.PayloadMaxBytes);

            using var client = clients.CreateClient(NomeHttpClient);
            var url = Uri.TryCreate(opcoes.Value.WebhookUrl, UriKind.Absolute, out var uri) ? uri : null;
            var segredo = opcoes.Value.WebhookSecret;
            cronometro.Restart();
            var (status, _) = await IntegracaoHttp.ExecutarAsync(client, logger, "Suporte", "Enviar mensagem ao webhook",
                HttpMethod.Post, url, segredo, new { mensagens = "[omitido]" }, 30, mensagem.Id.ToString("N"),
                pedido =>
                {
                    pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", segredo);
                    pedido.Content = envio.CriarConteudo();
                }, (_, _) => true, ct, lerSucesso: false, ocultarCaminho: true, permitirHttp: true);
            statusHttp = status;
            return null;
        }
        catch (FalhaIntegracaoHttpException ex)
        {
            var falha = ex.Detalhes[0];
            statusHttp = falha.StatusHttpExterno;
            return JsonSerializer.Serialize(falha);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or JsonException or FormatException)
        {
            return "Configuração ou dados de envio inválidos.";
        }
        finally
        {
            logger.LogInformation("Envio do webhook de suporte. ConversaId={ConversaId}, MensagemId={MensagemId}, Total={Total}, Enviadas={Enviadas}, Bytes={Bytes}, StatusHttp={StatusHttp}, DuracaoMs={DuracaoMs}.",
                conversa.Id, mensagem.Id, total, envio?.Payload.MensagensEnviadas ?? 0, envio?.Json.Length ?? 0,
                statusHttp, cronometro.ElapsedMilliseconds);
        }
    }

    internal static async Task<List<SuporteMensagemDto>> CarregarHistoricoAsync(IQueryable<SuporteMensagem> mensagens,
        SuporteMensagem nova, SuporteOpcoes opcoes, CancellationToken ct)
    {
        // Mesmo sem texto ou anexos, a estrutura JSON de uma mensagem ocupa mais de 100 bytes.
        var capacidade = Math.Max(1, opcoes.PayloadMaxBytes / 100);
        var recente = mensagens.OrderByDescending(m => m.CriadoEm).ThenByDescending(m => m.Id);
        var respostas = recente.Where(m => m.Autor == "assistente");
        var ultimaResposta = await respostas.Select(SuporteMensagemDto.Projetar).FirstOrDefaultAsync(ct);
        var novaDto = await mensagens.Where(m => m.Id == nova.Id).Select(SuporteMensagemDto.Projetar).SingleAsync(ct);
        var antesDaNova = AnterioresA(recente, nova.CriadoEm, nova.Id);
        var ultimaAntesDaNova = ultimaResposta;
        if (ultimaResposta is not null &&
            (ultimaResposta.CriadoEm, ultimaResposta.Id).CompareTo((nova.CriadoEm, nova.Id)) >= 0)
            ultimaAntesDaNova = await antesDaNova.Where(m => m.Autor == "assistente")
                .Select(SuporteMensagemDto.Projetar).FirstOrDefaultAsync(ct);

        var pendentes = antesDaNova.Where(m => m.Autor == "usuario");
        if (ultimaAntesDaNova is not null)
        {
            pendentes = PosterioresA(pendentes, ultimaAntesDaNova.CriadoEm, ultimaAntesDaNova.Id);
        }

        var historico = await pendentes.Take(capacidade).Select(SuporteMensagemDto.Projetar).ToListAsync(ct);
        historico.Add(novaDto);
        if (ultimaResposta is not null) historico.Add(ultimaResposta);

        var vagas = Math.Min(opcoes.HistoricoMaxMensagens, capacidade) - historico.Count;
        if (vagas > 0)
        {
            var ids = historico.Select(m => m.Id).ToArray();
            historico.AddRange(await recente.Where(m => !ids.Contains(m.Id)).Take(vagas)
                .Select(SuporteMensagemDto.Projetar).ToListAsync(ct));
        }

        // O builder precisa da fronteira do bloco pendente mesmo se ela ficar fora do payload final.
        if (ultimaAntesDaNova is not null && ultimaAntesDaNova.Id != ultimaResposta?.Id)
            historico.Add(ultimaAntesDaNova);
        return historico;
    }

    internal static IQueryable<SuporteMensagem> AnterioresA(IQueryable<SuporteMensagem> mensagens, DateTime criadoEm, Guid id) =>
        mensagens.Where(m => EF.Functions.LessThan(new ValueTuple<DateTime, Guid>(m.CriadoEm, m.Id),
            new ValueTuple<DateTime, Guid>(criadoEm, id)));

    internal static IQueryable<SuporteMensagem> PosterioresA(IQueryable<SuporteMensagem> mensagens, DateTime criadoEm, Guid id) =>
        mensagens.Where(m => EF.Functions.GreaterThan(new ValueTuple<DateTime, Guid>(m.CriadoEm, m.Id),
            new ValueTuple<DateTime, Guid>(criadoEm, id)));
}
