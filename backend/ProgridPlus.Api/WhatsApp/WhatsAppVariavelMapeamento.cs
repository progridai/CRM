using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ProgridPlus.Api.WhatsApp;

internal sealed class WhatsAppVariavelMapeamento
{
    public string Canal { get; init; } = "";
    public string Nome { get; init; } = "";
    public string Idioma { get; init; } = "";
    public string Chave { get; init; } = "";
    public string VersaoModelo { get; init; } = "";
    public string Fonte { get; init; } = "";
    public string? TextoFixo { get; init; }
    public long ConfirmadoPor { get; init; }
    public DateTime ConfirmadoEm { get; init; }
    public DateTime CriadoEm { get; init; }
    public DateTime AtualizadoEm { get; init; }

    internal static void Configurar(ModelBuilder modelBuilder)
    {
        var b = modelBuilder.Entity<WhatsAppVariavelMapeamento>();
        b.ToTable("whatsapp_template_variavel_mapeamento", "crm");
        b.HasKey(x => new { x.Canal, x.Nome, x.Idioma, x.Chave });
        b.Property(x => x.Canal).HasColumnName("canal").HasMaxLength(30);
        b.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(160);
        b.Property(x => x.Idioma).HasColumnName("idioma").HasMaxLength(20);
        b.Property(x => x.Chave).HasColumnName("chave");
        b.Property(x => x.VersaoModelo).HasColumnName("versao_modelo").HasMaxLength(64);
        b.Property(x => x.Fonte).HasColumnName("fonte").HasMaxLength(32);
        b.Property(x => x.TextoFixo).HasColumnName("texto_fixo").HasMaxLength(1024);
        b.Property(x => x.ConfirmadoPor).HasColumnName("confirmado_por");
        b.Property(x => x.ConfirmadoEm).HasColumnName("confirmado_em");
        b.Property(x => x.CriadoEm).HasColumnName("criado_em");
        b.Property(x => x.AtualizadoEm).HasColumnName("atualizado_em");
    }
}

internal static class WhatsAppDePara
{
    internal const string Competencia = "competencia";
    internal const string TodasCompetencias = "todas_competencias";
    internal const string ValorParcela = "valor_parcela";
    internal const string ValorTotal = "valor_total";
    internal const string DataVencimento = "data_vencimento";
    internal const string Referencia = "referencia";
    internal const string Responsavel = "responsavel";
    internal const string TextoFixo = "texto_fixo";
    internal const string Manual = "manual";

    private static readonly HashSet<string> Fontes = new(StringComparer.Ordinal)
    {
        WhatsAppTemplateMensagem.NomeCliente, WhatsAppTemplateMensagem.NomeOperador, WhatsAppTemplateMensagem.Seguro,
        Competencia, TodasCompetencias, ValorParcela, ValorTotal, DataVencimento, Referencia, Responsavel, TextoFixo, Manual,
    };

