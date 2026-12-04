namespace ProgridPlus.Api.Suporte;

public sealed class SuporteConversa
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string UsuarioId { get; init; }
    public required string UsuarioNome { get; init; }
    public required string UsuarioEmail { get; init; }
    public required string Modo { get; init; }
    public string Status { get; init; } = "aberta";
    public DateTime CriadoEm { get; init; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
    public List<SuporteMensagem> Mensagens { get; } = [];
}

public sealed class SuporteMensagem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid ConversaId { get; init; }
    public SuporteConversa Conversa { get; init; } = null!;
    public required string Autor { get; init; }
    public required string Texto { get; init; }
    public string? Tela { get; init; }
    public DateTime CriadoEm { get; init; } = DateTime.UtcNow;
    public string? TrelloCardUrl { get; init; }
    public string? StatusEnvio { get; set; }
    public string? ErroEnvio { get; set; }
    public Guid? EmRespostaA { get; init; }
    public DateTime? LidaEm { get; set; }
    public string? ContextoEnvio { get; init; }
    public List<SuporteAnexo> Anexos { get; } = [];
}

public sealed class SuporteAnexo
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid MensagemId { get; init; }
    public SuporteMensagem Mensagem { get; init; } = null!;
    public required string Nome { get; init; }
    public required string Tipo { get; init; }
    public required long Tamanho { get; init; }
    public required byte[] Conteudo { get; init; }
    public required string TokenPublico { get; init; }
    public DateTime CriadoEm { get; init; } = DateTime.UtcNow;
}
