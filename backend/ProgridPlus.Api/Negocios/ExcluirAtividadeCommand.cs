namespace ProgridPlus.Api.Negocios;

public sealed record ExcluirAtividadeCommand(string? Motivo);

internal enum ResultadoExcluirAtividade
{
    Excluida,
    NaoEncontrada,
    Proibida
}
