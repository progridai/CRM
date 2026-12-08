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

    internal static string? CampoPadrao(
        string nome, string formato, string chave, string? texto = null, string? exemplo = null, string? salvo = null)
    {
        if (formato == "NAMED")
            return chave switch
            {
                "nome_cliente" => NomeCliente,
                "nome_assessor" or "nome_usuario" or "nome_operador" => NomeOperador,
                "nome_seguro" or "estipulante" or "nome_estipulante" or "seguro" => Seguro,
                "data_vencimento" or "parcela" or "competencia" => Parcela,
                _ => salvo,
            };

        if (formato != "POSITIONAL")
            return salvo;

        if (nome == "inadimplentes_aviso_parcela")
        {
            if (chave == "2") return Parcela;
            if (chave == "3") return Seguro;
        }

        var pistas = Marcadores().Matches(texto ?? string.Empty)
            .Where(match => match.Groups[1].Value == chave)
            .Select(match => ContextoDoMarcador().Match(texto![..match.Index]))
            .Where(match => match.Success)
            .Select(match => match.Groups.Cast<Group>().Skip(1).First(grupo => grupo.Success).Name)
            .Distinct()
            .ToArray();

        if (pistas.Length > 1 || pistas is ["manual"])
            return null;
        if (pistas.Length == 1)
            return pistas[0];
        if (exemplo is not null && ExemploCompetencia().IsMatch(exemplo.Trim()))
            return Parcela;
        return salvo ?? (chave == "1" ? NomeCliente : null);
    }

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

            if (variavel.Fonte == NomeOperador)
                throw new ArgumentException("O nome de quem envia vem da sessão autenticada e não pode ser alterado.");

            var texto = valor.Trim();
            var limite = (variavel.Fonte ?? variavel.CampoPadrao) switch
            {
                Parcela or WhatsAppDePara.Competencia or WhatsAppDePara.TodasCompetencias => WhatsAppDadosCobranca.LimiteParcela,
                Seguro => 150,
                _ => 1024,
            };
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
        var variaveis = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var variavel in template.Variaveis)
        {
            variaveis[variavel.Chave] = sobrescritas.TryGetValue(variavel.Chave, out var valor)
                ? valor
                : (variavel.Fonte ?? variavel.CampoPadrao) switch
                {
                    NomeCliente => dados.Nome,
                    NomeOperador => dados.UsuarioNome,
                    Parcela => dados.Parcela,
                    Seguro => dados.Seguro,
                    WhatsAppDePara.Competencia => dados.Competencia,
                    WhatsAppDePara.TodasCompetencias => dados.TodasCompetencias,
                    WhatsAppDePara.ValorParcela => dados.ValorParcela,
                    WhatsAppDePara.ValorTotal => dados.ValorTotal,
                    WhatsAppDePara.DataVencimento => dados.DataVencimento,
                    WhatsAppDePara.Referencia => dados.Referencia,
                    WhatsAppDePara.Responsavel => dados.Responsavel,
                    WhatsAppDePara.TextoFixo => variavel.TextoFixo ?? string.Empty,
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

    [GeneratedRegex(
        @"\b(?:(?<manual>(?:valor|código|número)\s+(?:d[ao]s?\s+)?(?:parcela[s]?(?:\s+de)?|seguro|estipulante))|"
        + @"(?<nome_operador>sou|meu nome é|(?:nome d[oa] )?(?:assessor[a]?|operador[a]?|atendente))|"
        + @"(?<nome_cliente>olá|oi|prezad[oa]|car[oa]|sr[a]?|nome do cliente|cliente)|"
        + @"(?<parcela>parcela[s]?(?:\s+de)?|competência[s]?|vencimento(?: em)?)|"
        + @"(?<seguro>seguro|estipulante|seguradora))[\s*_:,.-]*\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ContextoDoMarcador();

    [GeneratedRegex(@"\A(?:0[1-9]|1[0-2])/[0-9]{4}\z")]
    private static partial Regex ExemploCompetencia();

    [GeneratedRegex(@"\{\{\s*([a-zA-Z0-9_]+)\s*\}\}")]
    internal static partial Regex Marcadores();
}

internal sealed record WhatsAppTemplateDados(
    string Nome, string UsuarioNome, string Parcela, string Seguro,
    string Competencia = "", string TodasCompetencias = "", string ValorParcela = "", string ValorTotal = "",
    string DataVencimento = "", string Referencia = "", string Responsavel = "");
