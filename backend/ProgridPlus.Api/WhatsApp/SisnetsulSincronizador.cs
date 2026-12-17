using Dapper;
using Npgsql;

namespace ProgridPlus.Api.WhatsApp;

public sealed class SisnetsulSincronizador(
    IConfiguration configuration, SisnetsulCatalogoClient client, ILogger<SisnetsulSincronizador> logger)
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Missing DefaultConnection string");

    public async Task<SisnetsulSincronizacao?> SincronizarAsync(DateTime? horarioAgendadoUtc, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        if (!await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT pg_try_advisory_xact_lock(16261216, 1)", transaction: tx, cancellationToken: ct)))
        {
            if (horarioAgendadoUtc is not null) return null;
            throw new SisnetsulSincronizacaoBloqueada("Já existe uma sincronização com a Sisnetsul em andamento.");
        }

        var config = await WhatsAppServico.BuscarConfiguracaoAtivaAsync(conn, tx, ct, bloquear: true);
        if (config is null)
        {
            if (horarioAgendadoUtc is not null) return null;
            throw new SisnetsulSincronizacaoBloqueada("Habilite a integração Sisnetsul antes de sincronizar.");
        }

        var ultima = await SisnetsulCatalogoStore.UltimaAsync(conn, config.Canal, tx, ct);
        if (horarioAgendadoUtc is { } inicio && ultima?.RealizadoEm >= inicio) return null;

        // A operação só aplica o catálogo quando as três respostas foram validadas.
        var remoto = await client.ConsultarAsync(config, ct);
        var agora = DateTime.UtcNow;
        var templates = await SisnetsulCatalogoStore.TemplatesAsync(conn, tx, config.Canal, remoto.Templates, agora, ct);
        var agentes = await SisnetsulCatalogoStore.AgentesAsync(conn, tx, remoto.Agentes, ct);
        var filas = await SisnetsulCatalogoStore.FilasAsync(conn, tx, remoto.Filas, ct);

        if (!await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT EXISTS (SELECT 1 FROM crm.sisnetsul_sincronizacao)", transaction: tx, cancellationToken: ct)))
        {
            var operadores = await conn.QueryAsync<SisnetsulCatalogoStore.Operador>(new CommandDefinition("""
                SELECT id AS Id, COALESCE(nome, '') AS Nome FROM seguranca.usuario WHERE ativo
                """, transaction: tx, cancellationToken: ct));
            var (vinculos, ambiguos) = SisnetsulCatalogoStore.Correspondencias(operadores, remoto.Agentes);
            foreach (var (operador, agente) in vinculos)
            {
                await conn.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO crm.sisnetsul_operador (operador_id,agente_id,agente_nome)
                    VALUES (@operador,@Id,@Nome) ON CONFLICT (operador_id) DO NOTHING
                    """, new { operador, agente.Id, agente.Nome }, tx, cancellationToken: ct));
            }
            if (ambiguos > 0)
                logger.LogWarning("Primeira sincronização Sisnetsul: {Quantidade} nome(s) ambíguo(s) sem vínculo automático.", ambiguos);
        }

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE crm.sisnetsul_operador o SET agente_nome = a.nome
            FROM crm.sisnetsul_agente a WHERE o.agente_id = a.id_externo AND o.agente_nome <> a.nome
            """, transaction: tx, cancellationToken: ct));

        var resultado = new SisnetsulSincronizacao(agora, templates, agentes, filas);
        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm.sisnetsul_sincronizacao (canal, realizado_em, contagens)
            VALUES (@Canal, @agora, CAST(@contagens AS jsonb))
            ON CONFLICT (canal) DO UPDATE SET realizado_em = excluded.realizado_em, contagens = excluded.contagens
            """, new { config.Canal, agora, contagens = System.Text.Json.JsonSerializer.Serialize(resultado, SisnetsulCatalogoStore.Json) },
            tx, cancellationToken: ct));
        await tx.CommitAsync(ct);
        return resultado;
    }
}

internal sealed class SisnetsulSincronizacaoBloqueada(string mensagem) : InvalidOperationException(mensagem);

public sealed class SisnetsulSincronizacaoWorker(
    IServiceScopeFactory scopes, ILogger<SisnetsulSincronizacaoWorker> logger) : BackgroundService
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    internal static DateTime ProximaExecucao(DateTime utc)
    {
        var agoraLocal = TimeZoneInfo.ConvertTimeFromUtc(utc, SaoPaulo);
        var proxima = agoraLocal.Date.AddHours(2);
        if (proxima <= agoraLocal) proxima = proxima.AddDays(1);
        return TimeZoneInfo.ConvertTimeToUtc(proxima, SaoPaulo);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var agora = DateTime.UtcNow;
            var proxima = ProximaExecucao(agora);
            await Task.Delay(proxima - agora, stoppingToken);
            try
            {
                using var scope = scopes.CreateScope();
                var sincronizador = scope.ServiceProvider.GetRequiredService<SisnetsulSincronizador>();
                await sincronizador.SincronizarAsync(proxima, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (SisnetsulSincronizacaoBloqueada ex)
            {
                logger.LogWarning("Sincronização noturna Sisnetsul não concluída: {Motivo}", ex.Message);
            }
            catch (ProgridPlus.Api.Infraestrutura.FalhaIntegracaoHttpException)
            {
                // O cliente HTTP já registrou cada chamada com seu diagnóstico sanitizado.
            }
            catch (Exception ex)
            {
                logger.LogError("Sincronização noturna Sisnetsul falhou ({Tipo}).", ex.GetType().Name);
            }
        }
    }
}
