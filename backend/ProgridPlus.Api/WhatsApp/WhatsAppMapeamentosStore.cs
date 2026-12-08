using Dapper;
using Npgsql;

namespace ProgridPlus.Api.WhatsApp;

internal static class WhatsAppMapeamentosStore
{
    private const string Consulta = """
        SELECT canal, nome, idioma, chave, versao_modelo AS VersaoModelo, fonte, texto_fixo AS TextoFixo,
               confirmado_por AS ConfirmadoPor, confirmado_em AS ConfirmadoEm,
               criado_em AS CriadoEm, atualizado_em AS AtualizadoEm
        FROM crm.whatsapp_template_variavel_mapeamento
        WHERE canal = @Canal
        """;

    internal static async Task<IReadOnlyList<WhatsAppTemplateDeParaDto>> DescreverAsync(
        NpgsqlConnection connection, string canal, IReadOnlyList<WhatsAppTemplateDto> templates, CancellationToken ct)
    {
        var rows = await connection.QueryAsync<WhatsAppVariavelMapeamento>(new CommandDefinition(
            Consulta, new { Canal = canal }, cancellationToken: ct));
        var porModelo = rows.ToLookup(row => (row.Nome, row.Idioma));
        return templates.Select(t => WhatsAppDePara.Descrever(t, porModelo[(t.Nome, t.Idioma)])).ToArray();
    }

    internal static async Task<WhatsAppTemplateDeParaDto> DescreverAsync(
        NpgsqlConnection connection, WhatsAppTemplateDto template, CancellationToken ct)
    {
        var rows = await connection.QueryAsync<WhatsAppVariavelMapeamento>(new CommandDefinition(
            Consulta + "\nAND nome = @Nome AND idioma = @Idioma;", new { template.Canal, template.Nome, template.Idioma },
            cancellationToken: ct));
        return WhatsAppDePara.Descrever(template, rows);
    }

    internal static async Task SalvarAsync(
        NpgsqlConnection connection, WhatsAppTemplateDeParaDto dePara, WhatsAppSalvarDeParaRequest pedido,
        long usuarioId, CancellationToken ct)
    {
        var entradas = WhatsAppDePara.Validar(dePara, pedido);
        const string sql = """
            INSERT INTO crm.whatsapp_template_variavel_mapeamento
                (canal, nome, idioma, chave, versao_modelo, fonte, texto_fixo, confirmado_por, confirmado_em, criado_em, atualizado_em)
            VALUES (@Canal, @Nome, @Idioma, @Chave, @Versao, @Fonte, @TextoFixo, @UsuarioId, now(), now(), now())
            ON CONFLICT (canal, nome, idioma, chave) DO UPDATE
            SET versao_modelo = excluded.versao_modelo, fonte = excluded.fonte, texto_fixo = excluded.texto_fixo,
                confirmado_por = excluded.confirmado_por, confirmado_em = now(), atualizado_em = now()
            """;

        await using var tx = await connection.BeginTransactionAsync(ct);
        var template = dePara.Template;
        foreach (var item in entradas.OrderBy(item => item.Chave, StringComparer.Ordinal))
        {
            await connection.ExecuteAsync(new CommandDefinition(
                sql, new { template.Canal, template.Nome, template.Idioma, dePara.Versao, item.Chave, item.Fonte, item.TextoFixo, UsuarioId = usuarioId },
                transaction: tx, cancellationToken: ct));
        }
        await tx.CommitAsync(ct);
    }
}
