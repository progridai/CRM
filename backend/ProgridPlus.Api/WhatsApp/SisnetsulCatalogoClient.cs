using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.WhatsApp;

public sealed class SisnetsulCatalogoClient(HttpClient httpClient, IConfiguration configuration,
    ILogger<SisnetsulCatalogoClient> logger, IHttpContextAccessor? contexto = null)
{
    internal async Task<SisnetsulCatalogoRemoto> ConsultarAsync(WhatsAppConfiguracaoInterna config, CancellationToken ct)
    {
        var credencial = configuration["Integracoes:Sisnetsul:ApiKey"]?.Trim();
        var traceId = IntegracaoHttp.TraceId(contexto);
        var canal = config.Canal.Trim();

        var templates = IntegracaoHttp.ExecutarAsync(httpClient, logger, "Sisnetsul", "Consultar templates", HttpMethod.Post,
            config.BaseUrl, "/central/integracao/templates", credencial, new { canal }, config.TimeoutSegundos, traceId,
            json => SisnetsulCatalogoParser.Templates(json, canal), ct);
        var agentes = IntegracaoHttp.ExecutarAsync(httpClient, logger, "Sisnetsul", "Consultar usuários", HttpMethod.Get,
            config.BaseUrl, "/Central/integracao/usuarios", credencial, null, config.TimeoutSegundos, traceId,
            SisnetsulCatalogoParser.Agentes, ct);
        var filas = IntegracaoHttp.ExecutarAsync(httpClient, logger, "Sisnetsul", "Consultar filas", HttpMethod.Get,
            config.BaseUrl, "/Central/integracao/filas", credencial, null, config.TimeoutSegundos, traceId,
            SisnetsulCatalogoParser.Filas, ct);

        Task[] chamadas = [templates, agentes, filas];
        try
        {
            await Task.WhenAll(chamadas);
        }
        catch (FalhaIntegracaoHttpException)
        {
            ct.ThrowIfCancellationRequested();
            var falhas = chamadas.SelectMany(tarefa => tarefa.Exception?.InnerExceptions.AsEnumerable() ?? [])
                .OfType<FalhaIntegracaoHttpException>().SelectMany(falha => falha.Detalhes).ToArray();
            throw new FalhaIntegracaoHttpException(falhas);
        }

        return new((await templates).Conteudo, (await agentes).Conteudo, (await filas).Conteudo);
    }
}

public sealed record SisnetsulAgente(long Id, string Nome, string[] Filas);
public sealed record SisnetsulFila(long Id, string Nome, string[] Canais, bool Padrao);
internal sealed record SisnetsulCatalogoRemoto(
    IReadOnlyList<SisnetsulTemplate> Templates, IReadOnlyList<SisnetsulAgente> Agentes, IReadOnlyList<SisnetsulFila> Filas);
internal sealed record SisnetsulTemplate(WhatsAppTemplateImportado Modelo, string? MotivoRejeicao, string? Qualidade);
