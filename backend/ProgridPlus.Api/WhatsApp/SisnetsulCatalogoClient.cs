using System.Net.Http.Json;
using System.Text.Json;

namespace ProgridPlus.Api.WhatsApp;

public sealed class SisnetsulCatalogoClient(HttpClient httpClient, IConfiguration configuration)
{
    internal async Task<SisnetsulCatalogoRemoto> ConsultarAsync(WhatsAppConfiguracaoInterna config, CancellationToken ct)
    {
        var credencial = configuration["Integracoes:Sisnetsul:ApiKey"]?.Trim();
        if (string.IsNullOrWhiteSpace(credencial))
            throw new InvalidOperationException("Configure a credencial da Sisnetsul antes de sincronizar.");
        if (!Uri.TryCreate(config.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri)
            || baseUri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Configure um endereço HTTPS válido para a Sisnetsul.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(config.TimeoutSegundos));

        async Task<T> LerAsync<T>(string rota, HttpMethod metodo, Func<JsonElement, T> ler)
        {
            using var pedido = new HttpRequestMessage(metodo, new Uri(baseUri, rota));
            pedido.Headers.Add("X-API-Key", credencial);
            if (metodo == HttpMethod.Post)
                pedido.Content = JsonContent.Create(new { canal = config.Canal });

            try
            {
                using var resposta = await httpClient.SendAsync(pedido, timeout.Token);
                if (!resposta.IsSuccessStatusCode)
                    throw new InvalidOperationException($"A Sisnetsul recusou {rota} (HTTP {(int)resposta.StatusCode}).");
                using var json = JsonDocument.Parse(await resposta.Content.ReadAsStreamAsync(timeout.Token));
                return ler(json.RootElement);
            }
            catch (Exception ex) when ((ex is JsonException or ArgumentException or HttpRequestException or OperationCanceledException)
                && !ct.IsCancellationRequested)
            {
                // A resposta externa e a exceção original podem conter informações sensíveis.
                throw new InvalidOperationException($"Não foi possível sincronizar {rota} com a Sisnetsul.");
            }
        }

        var templates = LerAsync("central/integracao/templates", HttpMethod.Post,
            json => SisnetsulCatalogoParser.Templates(json, config.Canal));
        var agentes = LerAsync("Central/integracao/usuarios", HttpMethod.Get, SisnetsulCatalogoParser.Agentes);
        var filas = LerAsync("Central/integracao/filas", HttpMethod.Get, SisnetsulCatalogoParser.Filas);
        await Task.WhenAll(templates, agentes, filas);
        return new(await templates, await agentes, await filas);
    }
}

public sealed record SisnetsulAgente(long Id, string Nome, string[] Filas);
public sealed record SisnetsulFila(long Id, string Nome, string[] Canais, bool Padrao);
internal sealed record SisnetsulCatalogoRemoto(
    IReadOnlyList<SisnetsulTemplate> Templates, IReadOnlyList<SisnetsulAgente> Agentes, IReadOnlyList<SisnetsulFila> Filas);
internal sealed record SisnetsulTemplate(WhatsAppTemplateImportado Modelo, string? MotivoRejeicao, string? Qualidade);
