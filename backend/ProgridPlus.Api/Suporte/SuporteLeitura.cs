using Microsoft.EntityFrameworkCore;

namespace ProgridPlus.Api.Suporte;

internal sealed record SuporteMensagemNaoLidaDto(
    Guid Id, Guid ConversaId, string Modo, string Texto, DateTime CriadoEm, string? TrelloCardUrl,
    Guid? EmRespostaA, List<SuporteAnexoDto> Anexos);

internal static class SuporteLeitura
{
    private static IQueryable<SuporteMensagem> NaoLidas(IQueryable<SuporteConversa> conversas) =>
        conversas.SelectMany(c => c.Mensagens).Where(m => m.Autor == "assistente" && m.LidaEm == null);

    public static Task<List<SuporteMensagemNaoLidaDto>> ListarAsync(IQueryable<SuporteConversa> conversas, CancellationToken ct) =>
        NaoLidas(conversas).OrderBy(m => m.CriadoEm).ThenBy(m => m.Id).Take(20)
            .Select(m => new SuporteMensagemNaoLidaDto(
                m.Id, m.ConversaId, m.Conversa.Modo, m.Texto, m.CriadoEm, m.TrelloCardUrl, m.EmRespostaA,
                m.Anexos.OrderBy(a => a.CriadoEm).ThenBy(a => a.Id)
                    .Select(a => new SuporteAnexoDto(a.Id, a.Nome, a.Tipo, a.Tamanho, a.TokenPublico)).ToList()))
            .ToListAsync(ct);

    public static IQueryable<SuporteMensagem> ParaMarcar(IQueryable<SuporteConversa> conversas, Guid[] ids) =>
        NaoLidas(conversas).Where(m => ids.Contains(m.Id));
}