    internal static string Versao(WhatsAppTemplateDto template)
    {
        var json = JsonSerializer.Serialize(new
        {
            template.ParameterFormat, template.Cabecalho, template.Corpo, template.Rodape,
            Variaveis = template.Variaveis.Select(v => new { v.Componente, v.Chave })
                .OrderBy(v => v.Componente, StringComparer.Ordinal).ThenBy(v => v.Chave, StringComparer.Ordinal),
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    internal static string? Sugerir(WhatsAppTemplateDto template, WhatsAppTemplateVariavelDto variavel)
    {
        if (template.ParameterFormat == "NAMED")
        {
            if (variavel.Chave is "nome_apresentacao" or "apresentacao")
                return WhatsAppTemplateMensagem.NomeOperador;
            if (variavel.Chave == "data_vencimento") return DataVencimento;
            if (variavel.Chave == "competencia") return Competencia;
        }

        return variavel.CampoPadrao switch
        {
            WhatsAppTemplateMensagem.Parcela => TodasCompetencias,
            WhatsAppTemplateMensagem.NomeCliente or WhatsAppTemplateMensagem.NomeOperador or WhatsAppTemplateMensagem.Seguro => variavel.CampoPadrao,
            _ => null,
        };
    }

    internal static WhatsAppTemplateDeParaDto Descrever(WhatsAppTemplateDto template, IEnumerable<WhatsAppVariavelMapeamento> configs)
    {
        var versao = Versao(template);
        var porChave = configs.Where(config => config.VersaoModelo == versao)
            .ToDictionary(config => config.Chave, StringComparer.Ordinal);
        var itens = template.Variaveis.GroupBy(v => v.Chave, StringComparer.Ordinal).Select(grupo =>
        {
            var sugestoes = grupo.Select(v => Sugerir(template, v)).Where(v => v is not null).Distinct().ToArray();
            var salvo = porChave.GetValueOrDefault(grupo.Key);
            return new WhatsAppVariavelDeParaDto(grupo.Key, grupo.Select(v => v.Componente).Distinct().ToArray(),
                grupo.Select(v => v.Exemplo).FirstOrDefault(e => !string.IsNullOrWhiteSpace(e)),
                sugestoes.Length == 1 ? sugestoes[0] : null,
                salvo is null ? null : new(salvo.Fonte, salvo.TextoFixo, salvo.ConfirmadoPor, salvo.ConfirmadoEm));
        }).ToArray();

        var status = itens.All(v => v.Configuracao is not null) ? "confirmado"
            : itens.All(v => v.Configuracao is null && v.Sugestao is not null) ? "sugerido" : "incompleto";
        return new(template, versao, status, itens);
    }

    internal static WhatsAppTemplateDto Aplicar(WhatsAppTemplateDeParaDto dePara)
    {
        var porChave = dePara.Variaveis.ToDictionary(v => v.Chave, StringComparer.Ordinal);
        return dePara.Template with
        {
            BloqueioMassa = dePara.Variaveis.Any(v => v.Configuracao is null)
                ? "Confirme as variáveis deste modelo antes de usar no envio em massa."
                : dePara.Variaveis.Any(v => v.Configuracao?.Fonte == Manual)
                    ? "Este modelo exige preenchimento manual e só pode ser usado no envio rápido." : null,
            Variaveis = dePara.Template.Variaveis.Select(v =>
            {
                var item = porChave[v.Chave];
                return v with
                {
                    Fonte = item.Configuracao?.Fonte ?? item.Sugestao ?? Manual,
                    Confirmada = item.Configuracao is not null,
                    TextoFixo = item.Configuracao?.TextoFixo,
                };
            }).ToArray(),
        };
    }

    internal static IReadOnlyList<WhatsAppSalvarVariavelDto> Validar(
        WhatsAppTemplateDeParaDto dePara, WhatsAppSalvarDeParaRequest pedido)
    {
        if (pedido.Versao != dePara.Versao)
            throw new ArgumentException("O modelo mudou. Recarregue a página e confira o texto antes de salvar.");

        var entradas = pedido.ConfirmarSugestoes
            ? dePara.Variaveis.Where(item => item.Configuracao is null && item.Sugestao is not null)
                .Select(item => new WhatsAppSalvarVariavelDto(item.Chave, item.Sugestao!, null)).ToArray()
            : pedido.Variaveis ?? [];

        if (entradas.Count == 0 && dePara.Variaveis.Count > 0)
            throw new ArgumentException("Selecione ao menos uma origem para salvar.");

        var chaves = dePara.Variaveis.Select(v => v.Chave).ToHashSet(StringComparer.Ordinal);
        return entradas.Select(item =>
        {
            if (item is null || item.Chave is null || !chaves.Remove(item.Chave))
                throw new ArgumentException("Há uma variável repetida ou que não pertence ao modelo.");
            if (item.Fonte is null || !Fontes.Contains(item.Fonte))
                throw new ArgumentException($"Selecione uma origem válida para {{ {item.Chave} }}.");
            var texto = item.TextoFixo?.Trim();
            if (item.Fonte == TextoFixo && (string.IsNullOrEmpty(texto) || texto.Length > 1024 || texto.Contains('\0')))
                throw new ArgumentException("Informe um texto fixo de 1 a 1024 caracteres.");
            return item with { TextoFixo = item.Fonte == TextoFixo ? texto : null };
        }).ToArray();
    }
}
