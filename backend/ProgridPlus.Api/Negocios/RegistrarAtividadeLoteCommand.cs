namespace ProgridPlus.Api.Negocios;

public record RegistrarAtividadeLoteCommand(
    Guid[]? NegocioIds,
    string? Tipo,
    string? Titulo,
    string? Descricao
);
