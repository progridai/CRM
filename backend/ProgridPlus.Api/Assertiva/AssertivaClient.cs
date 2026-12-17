using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ProgridPlus.Api.Infraestrutura;

namespace ProgridPlus.Api.Assertiva;

public sealed class AssertivaClient(IHttpClientFactory factory, AssertivaSegredo segredo,
    ILogger<AssertivaClient> logger, IHttpContextAccessor contexto)
{
    public const string NomeHttpClient = "Assertiva";
    private readonly SemaphoreSlim _tokenLock = new(1);
    private Token? _token;

    internal async Task TestarAutenticacaoAsync(AssertivaConfiguracao config, CancellationToken ct) =>
        _ = await ObterTokenAsync(config, renovar: true, ct);

    internal async Task<AssertivaResposta> ConsultarCpfAsync(
        AssertivaConfiguracao config, string cpf, CancellationToken ct)
    {
        var token = await ObterTokenAsync(config, renovar: false, ct);
        using var client = factory.CreateClient(NomeHttpClient);
        var uri = new Uri(client.BaseAddress!,
            $"localize/v3/cpf?cpf={cpf}&idFinalidade={config.Finalidade.ToString(CultureInfo.InvariantCulture)}");
        try
        {
            var (_, dados) = await IntegracaoHttp.ExecutarAsync(client, logger, "Assertiva", "Consultar contatos por CPF",
                HttpMethod.Get, uri, token.Valor, null, 20, IntegracaoHttp.TraceId(contexto),
                pedido => pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Valor),
                LerConsulta, ct, limiteResposta: 2 * 1024 * 1024);
            return dados;
        }
        catch (FalhaIntegracaoHttpException ex)
        {
            if (ex.Detalhes[0].StatusHttpExterno == 401)
                Interlocked.CompareExchange(ref _token, null, token);
            throw TraduzirFalha(ex, autenticacao: false);
        }
    }

    private static AssertivaResposta LerConsulta(int status, string? resposta)
    {
        if (status == (int)HttpStatusCode.NoContent)
            return new AssertivaResposta(null, new([], []), status);

        using var json = JsonDocument.Parse(resposta ?? string.Empty);
        var raiz = json.RootElement;
        if (raiz.ValueKind != JsonValueKind.Object || !raiz.TryGetProperty("resposta", out var dados)
            || dados.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null))
            throw RespostaInvalida("$.resposta");

        var protocolo = Texto(Campo(raiz, "cabecalho"), "protocolo");
        if (protocolo?.Length > 128)
            protocolo = null;

        var telefones = Campo(dados, "telefones");
        var numeros = LerTelefones(Campo(telefones, "moveis"), "CELULAR")
            .Concat(LerTelefones(Campo(telefones, "fixos"), "TELEFONE"))
            .Concat(LerTelefones(telefones, null))
            .DistinctBy(t => t.Numero)
            .ToArray();

        var emails = Itens(Campo(dados, "emails"))
            .Select(item => Texto(item, "email") ?? Valor(item))
            .Where(email => email is { Length: <= 254 } && System.Net.Mail.MailAddress.TryCreate(email, out var valido)
                && string.Equals(valido.Address, email, StringComparison.Ordinal))
            .Select(email => email!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new AssertivaResposta(protocolo, new(numeros, emails), status);
    }

    private async Task<Token> ObterTokenAsync(AssertivaConfiguracao config, bool renovar, CancellationToken ct)
    {
        await _tokenLock.WaitAsync(ct);
        try
        {
            var atual = Volatile.Read(ref _token);
            if (!renovar && atual?.Revisao == config.Revisao && atual.ExpiraEm > DateTime.UtcNow)
                return atual;

            using var client = factory.CreateClient(NomeHttpClient);
            var inicio = DateTime.UtcNow;
            var secret = segredo.Abrir(config.SecretProtegido);
            var credenciais = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{config.ClientId}:{secret}"));
            try
            {
                var (_, token) = await IntegracaoHttp.ExecutarAsync(client, logger, "Assertiva", "Autenticar",
                    HttpMethod.Post, new Uri(client.BaseAddress!, "oauth2/v3/token"), secret,
                    new { grant_type = "client_credentials" }, 20, IntegracaoHttp.TraceId(contexto), pedido =>
                    {
                        pedido.Headers.Authorization = new AuthenticationHeaderValue("Basic", credenciais);
                        pedido.Content = new FormUrlEncodedContent([new("grant_type", "client_credentials")]);
                    }, (_, resposta) =>
                    {
                        using var json = JsonDocument.Parse(resposta ?? string.Empty);
                        var valor = Texto(json.RootElement, "access_token");
                        if (string.IsNullOrWhiteSpace(valor) || valor.Any(char.IsWhiteSpace))
                            throw RespostaInvalida("$.access_token");
                        var expira = Campo(json.RootElement, "expires_in");
                        if (expira.ValueKind != JsonValueKind.Number || !expira.TryGetInt32(out var segundos) || segundos <= 0)
                            throw RespostaInvalida("$.expires_in");
                        return new Token(config.Revisao, valor, inicio.AddSeconds(segundos - Math.Min(10, segundos / 5)));
                    }, ct, limiteResposta: 2 * 1024 * 1024);
                Volatile.Write(ref _token, token);
                return token;
            }
            catch (FalhaIntegracaoHttpException ex)
            {
                throw TraduzirFalha(ex, autenticacao: true);
            }
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private static AssertivaFalha TraduzirFalha(FalhaIntegracaoHttpException ex, bool autenticacao)
    {
        var falha = ex.Detalhes[0];
        var status = falha.StatusHttpExterno;
        if (falha.Tipo is "JsonException" or "ContratoJson")
            return new(502, "resposta_invalida", "A Assertiva retornou uma resposta inesperada.", status, falha);

        return status switch
        {
            401 => new(502, "autenticacao", "A Assertiva recusou a autenticação. Verifique as credenciais.", status, falha),
            403 => new(502, "permissao", "A Assertiva negou acesso. Verifique a permissão do contrato e a finalidade configurada.", status, falha),
            null or 429 or >= 500 => new(503, "indisponivel", "A Assertiva está indisponível. Tente novamente mais tarde.", status, falha),
            _ when falha.Tipo != "HttpStatus" => new(503, "indisponivel", "A Assertiva está indisponível. Tente novamente mais tarde.", status, falha),
            _ => new(502, "rejeitada",
                autenticacao ? "A Assertiva rejeitou o pedido de autenticação." : "A Assertiva rejeitou a consulta.", status, falha)
        };
    }

    private static RespostaIntegracaoException RespostaInvalida(string caminho) =>
        new("ContratoJson", "A Assertiva retornou um campo ausente ou inválido.", caminho);

    private static IEnumerable<AssertivaTelefone> LerTelefones(JsonElement grupo, string? tipo)
    {
        foreach (var item in Itens(grupo))
        {
            var numero = Texto(item, "numero") ?? Texto(item, "telefone") ?? Valor(item);
            if (numero is null)
                continue;

            var digitos = NormalizarTelefone(numero);
            var ddd = Texto(item, "ddd");
            if (digitos.Length is 8 or 9 && ddd is not null)
                digitos = NormalizarTelefone(ddd + digitos);

            if (digitos.Length is 10 or 11)
                yield return new(digitos, tipo ?? (digitos.Length == 11 ? "CELULAR" : "TELEFONE"));
        }
    }

    internal static string NormalizarTelefone(string numero)
    {
        var digitos = Regex.Replace(numero, "[^0-9]", "");
        return digitos.Length is 12 or 13 && digitos.StartsWith("55", StringComparison.Ordinal)
            ? digitos[2..] : digitos;
    }

    private static IEnumerable<JsonElement> Itens(JsonElement elemento) =>
        elemento.ValueKind == JsonValueKind.Array ? elemento.EnumerateArray() : [];

    private static JsonElement Campo(JsonElement elemento, string nome) =>
        elemento.ValueKind == JsonValueKind.Object && elemento.TryGetProperty(nome, out var valor) ? valor : default;

    private static string? Texto(JsonElement elemento, string campo) => Valor(Campo(elemento, campo));

    private static string? Valor(JsonElement elemento) => elemento.ValueKind switch
    {
        JsonValueKind.String => elemento.GetString()?.Trim(),
        JsonValueKind.Number => elemento.GetRawText(),
        _ => null
    };

    private sealed record Token(Guid Revisao, string Valor, DateTime ExpiraEm);
}
