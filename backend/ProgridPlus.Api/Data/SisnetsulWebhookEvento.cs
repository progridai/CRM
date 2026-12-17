namespace ProgridPlus.Api.Data;

internal sealed class SisnetsulWebhookEvento
{
    public long Id { get; set; }
    public DateTime RecebidoEm { get; set; }
    public required string Payload { get; init; }
    public string? Headers { get; init; }
    public string? IpOrigem { get; init; }
    public bool Processado { get; set; }
}
