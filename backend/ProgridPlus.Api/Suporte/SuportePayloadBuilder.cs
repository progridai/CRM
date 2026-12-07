using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using System.Text.Json;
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
    Guid Id, string Autor, string Texto, DateTime CriadoEm, SuporteWebhookAnexo[] Anexos, bool TextoTruncado);
internal sealed record SuporteWebhookPayload(
    Guid ConversaId, Guid MensagemId, string Modo, SuporteWebhookUsuario Usuario, string? Tela,
    string? Versao, string CallbackUrl, SuporteWebhookMensagem[] Mensagens,
    int TotalMensagens, int MensagensEnviadas, bool HistoricoParcial);

internal sealed record SuporteWebhookEnvio(SuporteWebhookPayload Payload, byte[] Json)
{
    public HttpContent CriarConteudo() => new ByteArrayContent(Json)
    {
        Headers =
        {
            ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" },
            ContentLength = Json.Length
        }
    };
}

internal sealed class SuportePayloadExcedeLimiteException() : InvalidOperationException(
    "Os dados obrigatórios do webhook não cabem no limite configurado.");

internal static class SuportePayloadBuilder
{
    private const string SufixoTruncado = "… [truncado]";
    private static readonly JsonSerializerOptions JsonWebhook = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static SuporteWebhookEnvio Criar(SuporteConversa conversa, SuporteMensagem mensagem,
        SuporteContextoEnvio contexto, IEnumerable<SuporteMensagemDto> historico, int totalMensagens, SuporteOpcoes opcoes)
    {
        if (opcoes.PayloadMaxBytes <= 0)
            throw new SuportePayloadExcedeLimiteException();

        var ordenadas = historico.DistinctBy(m => m.Id).OrderBy(m => m.CriadoEm).ThenBy(m => m.Id).ToArray();
        var indiceNova = Array.FindIndex(ordenadas, m => m.Id == mensagem.Id);
        if (indiceNova < 0)
            throw new InvalidOperationException("A mensagem nova precisa constar no histórico do envio.");

        var ultimaResposta = ordenadas.LastOrDefault(m => m.Autor == "assistente")?.Id;
        var pendentes = ordenadas.Take(indiceNova).Reverse().TakeWhile(m => m.Autor == "usuario")
            .Select(m => m.Id).ToHashSet();
        bool Obrigatoria(Guid id) => id == mensagem.Id || id == ultimaResposta;

        var escolhidas = ordenadas.Where(m => Obrigatoria(m.Id) || pendentes.Contains(m.Id)).Select(m => m.Id).ToHashSet();
        foreach (var anterior in ordenadas.Reverse())
        {
            if (escolhidas.Count >= opcoes.HistoricoMaxMensagens) break;
            escolhidas.Add(anterior.Id);
        }

        var baseUrl = contexto.BaseUrl.TrimEnd('/');
        var mensagens = ordenadas.Where(m => escolhidas.Contains(m.Id)).Select(m =>
        {
            var item = new SuporteWebhookMensagem(m.Id, m.Autor, m.Texto, m.CriadoEm,
                m.Anexos.Select(a => new SuporteWebhookAnexo(a.Id, a.Nome, a.Tipo, a.Tamanho,
                    $"{baseUrl}/api/suporte/anexos/{a.Id}/assistente",
                    $"{baseUrl}/api/suporte/anexos/publico/{a.TokenPublico}")).ToArray(), false);
            var limite = Math.Max(SufixoTruncado.Length,
                m.Id == mensagem.Id ? opcoes.TextoNovaMaxChars : opcoes.TextoHistoricoMaxChars);
            return item.Texto.Length > limite ? ComPrefixo(item, item.Texto, limite - SufixoTruncado.Length) : item;
        }).ToList();

        SuporteWebhookEnvio Serializar()
        {
            var payload = new SuporteWebhookPayload(
                conversa.Id, mensagem.Id, conversa.Modo,
                new SuporteWebhookUsuario(conversa.UsuarioId, conversa.UsuarioNome, conversa.UsuarioEmail, contexto.Perfil),
                mensagem.Tela, contexto.Versao, $"{baseUrl}/api/suporte/respostas", mensagens.ToArray(),
                totalMensagens, mensagens.Count, mensagens.Count < totalMensagens || mensagens.Any(m => m.TextoTruncado));
            return new SuporteWebhookEnvio(payload, JsonSerializer.SerializeToUtf8Bytes(payload, JsonWebhook));
        }

        var envio = Serializar();
        var excesso = envio.Json.Length - opcoes.PayloadMaxBytes;
        if (excesso <= 0) return envio;

        // Reduz primeiro os textos antigos, do mais antigo ao mais recente. Mantém os metadados e URLs.
        for (var i = 0; i < mensagens.Count && excesso > 0; i++)
        {
            var item = mensagens[i];
            if (item.Id == mensagem.Id) continue;
            var tamanho = Tamanho(item);
            var reduzida = Encurtar(item, tamanho - excesso);
            mensagens[i] = reduzida;
            excesso -= tamanho - Tamanho(reduzida);
        }

        envio = Serializar();
        excesso = envio.Json.Length - opcoes.PayloadMaxBytes;
        // Retira primeiro o contexto complementar. Se necessário, retira as pendências mais antigas.
        foreach (var item in mensagens.Where(m => !Obrigatoria(m.Id)).OrderBy(m => pendentes.Contains(m.Id)).ToArray())
        {
            if (excesso <= 0) break;
            mensagens.Remove(item);
            excesso -= Tamanho(item) + 1; // Objeto removido e a vírgula que o separava.
        }

        envio = Serializar();
        if (envio.Json.Length > opcoes.PayloadMaxBytes)
        {
            var i = mensagens.FindIndex(m => m.Id == mensagem.Id);
            var nova = mensagens[i];
            var economiaDoIndicador = envio.Payload.HistoricoParcial ? 0 : 1; // true ocupa um byte a menos.
            mensagens[i] = Encurtar(nova, Tamanho(nova) - (envio.Json.Length - opcoes.PayloadMaxBytes) + economiaDoIndicador);
            envio = Serializar();
        }

        return envio.Json.Length <= opcoes.PayloadMaxBytes ? envio : throw new SuportePayloadExcedeLimiteException();
    }

