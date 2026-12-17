using System.Globalization;
using System.Text.Json;
using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.WhatsApp;

public sealed class SisnetsulWhatsAppClient(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<SisnetsulWhatsAppClient> logger,
    IHttpContextAccessor? contexto = null)
{
    public async Task<SisnetsulDisparoResultado> DispararAsync(
        WhatsAppConfiguracaoInterna configuracao,
        WhatsAppTemplateDto template,
        string titulo,
        IReadOnlyList<WhatsAppDestinatarioPreparado> destinatarios,
        CancellationToken ct)
    {
        var credencial = configuration["Integracoes:Sisnetsul:ApiKey"]?.Trim();
        var payload = new
        {
            titulo,
            canal = configuracao.Canal.Trim(),
            template = template.Nome,
            templateLanguage = template.Idioma,
            destinatarios = destinatarios.Select(destinatario => new
            {
                numero = destinatario.Numero,
                nome = destinatario.Nome,
                mensagem = destinatario.Mensagem,
                variaveis = destinatario.Variaveis,
            }),
            abrirAtendimento = configuracao.AbrirAtendimento,
            filaDisparo = configuracao.FilaDisparo,
            agenteDisparo = configuracao.AgenteDisparo,
        };

        try
        {
            var (status, campanha) = await IntegracaoHttp.ExecutarAsync(httpClient, logger, "Sisnetsul",
                "Disparar campanha WhatsApp", HttpMethod.Post, configuracao.BaseUrl, configuracao.EndpointDisparo,
                credencial, payload, configuracao.TimeoutSegundos, IntegracaoHttp.TraceId(contexto), InterpretarDisparo, ct);
            return new(true, campanha, "Campanha aceita pela Sisnetsul.", false, status, null);
        }
        catch (FalhaIntegracaoHttpException ex)
        {
            var falha = ex.Detalhes[0];
            var incerto = falha.Tipo is not ("Configuracao" or "HttpStatus" or "RespostaNegativa");
            var mensagem = incerto
                ? "Não foi possível confirmar o disparo. Consulte o histórico antes de reenviar."
                : falha.Mensagem;
            return new(false, null, mensagem, incerto, falha.StatusHttpExterno, falha);
        }
    }

    private static long? InterpretarDisparo(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object)
            throw new RespostaIntegracaoException("ContratoJson", "Esperava um objeto com o resultado da campanha.", "$");

        var sucesso = SisnetsulCatalogoParser.Campo(json, "success");
        var caminho = "$.success";
        if (sucesso.ValueKind == JsonValueKind.Undefined)
        {
            sucesso = SisnetsulCatalogoParser.Campo(json, "sucesso");
            caminho = "$.sucesso";
        }
        var aceito = SisnetsulCatalogoParser.Booleano(sucesso);
        if (aceito == false)
            throw new RespostaIntegracaoException("RespostaNegativa", "A Sisnetsul recusou a campanha.", caminho);
        if (aceito is null && sucesso.ValueKind != JsonValueKind.Undefined)
            throw new RespostaIntegracaoException("ContratoJson", "Indicador de sucesso inválido.", caminho);

        var id = SisnetsulCatalogoParser.Campo(json, "campanhaId");
        if (id.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            if (aceito == true) return null;
            throw new RespostaIntegracaoException("ContratoJson", "A resposta não confirma o aceite da campanha.", caminho);
        }
        if (!long.TryParse(id.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var campanha) || campanha <= 0)
            throw new RespostaIntegracaoException("ContratoJson", "Identificador da campanha inválido.", "$.campanhaId");
        return campanha;
    }
}

public sealed record SisnetsulDisparoResultado(
    bool Sucesso,
    long? CampanhaId,
    string Mensagem,
    bool ResultadoIncerto,
    int? HttpStatusFornecedor,
    FalhaIntegracaoHttp? Falha);

public sealed record WhatsAppConfiguracaoInterna(
    long IntegracaoId,
    Guid PublicId,
    string Nome,
    string Fornecedor,
    string BaseUrl,
    string EndpointDisparo,
    string Canal,
    string TemplatePadrao,
    string TemplateLanguage,
    string MensagemTemplate,
    string SeguroPadrao,
    bool AbrirAtendimento,
    string? FilaDisparo,
    string? AgenteDisparo,
    int TimeoutSegundos,
    DateTime AtualizadoEm,
    string? AtualizadoPor,
    long? FilaPadraoId = null,
    bool CanalSincronizado = false)
{
    // O Dapper pode atribuir e converter campos legados, como smallint no timeout.
    private WhatsAppConfiguracaoInterna() : this(0, Guid.Empty, "", "", "", "", "", "", "", "", "",
        false, null, null, 0, default, null)
    {
    }
}

public sealed record WhatsAppDestinatarioPreparado(
    long NegocioId,
    Guid NegocioPublicId,
    IReadOnlyList<long> NegocioIdsRelacionados,
    string Nome,
    string Numero,
    string Mensagem,
    IReadOnlyDictionary<string, string> Variaveis);
