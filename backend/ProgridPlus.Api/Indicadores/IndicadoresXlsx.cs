using ProgridPlus.Api.Planilhas;

namespace ProgridPlus.Api.Indicadores;

internal static class IndicadoresXlsx
{
    private static readonly string[] ColunasCarteira =
        ["Carteira importada ou criada", "Valor de negócios quitados", "Saldo em aberto", "Encerrado sem pagamento",
            "% de recuperação", "Meta em R$", "% da meta", "Ticket médio", "Negócios na carteira", "Negócios quitados",
            "Negócios com etiqueta Boleto enviado"];

    internal static byte[] Gerar(string aba, RelatorioIndicadores relatorio, IndicadoresFiltro filtro)
    {
        var nome = aba switch
        {
            "visao-geral" => "Visão geral",
            "estipulantes" => "Estipulantes e apólices",
            "diario" => "Quitações por dia",
            "produtividade" => "Produtividade",
            _ => "Negócios por etiqueta",
        };
        return PlanilhaXlsx.Gerar(nome, Linhas(aba, nome, relatorio, filtro));
    }

    private static IEnumerable<object?[]> Linhas(string aba, string nome, RelatorioIndicadores r, IndicadoresFiltro filtro)
    {
        yield return [nome];
        yield return ["Mês de Cobrança", r.MesCobranca is { Length: 7 } mes ? $"{mes[5..]}/{mes[..4]}" : "Todos"];
        yield return ["Data inicial", r.Inicio, "Data de corte", r.Corte, "Meta global (%)", r.MetaPercentual];
        if (filtro.Estipulante is { Length: > 0 })
            yield return ["Estipulante", NomeFiltro(r.Opcoes.Estipulantes, filtro.Estipulante)];
        if (filtro.Apolice is { Length: > 0 })
            yield return ["Apólice/grupo", NomeFiltro(r.Opcoes.Apolices, filtro.Apolice)];
        if (filtro.Cobrador is { } cobrador)
            yield return ["Cobrador", NomeFiltro(r.Opcoes.Cobradores, cobrador.ToString())];
        if (filtro.Etiqueta is { Length: > 0 })
            yield return ["Etiqueta atual", filtro.Etiqueta == "sem-etiqueta" ? "Sem etiqueta" : NomeFiltro(r.Opcoes.Etiquetas, filtro.Etiqueta)];
        if (filtro.Competencia is { } competencia)
            yield return ["Competência", Competencia(competencia)];
        yield return [];

        if (aba is "visao-geral" or "estipulantes")
        {
            yield return ["Estipulante", "Apólice/grupo", .. ColunasCarteira, "% da carteira",
                "Primeiro prazo de cobrança", "Último prazo de cobrança", "Itens sem prazo de cobrança",
                "Origem da meta", "Prazo da meta", "Dias até o prazo da meta"];
            foreach (var grupo in r.Grupos)
            {
                yield return LinhaGrupo(grupo.Nome, null, grupo);
                if (aba == "estipulantes")
                    foreach (var apolice in grupo.Apolices.Where(a => grupo.Apolices.Count > 1 || a.Chave != grupo.Chave))
                        yield return LinhaGrupo(grupo.Nome, apolice.Chave == grupo.Chave ? "Sem número de apólice" : apolice.Nome, apolice);
            }
            yield return LinhaGrupo("Total", null, new GrupoIndicadores("", "", r.Totais, r.Totais.Carteira == 0 ? null : 100, []));
        }
        if (aba == "visao-geral")
        {
            yield return [];
            yield return ["Tentativas de contato", r.Contatos.Total, "Estipulantes com tentativas", r.EstipulantesAtendidos,
                "Cobradores com tentativas", r.Cobradores];
            yield return [];
        }
        if (aba is "diario" or "visao-geral")
        {
            yield return ["Dia", "Carteira recebida", "Valor de negócios quitados", "Tentativas de contato", "Negócios quitados"];
            foreach (var dia in r.Dias)
                yield return [dia.Data, dia.Carteira, dia.Recuperado, dia.Contatos, dia.Quitados];
            yield return ["Total", r.TotaisDiarios.Carteira, r.TotaisDiarios.Recuperado,
                r.TotaisDiarios.Contatos, r.TotaisDiarios.Quitados];
        }
        if (aba == "produtividade")
        {
            yield return ["Cobrador (responsável da carteira / autor das tentativas)", .. ColunasCarteira,
                "Ligações", "WhatsApp", "SMS", "Tentativas de contato"];
            foreach (var p in r.Produtividade)
                yield return [p.Cobrador, .. ValoresCarteira(p.Totais), .. ValoresContatos(p.Contatos)];
            yield return ["Total", .. ValoresCarteira(r.Totais), .. ValoresContatos(r.Contatos)];
        }
        if (aba == "etiquetas")
        {
            yield return ["Cliente", "Referência", "Etapa atual", "Responsável", "Estipulante", "Apólice/grupo",
                "Competência", "Valor", "Etiqueta atual", "Entrada no CRM"];
            foreach (var n in r.Negocios)
                yield return [n.NomeCliente, n.Referencia, n.Etapa, n.Cobrador, n.Estipulante, n.Apolice,
                    Competencia(n.Competencia), n.Valor, n.Etiqueta ?? "Sem etiqueta", n.LiberadoEm];
            yield return ["Total", r.Totais.Negocios, null, null, null, null, null, r.Totais.Carteira];
        }
    }

    private static string NomeFiltro(IReadOnlyList<OpcaoIndicador> opcoes, string valor) =>
        opcoes.FirstOrDefault(o => o.Valor == valor)?.Nome ?? valor;

    private static string Competencia(int valor) => FormattableString.Invariant($"{valor % 100:00}/{valor / 100}");

    private static object?[] LinhaGrupo(string nome, string? apolice, GrupoIndicadores grupo) =>
        [nome, apolice, .. ValoresCarteira(grupo.Totais, apolice is null), grupo.Participacao, grupo.Totais.PrazoInicial,
            grupo.Totais.PrazoFinal, grupo.Totais.SemPrazo,
            apolice is not null || grupo.Chave.Length == 0 ? null : grupo.MetaEspecifica is null ? "Padrão global" : "Específica",
            grupo.MetaEspecifica?.Prazo, grupo.DiasParaMeta is < 0 ? $"Venceu há {-grupo.DiasParaMeta} dias" : (object?)grupo.DiasParaMeta];

    private static object?[] ValoresCarteira(TotaisIndicadores t, bool mostrarMeta = true) =>
        [t.Carteira, t.Recuperado, t.Pendente, t.EncerradoSemPagamento, t.PercentualRecuperacao,
            mostrarMeta ? t.Meta : null, mostrarMeta ? t.AtingimentoMeta : null, t.TicketMedio,
            t.Negocios, t.Quitados, t.Boletos];

    private static object?[] ValoresContatos(ContatosIndicadores c) => [c.Ligacao, c.WhatsApp, c.Sms, c.Total];
}
