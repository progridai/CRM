using System.Linq.Expressions;
using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.Suporte;

internal sealed record SuporteContextoEnvio(string BaseUrl, string? Versao, string[] Perfil);
internal sealed record SuporteAnexoDto(Guid Id, string Nome, string Tipo, long Tamanho,
    [property: JsonIgnore] string TokenPublico);
internal sealed record SuporteMensagemDto(
    Guid Id, string Autor, string Texto, string? Tela, DateTime CriadoEm, string? TrelloCardUrl,
    string? StatusEnvio, Guid? EmRespostaA, DateTime? LidaEm, List<SuporteAnexoDto> Anexos,
    [property: JsonIgnore] string? ErroEnvio = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FalhaIntegracaoHttp? Detalhes
    {
        get
        {
            if (StatusEnvio != "erro" || ErroEnvio is null || !ErroEnvio.StartsWith('{')) return null;
            try { return JsonSerializer.Deserialize<FalhaIntegracaoHttp>(ErroEnvio); }
            catch (JsonException) { return null; }
        }
    }

    public static readonly Expression<Func<SuporteMensagem, SuporteMensagemDto>> Projetar = mensagem =>
        new SuporteMensagemDto(mensagem.Id, mensagem.Autor, mensagem.Texto, mensagem.Tela, mensagem.CriadoEm,
            mensagem.TrelloCardUrl, mensagem.StatusEnvio, mensagem.EmRespostaA, mensagem.LidaEm,
            mensagem.Anexos.OrderBy(anexo => anexo.CriadoEm).ThenBy(anexo => anexo.Id)
                .Select(anexo => new SuporteAnexoDto(anexo.Id, anexo.Nome, anexo.Tipo, anexo.Tamanho, anexo.TokenPublico)).ToList(), mensagem.ErroEnvio);

    public static readonly Func<SuporteMensagem, SuporteMensagemDto> DeEntidade = Projetar.Compile();
}

internal sealed record SuporteWebhookUsuario(string Id, string Nome, string Email, string[] Perfil);
internal sealed record SuporteWebhookAnexo(Guid Id, string Nome, string Tipo, long Tamanho, string Url, string UrlPublica);
internal sealed record SuporteWebhookMensagem(
    Guid Id, string Autor, string Texto, DateTime CriadoEm, SuporteWebhookAnexo[] Anexos, bool TextoTruncado);
internal sealed record SuporteWebhookMensagemNova(
    Guid Id, string Autor, string Texto, DateTime CriadoEm, SuporteWebhookAnexo[] Anexos);
internal sealed record SuporteWebhookPayload(
    Guid ConversaId, Guid MensagemId, string Modo, SuporteWebhookUsuario Usuario, string? Tela,
    string? Versao, string CallbackUrl, int TotalMensagens, int MensagensEnviadas, bool HistoricoParcial,
    SuporteWebhookMensagemNova MensagemNova, SuporteWebhookMensagem[] Mensagens);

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

    public int MedirBytesEssenciais()
    {
        var leitor = new Utf8JsonReader(Json);
        while (leitor.Read())
        {
            if (leitor.TokenType != JsonTokenType.PropertyName || leitor.CurrentDepth != 1 ||
                !leitor.ValueTextEquals("mensagemNova"u8)) continue;
            leitor.Read();
            leitor.Skip();
            return (int)leitor.BytesConsumed;
        }
        throw new InvalidOperationException("A mensagem nova não foi serializada.");
    }
}

