using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.Comtele;

public sealed record ComteleConfiguracaoDto(string BaseUrl, string? Sender, bool IncluirPrefixo55, bool ChaveConfigurada);
public sealed record SalvarComteleRequest(string? BaseUrl, string? Sender, bool IncluirPrefixo55, string? ChaveApi);
public sealed record SmsSelecaoRequest(
    IReadOnlyList<Guid>? NegocioIds, IReadOnlyList<string?>? Estipulantes = null, string? Estipulante = null);
public sealed record SmsMassaRequest(
    Guid OperacaoId, IReadOnlyList<Guid>? NegocioIds, string? Conteudo, string? RevisaoPrevia,
    IReadOnlyList<string?>? Estipulantes = null, string? Estipulante = null);
public sealed record SmsFichaRequest(Guid OperacaoId, string? Telefone, string? Conteudo);

public sealed record SmsTelefoneDto(string Telefone, string Tipo, bool Principal);
public sealed record SmsFichaDto(bool ChaveConfigurada, IReadOnlyList<SmsTelefoneDto> Telefones);
public sealed record SmsPreviaDestinatarioDto(Guid NegocioPublicId, string Nome, string? Telefone, string? Motivo);
public sealed record SmsPreviaDto(
    IReadOnlyList<SmsPreviaDestinatarioDto> Destinatarios, int TotalValidos, int TotalLotes, bool ChaveConfigurada, string Revisao);

public sealed record SmsDisparoDto(
    Guid PublicId, string Conteudo, DateTime CriadoEm, string Cobrador,
    int TotalAceitos, int TotalErros, int TotalIncertos, int TotalPendentes, int TotalIgnorados, int TotalNaoEnviados)
{
    internal IReadOnlyList<FalhaIntegracaoHttp>? Falhas { get; init; }
}

public sealed record SmsLogDto(
    long Id, string Nome, string? Telefone, string Conteudo, DateTime CriadoEm, string Cobrador, string Origem,
    string Status, int? Lote, int? HttpStatus, string? RequestUniqueId, string? Resposta);

public sealed record SmsDisparoDetalheDto(SmsDisparoDto Disparo, IReadOnlyList<SmsLogDto> Destinatarios);

internal sealed record ComteleConfiguracao(string BaseUrl, string? Sender, bool IncluirPrefixo55, string? ChaveProtegida);
internal sealed record ComteleResultado(
    string Status, int? HttpStatus, string? RequestUniqueId, string Resposta, bool Interromper = false, FalhaIntegracaoHttp? Falha = null);

public sealed class ComteleFalha(int status, string mensagem) : Exception(mensagem)
{
    public int Status { get; } = status;
}
