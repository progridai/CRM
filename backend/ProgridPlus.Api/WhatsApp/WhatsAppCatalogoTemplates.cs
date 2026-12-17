using System.Text;
using System.Text.Json;
using Dapper;
using Microsoft.VisualBasic.FileIO;
using Npgsql;

namespace ProgridPlus.Api.WhatsApp;

internal static class WhatsAppCatalogoTemplates
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string Consulta = """
        SELECT public_id AS PublicId, nome AS Nome, canal AS Canal, idioma AS Idioma,
               categoria AS Categoria, status AS Status, parameter_format AS ParameterFormat,
               cabecalho AS Cabecalho, corpo AS Corpo, rodape AS Rodape,
               variaveis::text AS Variaveis, ativo AS Ativo, origem AS Origem
        FROM crm.whatsapp_template
        """;

    internal static async Task<IReadOnlyList<WhatsAppTemplateDto>> ListarAsync(
        NpgsqlConnection connection, WhatsAppConfiguracaoInterna config, CancellationToken ct)
    {
        var rows = await connection.QueryAsync<TemplateRow>(new CommandDefinition(Consulta + """

            WHERE canal = @Canal AND ((ativo AND status = 'APPROVED' AND origem <> 'config')
               OR (nome = @TemplatePadrao AND idioma = @TemplateLanguage))
            ORDER BY ordem, nome, idioma;
            """, config, cancellationToken: ct));

        var resultado = new List<WhatsAppTemplateDto>();
        var temPadrao = false;
        foreach (var row in rows)
        {
            var padrao = EhPadrao(row, config);
            temPadrao |= padrao;
            if (row.Disponivel)
                resultado.Add(ParaDto(row, config, padrao));
        }
        if (!temPadrao && !config.CanalSincronizado)
            resultado.Insert(0, WhatsAppTemplateMensagem.DaConfiguracao(config));
        return resultado.OrderByDescending(template => template.Padrao).ToList();
    }

    internal static async Task<IReadOnlyList<WhatsAppTemplateDto>> ListarParaDeParaAsync(
        NpgsqlConnection connection, WhatsAppConfiguracaoInterna config, CancellationToken ct)
    {
        var rows = (await connection.QueryAsync<TemplateRow>(new CommandDefinition(Consulta + """

            WHERE canal = @Canal AND (origem <> 'config' OR (nome = @TemplatePadrao AND idioma = @TemplateLanguage))
            ORDER BY nome, idioma;
            """, config, cancellationToken: ct))).AsList();
        var templates = rows.Select(row => ParaDto(row, config, EhPadrao(row, config))).ToList();
        if (!config.CanalSincronizado && !templates.Any(template => template.Padrao))
            templates.Insert(0, WhatsAppTemplateMensagem.DaConfiguracao(config));
        return templates;
    }

    internal static async Task<WhatsAppTemplateDto> ResolverAsync(
        NpgsqlConnection connection, WhatsAppConfiguracaoInterna config, Guid? templateId, CancellationToken ct)
    {
        var filtro = templateId.HasValue
            ? "WHERE public_id = @TemplateId"
            : "WHERE canal = @Canal AND nome = @TemplatePadrao AND idioma = @TemplateLanguage";
        var row = await connection.QuerySingleOrDefaultAsync<TemplateRow>(new CommandDefinition(
            Consulta + "\n" + filtro,
            new { TemplateId = templateId, config.Canal, config.TemplatePadrao, config.TemplateLanguage },
            cancellationToken: ct));

        if (row is null)
            return templateId.HasValue || config.CanalSincronizado
                ? throw new ArgumentException("O modelo de WhatsApp selecionado não foi encontrado ou saiu do catálogo.")
                : WhatsAppTemplateMensagem.DaConfiguracao(config);

        ValidarDisponibilidade(config.Canal, row.Canal, row.Disponivel);
        var padrao = EhPadrao(row, config);
        if (row.Origem == "config" && !padrao)
            throw new ArgumentException("O modelo de WhatsApp selecionado não está mais disponível.");
        return ParaDto(row, config, padrao);
    }

    internal static void ValidarDisponibilidade(string canalConfigurado, string canalTemplate, bool disponivel)
    {
        if (!string.Equals(canalConfigurado, canalTemplate, StringComparison.Ordinal))
            throw new ArgumentException("O modelo selecionado pertence a outro canal de WhatsApp.");
        if (!disponivel)
            throw new ArgumentException("O modelo selecionado está inativo ou não foi aprovado.");
    }

    internal static async Task<WhatsAppImportacaoTemplatesDto> ImportarAsync(
        NpgsqlConnection connection, Stream arquivo, string canalConfigurado, CancellationToken ct)
    {
        (IReadOnlyList<WhatsAppTemplateImportado> templates, int ignorados) importacao;
        try
        {
            importacao = WhatsAppTemplateCsv.Ler(arquivo);
        }
        catch (Exception ex) when (ex is DecoderFallbackException or MalformedLineException)
        {
            throw new ArgumentException("Não foi possível ler o CSV. Use um arquivo UTF-8 separado por vírgulas.");
        }

        var templates = importacao.templates.Where(template => template.Canal == canalConfigurado).ToArray();
        var ignorados = importacao.ignorados + (importacao.templates.Count - templates.Length);
        if (templates.Length == 0)
            return new(0, 0, ignorados, $"O CSV não contém modelos válidos do canal configurado ({canalConfigurado}).");

        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        const string inserir = """
            INSERT INTO crm.whatsapp_template
                (canal, nome, id_externo, idioma, categoria, status, parameter_format, cabecalho, corpo,
                 rodape, botoes, variaveis, json_original, ativo, origem, ordem)
            VALUES
                (@Canal, @Nome, @IdExterno, @Idioma, @Categoria, @Status, @ParameterFormat, @Cabecalho, @Corpo,
                 @Rodape, CAST(@Botoes AS jsonb), CAST(@Variaveis AS jsonb), CAST(@JsonOriginal AS jsonb), @Ativo, 'csv', @Ordem)
            ON CONFLICT (canal, nome, idioma) DO NOTHING;
            """;
        const string atualizar = """
            UPDATE crm.whatsapp_template
            SET (id_externo, categoria, status, parameter_format, cabecalho, corpo, rodape, botoes, variaveis,
                 json_original, ativo, origem, ordem) =
                (@IdExterno, @Categoria, @Status, @ParameterFormat, @Cabecalho, @Corpo, @Rodape,
                 CAST(@Botoes AS jsonb), CAST(@Variaveis AS jsonb), CAST(@JsonOriginal AS jsonb), @Ativo, 'csv', @Ordem),
                atualizado_em = now()
            WHERE canal = @Canal AND nome = @Nome AND idioma = @Idioma
              AND (id_externo, categoria, status, parameter_format, cabecalho, corpo, rodape, botoes, variaveis,
                   json_original, ativo, origem, ordem)
                  IS DISTINCT FROM
                  (@IdExterno, @Categoria, @Status, @ParameterFormat, @Cabecalho, @Corpo, @Rodape,
                   CAST(@Botoes AS jsonb), CAST(@Variaveis AS jsonb), CAST(@JsonOriginal AS jsonb), @Ativo, 'csv', @Ordem);
            """;

        var inseridos = 0;
        var atualizados = 0;
        foreach (var template in templates.OrderBy(t => t.Nome, StringComparer.Ordinal)
                     .ThenBy(t => t.Idioma, StringComparer.Ordinal))
        {
            var parametros = new
            {
                template.Canal, template.Nome, template.IdExterno, template.Idioma, template.Categoria,
                template.Status, template.ParameterFormat, template.Cabecalho, template.Corpo, template.Rodape,
                template.Botoes, Variaveis = JsonSerializer.Serialize(template.Variaveis, Json), template.JsonOriginal,
                template.Ativo, template.Ordem,
            };

            if (await connection.ExecuteAsync(new CommandDefinition(inserir, parametros, transaction, cancellationToken: ct)) == 1)
                inseridos++;
            else if (await connection.ExecuteAsync(new CommandDefinition(atualizar, parametros, transaction, cancellationToken: ct)) == 1)
                atualizados++;
            else
                ignorados++;
        }

        await transaction.CommitAsync(ct);
        return new(inseridos, atualizados, ignorados);
    }

    private static bool EhPadrao(TemplateRow row, WhatsAppConfiguracaoInterna config) =>
        row.Canal == config.Canal && row.Nome == config.TemplatePadrao && row.Idioma == config.TemplateLanguage;

    private static WhatsAppTemplateDto ParaDto(TemplateRow row, WhatsAppConfiguracaoInterna config, bool padrao) =>
        row.Origem == "config"
            ? WhatsAppTemplateMensagem.DaConfiguracao(config, row.PublicId)
            : new(row.PublicId, row.Nome, row.Canal, row.Idioma, row.Categoria, row.ParameterFormat, row.Cabecalho,
                row.Corpo, row.Rodape, ResolverVariaveis(row.Nome, row.ParameterFormat, row.Cabecalho, row.Corpo, row.Variaveis),
                padrao);

    internal static IReadOnlyList<WhatsAppTemplateVariavelDto> ResolverVariaveis(
        string nome, string formato, string? cabecalho, string corpo, string json) =>
        (JsonSerializer.Deserialize<List<WhatsAppTemplateVariavelDto>>(json, Json) ?? [])
        .Select(item => item with
        {
            CampoPadrao = WhatsAppTemplateMensagem.CampoPadrao(nome, formato, item.Chave,
                item.Componente == "header" ? cabecalho : corpo, item.Exemplo, item.CampoPadrao),
        }).ToArray();

    private sealed record TemplateRow(Guid PublicId, string Nome, string Canal, string Idioma, string? Categoria,
        string Status, string ParameterFormat, string? Cabecalho, string Corpo, string? Rodape, string Variaveis,
        bool Ativo, string Origem)
    {
        public bool Disponivel => Ativo && Status == "APPROVED";
    }
}
