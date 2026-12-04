using System.Text.RegularExpressions;

namespace ProgridPlus.Api.WhatsApp;

internal static partial class WhatsAppTemplateMensagem
{
    internal const string NomeCliente = "nome_cliente";
    internal const string NomeOperador = "nome_operador";
    internal const string Parcela = "parcela";
    internal const string Seguro = "seguro";

    internal static WhatsAppTemplateDto DaConfiguracao(WhatsAppConfiguracaoInterna config, Guid? publicId = null) =>
        new(publicId, config.TemplatePadrao, config.Canal, config.TemplateLanguage, null, "POSITIONAL",
            null, config.MensagemTemplate, null,
            [new("1", "body", null, NomeCliente), new("2", "body", null, Parcela), new("3", "body", null, Seguro)],
            true);

    internal static string? CampoPadrao(string nome, string formato, string chave) => (formato, chave) switch
    {
        ("POSITIONAL", "1") => NomeCliente,
        ("POSITIONAL", "2") when nome == "inadimplentes_aviso_parcela" => Parcela,
        ("POSITIONAL", "3") when nome == "inadimplentes_aviso_parcela" => Seguro,
        ("NAMED", "nome_cliente") => NomeCliente,
        ("NAMED", "nome_assessor" or "nome_usuario") => NomeOperador,
        ("NAMED", "nome_seguro" or "estipulante" or "nome_estipulante") => Seguro,
        ("NAMED", "data_vencimento") => Parcela,
        _ => null,
    };

    internal static Dictionary<string, string> ValidarSobrescritas(
        WhatsAppTemplateDto template, IReadOnlyDictionary<string, string?>? sobrescritas)
    {
        var resultado = new Dictionary<string, string>(StringComparer.Ordinal);
        if (sobrescritas is null)
            return resultado;

        var conhecidas = template.Variaveis.DistinctBy(item => item.Chave).ToDictionary(item => item.Chave);
        foreach (var (chave, valor) in sobrescritas)
        {
            if (!conhecidas.TryGetValue(chave, out var variavel))
                throw new ArgumentException("O pedido contém uma variável que não pertence ao modelo selecionado.");
            if (string.IsNullOrWhiteSpace(valor))
                continue;

            var texto = valor.Trim();
            var limite = variavel.CampoPadrao switch { Parcela => 7, Seguro => 150, _ => 1024 };
            if (texto.Length > limite || texto.Contains('\0'))
                throw new ArgumentException($"A variável «{chave}» deve ter até {limite} caracteres válidos.");
            resultado.Add(chave, texto);
        }

        return resultado;
    }

    internal static (string Mensagem, IReadOnlyDictionary<string, string> Variaveis) Montar(
        WhatsAppTemplateDto template,
        WhatsAppTemplateDados dados,
        IReadOnlyDictionary<string, string> sobrescritas)
    {
        var parcela = dados.Parcela ?? FormattableString.Invariant($"{dados.CompetenciaMes:00}/{dados.CompetenciaAno:0000}");
        var seguro = dados.Seguro ?? (string.IsNullOrWhiteSpace(dados.Origem) ? dados.SeguroPadrao : dados.Origem.Trim());
        var variaveis = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var variavel in template.Variaveis)
        {
            variaveis[variavel.Chave] = sobrescritas.TryGetValue(variavel.Chave, out var valor)
                ? valor
                : variavel.CampoPadrao switch
                {
                    NomeCliente => dados.Nome,
                    NomeOperador => dados.UsuarioNome,
                    Parcela => parcela,
                    Seguro => seguro,
                    _ => string.Empty,
                };
        }

        string Renderizar(string texto) => Marcadores().Replace(texto, match =>
        {
            var chave = match.Groups[1].Value;
            if (template.Padrao && template.ParameterFormat == "POSITIONAL" &&
                chave.Equals("nome", StringComparison.OrdinalIgnoreCase))
                chave = "1";

            return variaveis.TryGetValue(chave, out var valor) && !string.IsNullOrWhiteSpace(valor)
                ? valor
                : match.Value;
        });

        var mensagem = template.Cabecalho is null
            ? Renderizar(template.Corpo)
            : $"{Renderizar(template.Cabecalho)}\n\n{Renderizar(template.Corpo)}";
        return (mensagem, variaveis);
    }

    internal static void ExigirVariaveisPreenchidas(IReadOnlyCollection<string> pendentes)
    {
        if (pendentes.Count > 0)
            throw new ArgumentException($"Preencha as variáveis do modelo para todos os destinatários: {string.Join(", ", pendentes)}.");
    }

    [GeneratedRegex(@"\{\{\s*([a-zA-Z0-9_]+)\s*\}\}")]
    internal static partial Regex Marcadores();
}

internal sealed record WhatsAppTemplateDados(
    string Nome,
    string UsuarioNome,
    short CompetenciaMes,
    short CompetenciaAno,
    string? Origem,
    string SeguroPadrao,
    string? Parcela = null,
    string? Seguro = null);
