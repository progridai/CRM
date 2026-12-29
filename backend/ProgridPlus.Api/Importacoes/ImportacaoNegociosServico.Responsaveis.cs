using Dapper;
using Npgsql;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.Importacoes;

public sealed partial class ImportacaoNegociosServico
{
    private static async Task<HashSet<long>> ConsultarResetaveisAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        Vinculo[] vinculos, HashSet<long> negociosAtivos, int mes, int ano, CancellationToken ct)
    {
        var ids = vinculos.Select(v => v.NegocioId).Distinct().Where(negociosAtivos.Contains).ToArray();
        if (ids.Length == 0) return [];

        var condicoes = await conn.QueryAsync<CondicoesReinicio>(new CommandDefinition("""
            SELECT n.id AS Id,
                EXISTS (SELECT 1 FROM crm.importacao_negocio i
                    JOIN crm.importacao_operacao o ON o.id = i.importacao_operacao_id
                    WHERE i.negocio_id = n.id AND i.encerrado_por_operacao_id IS NULL AND o.resultado = 'SUCESSO'
                      AND o.ano_cobranca IS NOT NULL AND (o.ano_cobranca <> @Ano OR o.mes_cobranca <> @Mes)) AS VinculoOutroMes,
                EXISTS (SELECT 1 FROM crm.atividade a WHERE a.negocio_id = n.id AND a.deleted_at IS NULL) AS TemAtividade,
                EXISTS (SELECT 1 FROM crm.negocio_historico h
                    WHERE h.negocio_id = n.id AND h.tipo_evento <> 'importado') AS TemHistoricoExtra
            FROM crm.negocio n WHERE n.id = ANY(@Ids);
            """, new { Ids = ids, Mes = mes, Ano = ano }, tx, cancellationToken: ct));
        return condicoes.Where(c => ImportacaoRebalanceamento.PodeReiniciar(true, c.VinculoOutroMes, c.TemAtividade, c.TemHistoricoExtra))
            .Select(c => c.Id).ToHashSet();
    }

    private static async Task<PlanoRebalanceamento> RebalancearAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        ImportacaoRebalanceamento.Parametros parametros, Registro[] registros, long[] participantes,
        ILookup<long, Negocio> existentes, Dictionary<long, Cobradora> usuarios, int periodo, CancellationToken ct)
    {
        var marcadas = participantes.ToHashSet();
        var porCliente = registros.ToLookup(r => r.Cliente.Id);
        // Um cliente com origens diferentes não pode sair de uma única carteira sem fragmentar a carga.
        var moveis = porCliente.Where(g => g.First().OperadorId is long id && marcadas.Contains(id) && g.All(r => r.OperadorId == id && r.Existente?.Compartilhado != true))
            .Select(g => g.Key).ToHashSet();
        var atividades = moveis.Count == 0 ? new Dictionary<long, AtividadesCliente>() :
            (await conn.QueryAsync<AtividadesCliente>(new CommandDefinition($"""
                SELECT n.cliente_id AS ClienteId,
                    bool_or(a.ocorrido_em >= now() - interval '30 days') AS Recente,
                    bool_or(a.titulo ILIKE '%promessa%') AS Promessa
                FROM crm.negocio n JOIN crm.atividade a ON a.negocio_id = n.id AND a.deleted_at IS NULL
                WHERE n.cliente_id = ANY(@Clientes) AND n.ativo AND n.deleted_at IS NULL
                  AND {CicloCobranca.NoPeriodo("n", "@Periodo")}
                GROUP BY n.cliente_id;
                """, new { Clientes = moveis.ToArray(), Periodo = periodo }, tx, cancellationToken: ct))).ToDictionary(a => a.ClienteId);
        var clientes = registros.Where(r => r.OperadorId is long id && marcadas.Contains(id))
            .GroupBy(r => (Cliente: r.Cliente.Id, Operador: r.OperadorId!.Value)).Select(g =>
            {
                var atividade = atividades.GetValueOrDefault(g.Key.Cliente);
                return new ImportacaoRebalanceamento.Cliente(g.Key.Cliente, g.Key.Operador, g.Sum(r => r.Valor),
                    ImportacaoRebalanceamento.Prioridade(atividade is not null, atividade?.Recente == true, atividade?.Promessa == true),
                    moveis.Contains(g.Key.Cliente));
            }).ToArray();
        var plano = ImportacaoRebalanceamento.Planejar(parametros, participantes, clientes, registros.Sum(r => r.Valor));
        var idsNaCarga = registros.Where(r => r.Existente is not null).Select(r => r.Existente!.Id).ToHashSet();
        var outrosPorCliente = plano.Movimentos.ToDictionary(m => m.ClienteId, m => existentes[m.ClienteId]
            .Where(n => !n.Compartilhado && n.OperadorId == m.De && !idsNaCarga.Contains(n.Id))
            .Select(n => new AlteracaoResponsavel(n.Id, m.De, m.Para, true)).ToArray());
        var resumo = plano.Movimentos.GroupBy(m => (m.De, m.Para)).OrderBy(g => g.Key.De).ThenBy(g => g.Key.Para)
            .Select(g => new ImportacaoMovimentoDto(NomeOperador(g.Key.De, usuarios), NomeOperador(g.Key.Para, usuarios),
                g.Count(), g.Sum(m => porCliente[m.ClienteId].Count()), g.Sum(m => porCliente[m.ClienteId].Sum(r => r.Valor)),
                g.Sum(m => outrosPorCliente[m.ClienteId].Length))).ToArray();

        var destinos = plano.Movimentos.ToDictionary(m => m.ClienteId, m => m.Para);
        for (var i = 0; i < registros.Length; i++)
            if (destinos.TryGetValue(registros[i].Cliente.Id, out var destino))
                registros[i] = registros[i] with { OperadorId = destino, Origem = OrigemAtribuicao.Rebalanceamento };

        return new PlanoRebalanceamento(new ImportacaoRebalanceamentoDto(resumo.Length > 0, plano.Insuficiente, resumo),
            plano.Movimentos, outrosPorCliente.Values.SelectMany(a => a).OrderBy(a => a.Id).ToArray());
    }

    private static string NomeOperador(long? id, Dictionary<long, Cobradora> usuarios) =>
        id is long operador ? usuarios.GetValueOrDefault(operador)?.Nome ?? $"Usuário {operador}" : "Sem responsável";

    private static async Task GravarAlteracoesResponsaveisAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        AlteracaoResponsavel[] alteracoes, long usuarioId, CancellationToken ct)
    {
        if (alteracoes.Length == 0) return;

        var alterados = await conn.ExecuteAsync(new CommandDefinition("""
            WITH mudancas AS (
                SELECT * FROM unnest(@Ids::bigint[], @Anteriores::bigint[], @Novos::bigint[], @Rebalanceados::boolean[])
                    AS m(id, anterior, novo, rebalanceado)
            ), atualizados AS (
                UPDATE crm.negocio n SET operador_id = m.novo, updated_at = clock_timestamp()
                FROM mudancas m WHERE n.id = m.id AND n.ativo AND n.deleted_at IS NULL
                    AND n.operador_id IS NOT DISTINCT FROM m.anterior AND n.operador_id IS DISTINCT FROM m.novo
                RETURNING n.id, m.anterior, m.novo, m.rebalanceado
            )
            INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em)
            SELECT m.id, @UsuarioId, 'operador_alterado',
                'Responsável alterado de ' || COALESCE(NULLIF(BTRIM(u1.nome), ''), NULLIF(BTRIM(u1.username), ''),
                    'Usuário ' || m.anterior::text, 'Sem responsável') || ' para ' ||
                COALESCE(NULLIF(BTRIM(u2.nome), ''), NULLIF(BTRIM(u2.username), ''), 'Usuário ' || m.novo::text) ||
                CASE WHEN m.rebalanceado THEN ' no rebalanceamento da importação.' ELSE ' na limpeza da carga do mês.' END,
                clock_timestamp()
            FROM atualizados m
            LEFT JOIN seguranca.usuario u1 ON u1.id = m.anterior
            LEFT JOIN seguranca.usuario u2 ON u2.id = m.novo;
            """, new
            {
                Ids = alteracoes.Select(a => a.Id).ToArray(), Anteriores = alteracoes.Select(a => a.Anterior).ToArray(),
                Novos = alteracoes.Select(a => a.Novo).ToArray(), Rebalanceados = alteracoes.Select(a => a.Rebalanceado).ToArray(), UsuarioId = usuarioId,
            }, tx, cancellationToken: ct));
        if (alterados != alteracoes.Length)
            throw new InvalidOperationException("A análise mudou. Revise o arquivo e a distribuição antes de confirmar.");
    }

    private sealed record CondicoesReinicio(long Id, bool VinculoOutroMes, bool TemAtividade, bool TemHistoricoExtra);
    private sealed record AtividadesCliente(long ClienteId, bool Recente, bool Promessa);
    private sealed record AlteracaoResponsavel(long Id, long? Anterior, long Novo, bool Rebalanceado);
    private sealed record PlanoRebalanceamento(ImportacaoRebalanceamentoDto Resumo,
        ImportacaoRebalanceamento.Movimento[] Movimentos, AlteracaoResponsavel[] OutrosNegocios);
}
