using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.Voip;

public sealed record VoipConfiguracaoDto(
    string UrlApi,
    bool Ativo,
    bool TokenConfigurado,
    DateTime? AtualizadoEm,
    string? AtualizadoPor);

public sealed record SalvarVoipRequest(string? UrlApi, string? Token, bool Ativo);

public sealed record LigarVoipRequest(string? Ramal, string? Destino, string? Negocio = null);

public sealed record LigarVoipResposta(string Mensagem);

public sealed record VoipHistoricoDto(
    Guid Id,
    DateTime DataHora,
    string Cobrador,
    string Ramal,
    string Destino,
    string Status,
    int? HttpStatus,
    string? CodigoErro,
    string? MensagemErro);

public sealed class VoipFalha(int status, string codigo, string message, FalhaIntegracaoHttp? falha = null) : Exception(message)
{
    public int Status { get; } = status;
    public string Codigo { get; } = codigo;
    public FalhaIntegracaoHttp? Falha { get; } = falha;
}
