using System.Globalization;
using System.Text;
using System.Text.Json;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.WhatsApp;

public sealed record SisnetsulContagem(int Inseridos, int Atualizados, int Inativados);
public sealed record SisnetsulSincronizacao(
    DateTime RealizadoEm, SisnetsulContagem Templates, SisnetsulContagem Agentes, SisnetsulContagem Filas);
public sealed record SisnetsulVinculo(long AgenteId, string AgenteNome, long? FilaId);
public sealed record SalvarSisnetsulVinculo(long? AgenteId, long? FilaId);
public sealed record SisnetsulOperadorDto(long UsuarioId, string Nome, string Login,
    long? AgenteId, string? AgenteNome, long? FilaId);
public sealed record SisnetsulAcessoDisparoDto(bool Ativo, bool AgenteVinculado);
public sealed record SisnetsulDiretorio(
    bool Ativo, IReadOnlyList<SisnetsulAgente> Agentes, IReadOnlyList<SisnetsulFila> Filas,
    SisnetsulSincronizacao? UltimaSincronizacao);

internal static class SisnetsulCatalogoStore
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static async Task<SisnetsulSincronizacao?> UltimaAsync(
        NpgsqlConnection conn, string canal, NpgsqlTransaction? tx, CancellationToken ct)
    {
        var json = await conn.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT contagens::text FROM crm.sisnetsul_sincronizacao WHERE canal = @canal",
            new { canal }, tx, cancellationToken: ct));
        return json is null ? null : JsonSerializer.Deserialize<SisnetsulSincronizacao>(json, Json);
    }

    internal static async Task<SisnetsulContagem> TemplatesAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        string canal, IReadOnlyList<SisnetsulTemplate> templates, DateTime agora, CancellationToken ct)
    {
        const string upsert = """
            INSERT INTO crm.whatsapp_template AS atual
                (canal,nome,idioma,id_externo,categoria,status,parameter_format,cabecalho,corpo,
                 rodape,botoes,variaveis,json_original,ativo,origem,motivo_rejeicao,qualidade,sincronizado_em)
            VALUES (@Canal,@Nome,@Idioma,@IdExterno,@Categoria,@Status,@ParameterFormat,@Cabecalho,@Corpo,
                    @Rodape,@Botoes::jsonb,@Variaveis::jsonb,@JsonOriginal::jsonb,@Ativo,'api',@MotivoRejeicao,@Qualidade,@Agora)
            ON CONFLICT (canal,nome,idioma) DO UPDATE SET
                (id_externo,categoria,status,parameter_format,cabecalho,corpo,rodape,botoes,variaveis,
                 json_original,ativo,origem,motivo_rejeicao,qualidade,sincronizado_em,atualizado_em) =
                (excluded.id_externo,excluded.categoria,excluded.status,excluded.parameter_format,
                 excluded.cabecalho,excluded.corpo,excluded.rodape,excluded.botoes,excluded.variaveis,
                 excluded.json_original,excluded.ativo,excluded.origem,excluded.motivo_rejeicao,
                 excluded.qualidade,excluded.sincronizado_em,@Agora)
            WHERE (atual.id_externo,atual.categoria,atual.status,atual.parameter_format,atual.cabecalho,atual.corpo,
                   atual.rodape,atual.botoes,atual.variaveis,atual.json_original,atual.ativo,atual.origem,
                   atual.motivo_rejeicao,atual.qualidade)
                IS DISTINCT FROM
                  (excluded.id_externo,excluded.categoria,excluded.status,excluded.parameter_format,
                   excluded.cabecalho,excluded.corpo,excluded.rodape,excluded.botoes,excluded.variaveis,
                   excluded.json_original,excluded.ativo,excluded.origem,excluded.motivo_rejeicao,excluded.qualidade)
            RETURNING xmax = 0;
            """;
        var ordenados = templates.OrderBy(t => t.Modelo.Nome, StringComparer.Ordinal)
            .ThenBy(t => t.Modelo.Idioma, StringComparer.Ordinal);
        var (inseridos, atualizados) = await AplicarAsync(conn, tx, upsert, ordenados.Select(t =>
        {
            var m = t.Modelo;
            return new
            {
                m.Canal, m.Nome, m.Idioma, m.IdExterno, m.Categoria, m.Status, m.ParameterFormat,
                m.Cabecalho, m.Corpo, m.Rodape, m.Botoes, Variaveis = JsonSerializer.Serialize(m.Variaveis, Json),
                m.JsonOriginal, m.Ativo, t.MotivoRejeicao, t.Qualidade, Agora = agora,
            };
        }), ct);

        const string atualizar = """
            UPDATE crm.whatsapp_template t SET sincronizado_em = @agora
            FROM unnest(@nomes::text[], @idiomas::text[]) AS recebido(nome, idioma)
            WHERE t.canal = @canal AND t.nome = recebido.nome AND t.idioma = recebido.idioma;
            """;
        const string inativar = """
            UPDATE crm.whatsapp_template t SET ativo = false, sincronizado_em = @agora, atualizado_em = @agora
            WHERE t.canal = @canal AND t.ativo AND NOT EXISTS (
                SELECT 1 FROM unnest(@nomes::text[], @idiomas::text[]) AS recebido(nome, idioma)
                WHERE recebido.nome = t.nome AND recebido.idioma = t.idioma
            );
            """;
        var args = new { canal, agora, nomes = templates.Select(t => t.Modelo.Nome).ToArray(),
            idiomas = templates.Select(t => t.Modelo.Idioma).ToArray() };
        await conn.ExecuteAsync(new CommandDefinition(atualizar, args, tx, cancellationToken: ct));
        var inativados = await conn.ExecuteAsync(new CommandDefinition(inativar, args, tx, cancellationToken: ct));
        return new(inseridos, atualizados, inativados);
    }

    internal static Task<SisnetsulContagem> AgentesAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        IReadOnlyList<SisnetsulAgente> agentes, CancellationToken ct) =>
        AtualizarDiretorioAsync(conn, tx, """
            INSERT INTO crm.sisnetsul_agente AS atual (id_externo,nome,filas,ativo)
            VALUES (@Id,@Nome,@Filas,true)
            ON CONFLICT (id_externo) DO UPDATE SET nome = excluded.nome, filas = excluded.filas, ativo = true
            WHERE (atual.nome,atual.filas,atual.ativo) IS DISTINCT FROM (excluded.nome,excluded.filas,true)
            RETURNING xmax = 0;
            """, "UPDATE crm.sisnetsul_agente SET ativo = false WHERE ativo AND NOT (id_externo = ANY(@ids))",
            agentes, agentes.Select(a => a.Id).ToArray(), ct);

    internal static Task<SisnetsulContagem> FilasAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        IReadOnlyList<SisnetsulFila> filas, CancellationToken ct) =>
        AtualizarDiretorioAsync(conn, tx, """
            INSERT INTO crm.sisnetsul_fila AS atual (id_externo,nome,canais,padrao,ativo)
            VALUES (@Id,@Nome,@Canais,@Padrao,true)
            ON CONFLICT (id_externo) DO UPDATE SET nome = excluded.nome, canais = excluded.canais,
                padrao = excluded.padrao, ativo = true
            WHERE (atual.nome,atual.canais,atual.padrao,atual.ativo)
                IS DISTINCT FROM (excluded.nome,excluded.canais,excluded.padrao,true)
            RETURNING xmax = 0;
            """, "UPDATE crm.sisnetsul_fila SET ativo = false WHERE ativo AND NOT (id_externo = ANY(@ids))",
            filas, filas.Select(f => f.Id).ToArray(), ct);

    private static async Task<SisnetsulContagem> AtualizarDiretorioAsync<T>(NpgsqlConnection conn,
        NpgsqlTransaction tx, string upsert, string inativar, IEnumerable<T> itens, long[] ids, CancellationToken ct)
    {
        var (inseridos, atualizados) = await AplicarAsync(conn, tx, upsert, itens, ct);
        var inativados = await conn.ExecuteAsync(new CommandDefinition(inativar, new { ids }, tx, cancellationToken: ct));
        return new(inseridos, atualizados, inativados);
    }

    private static async Task<(int Inseridos, int Atualizados)> AplicarAsync<T>(NpgsqlConnection conn,
        NpgsqlTransaction tx, string sql, IEnumerable<T> itens, CancellationToken ct)
    {
        var inseridos = 0;
        var atualizados = 0;
        foreach (var item in itens)
        {
            var inserido = await conn.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition(sql, item, tx, cancellationToken: ct));
            if (inserido == true) inseridos++;
            else if (inserido == false) atualizados++;
        }
        return (inseridos, atualizados);
    }

    internal sealed record Operador(long Id, string Nome);

    internal static (IReadOnlyList<(long Operador, SisnetsulAgente Agente)> Vinculos, int Ambiguos)
        Correspondencias(IEnumerable<Operador> operadores, IEnumerable<SisnetsulAgente> agentes)
    {
        var porNome = agentes.ToLookup(a => Normalizar(a.Nome));
        var ambiguos = 0;
        var vinculos = new List<(long, SisnetsulAgente)>();
        foreach (var grupo in operadores.GroupBy(o => Normalizar(o.Nome)).Where(g => g.Key.Length > 0))
        {
            var candidatos = porNome[grupo.Key].ToArray();
            if (candidatos.Length == 0) continue;
            if (candidatos.Length != 1 || grupo.Count() != 1)
                ambiguos++;
            else
                vinculos.Add((grupo.Single().Id, candidatos[0]));
        }
        return (vinculos, ambiguos);
    }

    private static string Normalizar(string texto) => string.Concat(texto.Trim().Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToUpperInvariant();
}
