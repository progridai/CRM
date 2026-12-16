namespace ProgridPlus.Api.WhatsApp;

public sealed record WhatsAppAtalhoConfiguracaoDto(
    bool Ativo,
    string Canal);

public sealed record WhatsAppConfiguracaoDto(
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
    bool CredencialConfigurada,
    DateTime AtualizadoEm,
    string? AtualizadoPor,
    long? FilaPadraoId = null);

public sealed record AtualizarWhatsAppConfiguracaoRequest(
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
    long? FilaPadraoId = null);

public sealed record CriarDisparoWhatsAppRequest(
    string Titulo,
    IReadOnlyList<Guid> NegocioIds,
    string? Tipo = null,
    string? Parcela = null,
    string? Seguro = null,
    Guid? TemplateId = null,
    IReadOnlyDictionary<string, string?>? Variaveis = null,
    IReadOnlyList<WhatsAppTelefoneSelecionadoDto>? Telefones = null,
    IReadOnlyList<string?>? Estipulantes = null,
    string? Estipulante = null);

public sealed record WhatsAppTelefoneSelecionadoDto(long Id, string Numero);

public sealed record WhatsAppTelefoneDto(
    long Id, string Tipo, string Valor, bool Principal, string? Observacao, string? Numero, string? Motivo);

public sealed record WhatsAppPreviewDestinatarioDto(
    Guid NegocioPublicId,
    string Nome,
    string Numero,
    string Mensagem,
    string Parcela,
    string Seguro,
    IReadOnlyDictionary<string, string> Variaveis);

public sealed record WhatsAppPreviewExcluidoDto(
    Guid NegocioPublicId,
    string Nome,
    string? Numero,
    string Motivo);

public sealed record WhatsAppPreviewDto(
    int Selecionados,
    int Aptos,
    int Excluidos,
    IReadOnlyList<WhatsAppPreviewDestinatarioDto> Destinatarios,
    IReadOnlyList<WhatsAppPreviewExcluidoDto> ItensExcluidos,
    string MensagemTemplate,
    WhatsAppTemplateDto Template,
    IReadOnlyList<string> VariaveisPendentes,
    IReadOnlyList<WhatsAppTelefoneDto>? Telefones = null);

public sealed record WhatsAppTemplateVariavelDto(
    string Chave,
    string Componente,
    string? Exemplo,
    string? CampoPadrao,
    string? Fonte = null,
    bool Confirmada = false,
    [property: System.Text.Json.Serialization.JsonIgnore] string? TextoFixo = null);

public sealed record WhatsAppTemplateDto(
    Guid? PublicId,
    string Nome,
    string Canal,
    string Idioma,
    string? Categoria,
    string ParameterFormat,
    string? Cabecalho,
    string Corpo,
    string? Rodape,
    IReadOnlyList<WhatsAppTemplateVariavelDto> Variaveis,
    bool Padrao,
    string? BloqueioMassa = null);

public sealed record WhatsAppConfigVariavelDto(string Fonte, string? TextoFixo, long ConfirmadoPor, DateTime ConfirmadoEm);

public sealed record WhatsAppVariavelDeParaDto(
    string Chave, IReadOnlyList<string> Componentes, string? Exemplo, string? Sugestao, WhatsAppConfigVariavelDto? Configuracao);

public sealed record WhatsAppTemplateDeParaDto(
    WhatsAppTemplateDto Template, string Versao, string Status, IReadOnlyList<WhatsAppVariavelDeParaDto> Variaveis);

public sealed record WhatsAppSalvarVariavelDto(string Chave, string Fonte, string? TextoFixo);
public sealed record WhatsAppSalvarDeParaRequest(
    string Versao, IReadOnlyList<WhatsAppSalvarVariavelDto>? Variaveis = null, bool ConfirmarSugestoes = false);

public sealed record WhatsAppImportacaoTemplatesDto(
    int Inseridos, int Atualizados, int Ignorados, string? Mensagem = null);

public sealed record WhatsAppDisparoResumoDto(
    Guid PublicId,
    string Tipo,
    string Titulo,
    string Template,
    string Status,
    int TotalSelecionados,
    int TotalDestinatarios,
    int TotalExcluidos,
    string EndpointFornecedor,
    int? HttpStatusFornecedor,
    long? CampanhaIdExterno,
    string? MensagemRetorno,
    string? Erro,
    DateTime CriadoEm,
    DateTime? ConcluidoEm,
    string OperadorNome,
    SisnetsulDiagnosticoDto? Diagnostico = null,
    IReadOnlyList<WhatsAppResultadoNumeroDto>? ResultadosPorNumero = null);

public sealed record WhatsAppResultadoNumeroDto(
    string Numero, Guid DisparoPublicId, string Status, string? Erro);

public sealed record SisnetsulDiagnosticoDto(
    SisnetsulRequisicaoDiagnosticoDto Requisicao,
    SisnetsulRespostaDiagnosticoDto Resposta);

public sealed record SisnetsulRequisicaoDiagnosticoDto(
    string Metodo,
    string Url,
    IReadOnlyDictionary<string, string> Cabecalhos,
    string Curl,
    string Titulo,
    string Canal,
    string Template,
    string TemplateLanguage,
    int TotalDestinatarios,
    IReadOnlyList<string> NumerosDestinatarios,
    IReadOnlyList<string> CamposPorDestinatario,
    bool AbrirAtendimento,
    string? FilaDisparo,
    string? AgenteDisparo);

public sealed record SisnetsulRespostaDiagnosticoDto(
    int? HttpStatus,
    string? Corpo);

public sealed record WhatsAppDisparoDestinatarioDto(
    Guid? NegocioPublicId,
    string Nome,
    string? Numero,
    string? Mensagem,
    string Status,
    string? Erro);

public sealed record WhatsAppDisparoDetalheDto(
    WhatsAppDisparoResumoDto Disparo,
    IReadOnlyList<WhatsAppDisparoDestinatarioDto> Destinatarios);
