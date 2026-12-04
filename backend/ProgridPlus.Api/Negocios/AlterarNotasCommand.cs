using System.Text.Json.Serialization;

namespace ProgridPlus.Api.Negocios;

public sealed record AlterarNotasCommand([property: JsonRequired] string? Notas);
