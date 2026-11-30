namespace ProgridPlus.Api.Voip;

internal sealed class VoipChamada
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public long? NegocioId { get; init; }
    public long? ClienteId { get; init; }
    public required long UsuarioId { get; init; }
    public required string Ramal { get; init; }
    public required string Destino { get; init; }
    public required string Status { get; set; }
    public int? HttpStatus { get; set; }
    public string? CodigoErro { get; set; }
    public string? MensagemErro { get; set; }
    public DateTime CriadoEm { get; init; } = DateTime.UtcNow;
}
