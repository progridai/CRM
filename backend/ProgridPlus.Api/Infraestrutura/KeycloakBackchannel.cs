using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace ProgridPlus.Api.Infraestrutura;

internal sealed class KeycloakBackchannel(HttpMessageHandler transporte, ILogger<KeycloakBackchannel> logger,
    IHttpContextAccessor contexto) : DelegatingHandler(transporte)
{
    private static readonly object ChaveFalha = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
    {
        var inicio = Stopwatch.GetTimestamp();
        var trace = IntegracaoHttp.TraceId(contexto);
        HttpResponseMessage resposta;
        try
        {
            resposta = await base.SendAsync(pedido, ct);
        }
        catch (Exception ex) when ((ex is HttpRequestException or IOException or OperationCanceledException)
            && contexto.HttpContext?.RequestAborted.IsCancellationRequested != true)
        {
            Registrar(null, null, ex);
            if (ex is OperationCanceledException) throw;
            throw new HttpRequestException("Falha no acesso aos metadados de autenticação.");
        }

        if (!resposta.IsSuccessStatusCode)
        {
            string? trecho = null;
            try { trecho = await IntegracaoHttp.LerPrefixoAsync(resposta.Content, ct); }
            catch (Exception ex) when (ex is IOException or HttpRequestException or OperationCanceledException) { }

            var status = (int)resposta.StatusCode;
            Registrar(status, trecho, new RespostaIntegracaoException("HttpStatus", $"Keycloak respondeu com HTTP {status}."));
            // O leitor de metadados rejeita o status. Evite que ele anexe o conteúdo original à exceção.
            resposta.Content.Dispose();
            resposta.Content = new StringContent(string.Empty);
        }

        else
        {
            string? corpo = null;
            try
            {
                await resposta.Content.LoadIntoBufferAsync(10 * 1024 * 1024, ct);
                try { corpo = await resposta.Content.ReadAsStringAsync(ct); }
                catch (InvalidOperationException)
                {
                    throw new RespostaIntegracaoException("ContratoJson", "Os metadados informam uma codificação de texto inválida.", "$");
                }
                using var json = JsonDocument.Parse(corpo);
                if (json.RootElement.ValueKind != JsonValueKind.Object)
                    throw new RespostaIntegracaoException("ContratoJson", "Esperava um objeto de metadados do Keycloak.", "$");
            }
            catch (Exception ex) when (ex is JsonException or RespostaIntegracaoException or HttpRequestException or IOException or OperationCanceledException)
            {
                var status = (int)resposta.StatusCode;
                resposta.Dispose();
                if (contexto.HttpContext?.RequestAborted.IsCancellationRequested != true)
                    Registrar(status, corpo, ex);

                if (ex is OperationCanceledException) throw;
                throw new HttpRequestException("Falha na leitura dos metadados de autenticação.");
            }
        }

        return resposta;

        void Registrar(int? status, string? trecho, Exception erro)
        {
            var falha = IntegracaoHttp.RegistrarFalha(logger, "Keycloak", "Obter metadados de autenticação",
                pedido.Method, pedido.RequestUri, null, status, (long)Stopwatch.GetElapsedTime(inicio).TotalMilliseconds,
                null, trecho, trace, erro, ocultarCaminho: true);
            var http = contexto.HttpContext;
            if (http?.TraceIdentifier == trace)
                http.Items[ChaveFalha] = falha;
        }
    }

    internal static Task ResponderFalhaAsync(JwtBearerChallengeContext contexto)
    {
        var http = contexto.HttpContext;
        if (contexto.AuthenticateFailure is null || !http.Items.TryGetValue(ChaveFalha, out var detalhe)
            || detalhe is not FalhaIntegracaoHttp falha || http.Response.HasStarted)
            return Task.CompletedTask;

        contexto.HandleResponse();
        http.Response.Headers.WWWAuthenticate = "Bearer";
        var resultado = IntegracaoHttp.Problema(http, StatusCodes.Status401Unauthorized,
            "Não foi possível verificar a autenticação.", null, [falha]);
        http.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return http.Response.WriteAsJsonAsync(resultado.Value, options: null,
            contentType: "application/problem+json", cancellationToken: http.RequestAborted);
    }
}
