namespace ProgridPlus.Api.Negocios;

public record AtividadeDto(
    Guid PublicId,
    string Tipo,
    string Titulo,
    string? Descricao,
    DateTime OcorridoEm,
    string NomeUsuario,
    Guid NegocioPublicId,
    string? UsuarioId = null,
    bool PodeExcluir = false,
    string? TipoNome = null,
    string? TipoIcone = null,
    string? TipoCor = null
);

public sealed record AtividadeCicloDto(string Id, string MesCobranca, string Titulo, string? Descricao,
    DateTime OcorridoEm, string? NomeUsuario, string? Responsavel);
