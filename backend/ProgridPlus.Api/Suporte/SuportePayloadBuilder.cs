using System.Linq.Expressions;
using System.Text.Json.Serialization;

namespace ProgridPlus.Api.Suporte;

internal sealed record SuporteContextoEnvio(string BaseUrl, string? Versao, string[] Perfil);
internal sealed record SuporteAnexoDto(Guid Id, string Nome, string Tipo, long Tamanho,
    [property: JsonIgnore] string TokenPublico);
internal sealed record SuporteMensagemDto(
    Guid Id, string Autor, string Texto, string? Tela, DateTime CriadoEm, string? TrelloCardUrl,
    string? StatusEnvio, Guid? EmRespostaA, DateTime? LidaEm, List<SuporteAnexoDto> Anexos)
{
    public static readonly Expression<Func<SuporteMensagem, SuporteMensagemDto>> Projetar = mensagem =>
        new SuporteMensagemDto(mensagem.Id, mensagem.Autor, mensagem.Texto, mensagem.Tela, mensagem.CriadoEm,
            mensagem.TrelloCardUrl, mensagem.StatusEnvio, mensagem.EmRespostaA, mensagem.LidaEm,
            mensagem.Anexos.OrderBy(anexo => anexo.CriadoEm).ThenBy(anexo => anexo.Id)
                .Select(anexo => new SuporteAnexoDto(anexo.Id, anexo.Nome, anexo.Tipo, anexo.Tamanho, anexo.TokenPublico)).ToList());

    public static readonly Func<SuporteMensagem, SuporteMensagemDto> DeEntidade = Projetar.Compile();
}

internal sealed record SuporteWebhookUsuario(string Id, string Nome, string Email, string[] Perfil);
internal sealed record SuporteWebhookAnexo(Guid Id, string Nome, string Tipo, long Tamanho, string Url, string UrlPublica);
internal sealed record SuporteWebhookMensagem(
    Guid Id, string Autor, string Texto, DateTime CriadoEm, SuporteWebhookAnexo[] Anexos);
internal sealed record SuporteWebhookPayload(
    Guid ConversaId, Guid MensagemId, string Modo, SuporteWebhookUsuario Usuario, string? Tela,
    string? Versao, string CallbackUrl, SuporteWebhookMensagem[] Mensagens);

internal static class SuportePayloadBuilder
{
    public static SuporteWebhookPayload Criar(SuporteConversa conversa, SuporteMensagem mensagem,
        SuporteContextoEnvio contexto, IEnumerable<SuporteMensagemDto> historico)
    {
        var baseUrl = contexto.BaseUrl.TrimEnd('/');
        return new SuporteWebhookPayload(
            conversa.Id, mensagem.Id, conversa.Modo,
            new SuporteWebhookUsuario(conversa.UsuarioId, conversa.UsuarioNome, conversa.UsuarioEmail, contexto.Perfil),
            mensagem.Tela, contexto.Versao, $"{baseUrl}/api/suporte/respostas",
            historico.OrderBy(item => item.CriadoEm).ThenBy(item => item.Id)
                .Select(item => new SuporteWebhookMensagem(item.Id, item.Autor, item.Texto, item.CriadoEm,
                    item.Anexos.Select(anexo => new SuporteWebhookAnexo(anexo.Id, anexo.Nome, anexo.Tipo,
                        anexo.Tamanho, $"{baseUrl}/api/suporte/anexos/{anexo.Id}/assistente",
                        $"{baseUrl}/api/suporte/anexos/publico/{anexo.TokenPublico}")).ToArray()))
                .ToArray());
    }
}
