namespace ProgridPlus.Api.Negocios;

public sealed class EtiquetaNegocioDto
{
    public Guid PublicId { get; init; }
    public string Nome { get; init; } = string.Empty;
    public string Cor { get; init; } = string.Empty;
}

public sealed record SalvarEtiquetaNegocioCommand(string? Nome, string? Cor);
public sealed record AplicarEtiquetaNegocioCommand(Guid EtiquetaPublicId);