    private static int Tamanho(SuporteWebhookMensagem mensagem) =>
        JsonSerializer.SerializeToUtf8Bytes(mensagem, JsonWebhook).Length;

    private static SuporteWebhookMensagem Encurtar(SuporteWebhookMensagem mensagem, int limiteBytes)
    {
        if (mensagem.Texto.Length == 0) return mensagem;

        var texto = mensagem.TextoTruncado ? mensagem.Texto[..^SufixoTruncado.Length] : mensagem.Texto;
        var melhor = ComPrefixo(mensagem, texto, 0);
        if (Tamanho(melhor) >= Tamanho(mensagem)) return mensagem;

        var inicio = 1;
        var fim = texto.Length;
        while (inicio <= fim)
        {
            var meio = inicio + (fim - inicio) / 2;
            var candidata = ComPrefixo(mensagem, texto, meio);
            if (Tamanho(candidata) <= limiteBytes)
            {
                melhor = candidata;
                inicio = meio + 1;
            }
            else
            {
                fim = meio - 1;
            }
        }
        return melhor;
    }

    private static SuporteWebhookMensagem ComPrefixo(SuporteWebhookMensagem mensagem, string texto, int tamanho)
    {
        if (tamanho > 0 && tamanho < texto.Length && char.IsHighSurrogate(texto[tamanho - 1]))
            tamanho--;
        return mensagem with { Texto = texto[..tamanho] + SufixoTruncado, TextoTruncado = true };
    }
}
