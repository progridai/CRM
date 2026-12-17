namespace ProgridPlus.Api.WhatsApp;

internal sealed class SisnetsulWebhookWorker(
    SisnetsulProcessadorWebhook processador, ILogger<SisnetsulWebhookWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            var traceId = Guid.NewGuid().ToString("N");
            try
            {
                var cursor = 0L;
                long[] ids;
                do
                {
                    ids = await processador.ListarPendentesAsync(cursor, stoppingToken);
                    foreach (var id in ids)
                    {
                        stoppingToken.ThrowIfCancellationRequested();
                        await processador.TentarProcessarAsync(id, traceId, stoppingToken);
                        cursor = id;
                    }
                } while (ids.Length > 0);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Falha ao consultar eventos pendentes da Sisnetsul ({Tipo}). TraceId {TraceId}.",
                    ex.GetType().Name, traceId);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