internal static class SuportePayloadBuilder
{
    private const string SufixoTruncado = "… [truncado]";
    private const string PonteiroMensagemNova = "[texto completo em mensagemNova]";
    private static readonly JsonSerializerOptions JsonWebhook = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static SuporteWebhookEnvio Criar(SuporteConversa conversa, SuporteMensagem mensagem,
        SuporteContextoEnvio contexto, IEnumerable<SuporteMensagemDto> historico, int totalMensagens, SuporteOpcoes opcoes)
    {
        var ordenadas = historico.DistinctBy(m => m.Id).OrderBy(m => m.CriadoEm).ThenBy(m => m.Id).ToArray();
        var indiceNova = Array.FindIndex(ordenadas, m => m.Id == mensagem.Id);
        if (indiceNova < 0)
            throw new InvalidOperationException("A mensagem nova precisa constar no histórico do envio.");

        var ultimaResposta = ordenadas.LastOrDefault(m => m.Autor == "assistente")?.Id;
        var pendentes = ordenadas.Take(indiceNova).Reverse().TakeWhile(m => m.Autor == "usuario")
            .Select(m => m.Id).ToHashSet();
        var baseUrl = contexto.BaseUrl.TrimEnd('/');
        var nova = Projetar(ordenadas[indiceNova], baseUrl, opcoes.TextoNovaMaxChars);
        var mensagemNova = new SuporteWebhookMensagemNova(nova.Id, nova.Autor, nova.Texto, nova.CriadoEm, nova.Anexos);

        SuporteWebhookEnvio Serializar(List<SuporteWebhookMensagem> mensagens)
        {
            // A contagem mantém a semântica anterior: número de entradas no array "mensagens".
            var payload = new SuporteWebhookPayload(
                conversa.Id, mensagem.Id, conversa.Modo,
                new SuporteWebhookUsuario(conversa.UsuarioId, conversa.UsuarioNome, conversa.UsuarioEmail, contexto.Perfil),
                mensagem.Tela, contexto.Versao, $"{baseUrl}/api/suporte/respostas", totalMensagens, mensagens.Count,
                mensagens.Count < totalMensagens || nova.TextoTruncado || mensagens.Any(m => m.TextoTruncado),
                mensagemNova, mensagens.ToArray());
            return new SuporteWebhookEnvio(payload, JsonSerializer.SerializeToUtf8Bytes(payload, JsonWebhook));
        }

        var essencial = Serializar([]);
        if (essencial.Json.Length > opcoes.PayloadMaxBytes)
            return essencial;

        bool Prioritaria(Guid id) => id == mensagem.Id || id == ultimaResposta || pendentes.Contains(id);

        var escolhidas = ordenadas.Where(m => Prioritaria(m.Id)).Select(m => m.Id).ToHashSet();
        foreach (var anterior in ordenadas.Reverse())
        {
            if (escolhidas.Count >= opcoes.HistoricoMaxMensagens) break;
            escolhidas.Add(anterior.Id);
        }

        var historicoEnviado = ordenadas.Where(m => m.Id != nova.Id && escolhidas.Contains(m.Id))
            .Select(m => Projetar(m, baseUrl, opcoes.TextoHistoricoMaxChars)).ToList();
        historicoEnviado.Add(nova);

        var envio = Serializar(historicoEnviado);
        if (envio.Json.Length <= opcoes.PayloadMaxBytes) return envio;

        historicoEnviado[^1] = nova with { Texto = PonteiroMensagemNova, TextoTruncado = true };
        envio = Serializar(historicoEnviado);
        if (envio.Json.Length <= opcoes.PayloadMaxBytes) return envio;

        // Ajusta o texto antes de retirar contexto. Dentro de cada grupo, começa pelo mais antigo.
        var ordemDeReducao = historicoEnviado.Take(historicoEnviado.Count - 1)
            .Select((item, indice) => (item.Id, Indice: indice))
            .OrderBy(item => item.Id == ultimaResposta ? 2 : pendentes.Contains(item.Id) ? 1 : 0)
            .ToArray();
        var excesso = envio.Json.Length - opcoes.PayloadMaxBytes;
        foreach (var (id, indice) in ordemDeReducao)
        {
            if (excesso <= 0) break;
            if (id == ultimaResposta) continue;
            var item = historicoEnviado[indice];
            var tamanho = Tamanho(item);
            var reduzida = Encurtar(item, tamanho - excesso);
            historicoEnviado[indice] = reduzida;
            excesso -= tamanho - Tamanho(reduzida);
        }

        envio = Serializar(historicoEnviado);
        if (envio.Json.Length <= opcoes.PayloadMaxBytes) return envio;

        foreach (var (id, _) in ordemDeReducao)
        {
            // Preserva a última resposta com seu texto até que seja o único contexto restante.
            if (id == ultimaResposta)
            {
                var resposta = historicoEnviado[0];
                historicoEnviado[0] = Encurtar(resposta, Tamanho(resposta) - (envio.Json.Length - opcoes.PayloadMaxBytes));
                envio = Serializar(historicoEnviado);
                if (envio.Json.Length <= opcoes.PayloadMaxBytes) return envio;
            }
            historicoEnviado.RemoveAll(m => m.Id == id);
            // Verifica o JSON inteiro, inclusive a contagem e o indicador de histórico parcial.
            envio = Serializar(historicoEnviado);
            if (envio.Json.Length <= opcoes.PayloadMaxBytes) return envio;
        }

        // Sem espaço para a cópia legada com seus metadados e anexos, envia apenas a mensagem principal.
        return essencial;
    }

    private static SuporteWebhookMensagem Projetar(SuporteMensagemDto mensagem, string baseUrl, int limiteChars)
    {
        var item = new SuporteWebhookMensagem(mensagem.Id, mensagem.Autor, mensagem.Texto, mensagem.CriadoEm,
            mensagem.Anexos.Select(a => new SuporteWebhookAnexo(a.Id, a.Nome, a.Tipo, a.Tamanho,
                $"{baseUrl}/api/suporte/anexos/{a.Id}/assistente",
                $"{baseUrl}/api/suporte/anexos/publico/{a.TokenPublico}")).ToArray(), false);
        var limite = Math.Max(SufixoTruncado.Length, limiteChars);
        return item.Texto.Length > limite ? ComPrefixo(item, item.Texto, limite - SufixoTruncado.Length) : item;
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
