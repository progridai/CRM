using System.Text.Json;
using System.Text.RegularExpressions;
using Npgsql;

namespace ProgridPlus.Api.Infraestrutura;

internal sealed partial class CredenciaisDiagnostico
{
    private const string Omitido = "[credencial omitida]";
    private readonly HashSet<string> _valores = new(StringComparer.Ordinal);

    internal CredenciaisDiagnostico(IConfiguration configuracao, HttpRequest request)
    {
        foreach (var secao in new[] { "Integracoes", "Keycloak", "Authentication", "ConnectionStrings", "Webhooks", "Suporte" })
        {
            foreach (var (chave, valor) in configuracao.GetSection(secao).AsEnumerable())
            {
                if (string.IsNullOrWhiteSpace(valor)) continue;
                if (secao == "ConnectionStrings")
                {
                    Adicionar(valor);
                    try { Adicionar(new NpgsqlConnectionStringBuilder(valor).Password); }
                    catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
                    {
                        // A configuração inválida já foi incluída por inteiro.
                    }
                }
                else if (ChaveSensivel().IsMatch(chave)) Adicionar(valor);
            }
        }

        foreach (var (nome, valores) in request.Headers.Concat(request.Query))
        {
            if (!ChaveSensivel().IsMatch(nome)) continue;
            foreach (var valor in valores)
            {
                Adicionar(valor);
                if (nome.Equals("Authorization", StringComparison.OrdinalIgnoreCase))
                    Adicionar(valor?.Split(' ', 2).Last());
            }
        }
        foreach (var cookie in request.Cookies) Adicionar(cookie.Value);
    }

    private void Adicionar(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return;
        var texto = valor.Trim();
        _valores.Add(texto);
        _valores.Add(Uri.EscapeDataString(texto));
        _valores.Add(JsonSerializer.Serialize(texto)[1..^1]);
    }

    internal string Limpar(string texto)
    {
        foreach (var valor in _valores.OrderByDescending(v => v.Length))
            texto = texto.Replace(valor, Omitido, StringComparison.Ordinal);
        texto = Conexao().Replace(texto, Omitido);
        texto = ChavePostgres().Replace(texto, "$1" + Omitido + ")");
        texto = ChavePrivada().Replace(texto, Omitido);
        texto = Autenticacao().Replace(texto, Omitido);
        return Atribuicao().Replace(texto, match => match.Groups["campo"].Value + Omitido);
    }

    [GeneratedRegex(@"(?i)(?:api[-_]?key|auth[-_]?key|private[-_]?key|access[-_]?key|chave(?:prote[cç][aã]o|api)?|token|secret|password|senha|authorization|cookie|credential|credencial|connectionstring)$")]
    private static partial Regex ChaveSensivel();

    [GeneratedRegex("""
        (?ix)
        \b(?:postgres(?:ql)?|mysql|mongodb(?:\+srv)?|redis|amqps?)://[^\s"'<>]+
        |
        \b(?:host|server|data\s*source|database|initial\s*catalog|user\s*id|username|uid|password|pwd)\s*=\s*
        (?:"[^"\r\n]*"|'[^'\r\n]*'|[^;\r\n"']+)
        (?:;\s*[\w ]+\s*=\s*(?:"[^"\r\n]*"|'[^'\r\n]*'|[^;\r\n"']*))+;?
        """)]
    private static partial Regex Conexao();

    [GeneratedRegex(@"(?i)(\b(?:key|chave)\s*\(\s*(?:api_?key|chave_?api|(?:access_|refresh_|webhook_)?token|senha|password|secret|connection_?string)\s*\)\s*=\s*\()[^\r\n)]*\)")]
    private static partial Regex ChavePostgres();

    [GeneratedRegex(@"(?s)-----BEGIN [A-Z ]*PRIVATE KEY-----.*?-----END [A-Z ]*PRIVATE KEY-----")]
    private static partial Regex ChavePrivada();

    [GeneratedRegex(@"(?i)\b(?:bearer|basic)\s+[^\s,;""'<>]+|\beyJ[\w-]+\.[\w-]+\.[\w-]+|https?://[^/\s@]+@")]
    private static partial Regex Autenticacao();

    [GeneratedRegex("""
        (?ix)
        (?<campo>\b(?:x[-_])?(?:api[-_]?key|auth[-_]?key|private[-_]?key|access[-_]?key|(?:access|refresh|id|webhook|api|bot|auth)[-_]?token|token|(?:client[-_]?)?secret|password|pwd|senha|authorization|cookie|set-cookie|credential|credencial|connection[-_]?string|chave[-_]?(?:api|prote[cç][aã]o))
        ["']?\s*[:=]\s*)
        (?:"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|[^\s,;&"'<>]+)
        """)]
    private static partial Regex Atribuicao();
}
