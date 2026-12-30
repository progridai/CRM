using System.Globalization;

namespace ProgridPlus.Api.Indicadores;

internal static class IndicadoresCalculo
{
    internal const decimal MetaPadrao = 70;
    private const int TamanhoPagina = 50;
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    internal static (DateOnly? Inicio, DateOnly Corte) Validar(string aba, IndicadoresFiltro filtro)
    {
        if (aba is not ("visao-geral" or "estipulantes" or "diario" or "produtividade" or "etiquetas"))
            throw new ArgumentException("Aba de indicadores inválida.");
        if (filtro.Etiqueta is { Length: > 0 } etiqueta && etiqueta != "sem-etiqueta" && !Guid.TryParse(etiqueta, out _))
            throw new ArgumentException("Filtro de etiqueta inválido.");

        _ = MesCalendario(filtro.MesCobranca);
        var hoje = Dia(DateTime.UtcNow);
        var corte = filtro.Fim ?? hoje;
        if (filtro.Inicio is { Year: < 2000 } || corte.Year < 2000 || filtro.Inicio > corte || corte > hoje)
            throw new ArgumentException("Informe um período válido até hoje.");
        return (filtro.Inicio, corte);
    }

    internal static DateOnly? MesCalendario(string? mes)
    {
        if (string.IsNullOrEmpty(mes) || mes == "Todos")
            return null;

        if (!DateOnly.TryParseExact(mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var inicio)
            || inicio.Year is < 2000 or > 2100)
            throw new ArgumentException("Informe um mês de cobrança válido no formato AAAA-MM.");
        return inicio;
    }

    internal static DateTime InicioUtc(DateOnly data)
    {
        var inicio = data.ToDateTime(TimeOnly.MinValue);
        // Em São Paulo, a entrada do horário de verão já pulou diretamente de 23h59 para 01h.
        if (Fuso.IsInvalidTime(inicio))
            inicio = inicio.AddHours(1);
        return TimeZoneInfo.ConvertTimeToUtc(inicio, Fuso);
    }

    internal static DateOnly Dia(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, Fuso));

    internal static RelatorioIndicadores Gerar(string aba, IndicadoresFiltro filtro, (DateOnly? Inicio, DateOnly Corte) periodo,
        decimal meta, long? escopo, IEnumerable<NegocioIndicadorLinha> negocios,
        IEnumerable<ContatoIndicadorLinha> contatos, bool exportar = false,
        IReadOnlyDictionary<string, MetaEstipulante>? metas = null)
    {
        var (inicio, corte) = periodo;
        var baseVisivel = negocios.Where(n => escopo == null || n.OperadorId == escopo)
            .Select(n => new Item(n)).ToArray();
        var mes = MesCalendario(filtro.MesCobranca);
        var carteiraDoMes = baseVisivel.Where(n => mes is null || n.Linha.MesesCobranca.Contains(filtro.MesCobranca!));
        var etapas = aba == "etiquetas" && filtro.Etapas is not null
            ? filtro.Etapas.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal)
            : null;
        var dimensoes = carteiraDoMes.Where(n => Coincide(n.ChaveEstipulante, filtro.Estipulante)
            && Coincide(n.Apolice, filtro.Apolice)
            && (etapas is not { Count: > 0 } || etapas.Contains(n.Linha.EtapaCodigo))
            && (filtro.Competencia is null || n.Linha.Competencia == filtro.Competencia)
            && CorrespondeEtiqueta(n.Linha.EtiquetaId, filtro.Etiqueta)).ToArray();
        var filtrados = dimensoes.Where(n => filtro.Cobrador is null || n.Linha.OperadorId == filtro.Cobrador).ToArray();
        var coorte = filtrados.Where(n => NoPeriodo(n.Liberacao, inicio, filtro.Fim)).ToArray();

        var idsVisiveis = baseVisivel.Select(n => n.Linha.Id).ToHashSet();
        var contatosVisiveis = Deduplicar(contatos.Where(c => idsVisiveis.Contains(c.NegocioId)
            && (escopo == null || c.UsuarioId == escopo) && NoPeriodo(Dia(c.OcorridoEm), inicio, corte)));
        var negociosDosContatos = aba switch
        {
            "diario" => filtrados.Where(n => n.Liberacao <= corte),
            "produtividade" => dimensoes.Where(n => NoPeriodo(n.Liberacao, inicio, filtro.Fim)),
            _ => coorte.AsEnumerable(),
        };
        var porId = negociosDosContatos.ToDictionary(n => n.Linha.Id);
        var contatosDoRecorte = contatosVisiveis.Where(c => porId.ContainsKey(c.NegocioId)
            && (aba != "produtividade" || filtro.Cobrador is null || c.UsuarioId == filtro.Cobrador)).ToArray();

        var totais = Somar(coorte, meta);
        var grupos = aba is "visao-geral" or "estipulantes"
            ? Grupos(coorte, totais.Carteira, meta, mes is null ? null : metas)
            : [];
        if (grupos.Any(g => g.MetaEspecifica is not null))
        {
            var valorMeta = grupos.Sum(g => g.Totais.Meta);
            totais = totais with { Meta = valorMeta, AtingimentoMeta = Percentual(totais.Recuperado, valorMeta) };
        }
        var periodoInformado = inicio.HasValue || filtro.Fim.HasValue;
        var mesDiario = aba == "diario" && !periodoInformado ? mes : null;

        var dias = aba is "visao-geral" or "diario"
            ? Dias(inicio, corte, periodoInformado, mesDiario, aba == "diario" ? filtrados : coorte, contatosDoRecorte,
                soQuitadosNoCorte: aba == "visao-geral")
            : [];
        var produtividade = aba == "produtividade" ? Produtividade(coorte, contatosDoRecorte, meta) : [];
        var totalPaginas = Math.Max(1, (coorte.Length + TamanhoPagina - 1) / TamanhoPagina);
        var pagina = Math.Clamp(filtro.Pagina, 1, totalPaginas);

        NegocioIndicadores[] itens = [];
        if (aba == "etiquetas")
        {
            IEnumerable<Item> ordenados = coorte.OrderByDescending(n => n.Linha.LiberadoEm).ThenBy(n => n.Linha.PublicId);
            if (!exportar)
                ordenados = ordenados.Skip((pagina - 1) * TamanhoPagina).Take(TamanhoPagina);
            itens = ordenados.Select(n => new NegocioIndicadores(n.Linha.PublicId, n.Linha.Etapa, n.Operador,
                n.Estipulante, n.NomeApolice, n.Linha.Competencia, n.Linha.Valor, n.Linha.Etiqueta, n.Liberacao,
                string.IsNullOrWhiteSpace(n.Linha.NomeCliente) ? "Cliente sem nome" : n.Linha.NomeCliente.Trim(),
                string.IsNullOrWhiteSpace(n.Linha.Referencia) ? null : n.Linha.Referencia.Trim())).ToArray();
        }

        var opcoes = new OpcoesIndicadores(
            Opcoes(baseVisivel.Select(n => new OpcaoIndicador(n.ChaveEstipulante, n.Estipulante))),
            Opcoes(baseVisivel.Select(n => new OpcaoIndicador(n.Apolice, n.NomeApolice))),
            Opcoes(baseVisivel.Where(n => n.Linha.OperadorId.HasValue)
                .Select(n => new OpcaoIndicador(n.Linha.OperadorId!.Value.ToString(), n.Operador))
                .Concat(aba == "produtividade" ? contatosVisiveis.Select(c => new OpcaoIndicador(c.UsuarioId.ToString(), c.Usuario)) : [])),
            Opcoes(baseVisivel.Where(n => n.Linha.EtiquetaId != null)
                .Select(n => new OpcaoIndicador(n.Linha.EtiquetaId.ToString()!, n.Linha.Etiqueta!))),
            baseVisivel.Select(n => n.Linha.Competencia).Distinct().OrderDescending().ToArray(),
            ListarMesesCobranca(baseVisivel.Select(n => n.Linha)));
        var atendidos = contatosDoRecorte.Select(c => porId[c.NegocioId].ChaveEstipulante)
            .Where(chave => chave != OrigemIndicadores.SemVinculo).Distinct().Count();
        return new RelatorioIndicadores(inicio, corte, meta, totais, ContarContatos(contatosDoRecorte), atendidos,
            contatosDoRecorte.Select(c => c.UsuarioId).Distinct().Count(), opcoes, grupos, dias,
            new TotaisDiariosIndicadores(dias.Sum(d => d.Carteira), dias.Sum(d => d.Recuperado),
                dias.Sum(d => d.Contatos), dias.Sum(d => d.Quitados)), produtividade,
            itens, pagina, totalPaginas, mes is null ? "Todos" : filtro.MesCobranca!);
    }

    internal static string[] ListarMesesCobranca(IEnumerable<NegocioIndicadorLinha> negocios) =>
        negocios.SelectMany(n => n.MesesCobranca).Distinct().OrderDescending(StringComparer.Ordinal).ToArray();

    private static bool NoPeriodo(DateOnly data, DateOnly? inicio, DateOnly? fim) =>
        (inicio is null || data >= inicio.Value) && (fim is null || data <= fim.Value);

    private static DateOnly FimDoMes(DateOnly inicio) => inicio.AddMonths(1).AddDays(-1);

    private static bool Coincide(string chave, string? filtro) =>
        string.IsNullOrEmpty(filtro) || chave == filtro;

    private static bool CorrespondeEtiqueta(Guid? etiqueta, string? filtro) =>
        string.IsNullOrEmpty(filtro) || (filtro == "sem-etiqueta"
            ? etiqueta is null
            : Guid.TryParse(filtro, out var id) && etiqueta == id);

    private static OpcaoIndicador[] Opcoes(IEnumerable<OpcaoIndicador> opcoes) =>
        opcoes.DistinctBy(o => o.Valor).OrderBy(o => o.Nome, StringComparer.Create(new("pt-BR"), true)).ToArray();

    internal static ContatoIndicadorLinha[] Deduplicar(IEnumerable<ContatoIndicadorLinha> contatos)
    {
        var resultado = new List<ContatoIndicadorLinha>();
        foreach (var grupo in contatos.GroupBy(c => (c.NegocioId, c.UsuarioId, c.Canal, Dia(c.OcorridoEm))))
        {
            var integracoes = grupo.Where(c => c.Integracao).OrderBy(c => c.OcorridoEm).ToArray();
            resultado.AddRange(integracoes);
            var indice = 0;
            foreach (var manual in grupo.Where(c => !c.Integracao).OrderBy(c => c.OcorridoEm))
            {
                var limite = manual.OcorridoEm.AddMinutes(-2);
                while (indice < integracoes.Length && integracoes[indice].OcorridoEm < limite)
                    indice++;
                if (indice == integracoes.Length || integracoes[indice].OcorridoEm > manual.OcorridoEm.AddMinutes(2))
                    resultado.Add(manual);
            }
        }
        return resultado.ToArray();
    }

    private static decimal? Percentual(decimal valor, decimal baseCalculo) =>
        baseCalculo == 0 ? null : 100 * valor / baseCalculo;

    private static TotaisIndicadores Somar(Item[] itens, decimal metaPercentual, decimal? metaEmReais = null)
    {
        var carteira = itens.Sum(n => n.Linha.Valor);
        var quitados = itens.Where(n => n.Linha.QuitadoNoCorte).ToArray();
        var recuperado = quitados.Sum(n => n.Linha.Valor);
        var encerrado = itens.Where(n => n.Linha.CodigoNoCorte == "encerrado_sem_pagamento").Sum(n => n.Linha.Valor);
        var meta = metaEmReais ?? decimal.Round(carteira * metaPercentual / 100, 2, MidpointRounding.AwayFromZero);
        var prazos = itens.Select(n => n.Linha.Prazo).OfType<DateTime>().Select(DateOnly.FromDateTime).ToArray();
        return new TotaisIndicadores(carteira, recuperado, Math.Max(0, carteira - recuperado - encerrado),
            encerrado, Percentual(recuperado, carteira), meta, Percentual(recuperado, meta),
            quitados.Length == 0 ? null : recuperado / quitados.Length, itens.Length, quitados.Length,
            itens.Count(n => n.Linha.Boleto), prazos.Length == 0 ? null : prazos.Min(),
            prazos.Length == 0 ? null : prazos.Max(), itens.Length - prazos.Length);
    }

    private static GrupoIndicadores[] Grupos(Item[] itens, decimal carteira, decimal meta,
        IReadOnlyDictionary<string, MetaEstipulante>? metas)
    {
        var hoje = Dia(DateTime.UtcNow);
        return itens.GroupBy(n => n.ChaveEstipulante).Select(grupo =>
        {
            var metaEspecifica = metas?.GetValueOrDefault(grupo.Key);
            var totais = Somar(grupo.ToArray(), metaEspecifica?.Percentual ?? meta, metaEspecifica?.Valor);
            int? diasParaMeta = metaEspecifica?.Prazo is { } prazo ? prazo.DayNumber - hoje.DayNumber : null;
            var apolices = grupo.GroupBy(n => n.Apolice).Select(apolice =>
            {
                var subtotal = Somar(apolice.ToArray(), meta);
                return new GrupoIndicadores(apolice.Key, apolice.First().NomeApolice, subtotal,
                    Percentual(subtotal.Carteira, carteira), []);
            }).OrderByDescending(a => a.Totais.Carteira).ThenBy(a => a.Nome).ToArray();
            return new GrupoIndicadores(grupo.Key, grupo.First().Estipulante, totais,
                Percentual(totais.Carteira, carteira), apolices, metaEspecifica, diasParaMeta);
        }).OrderByDescending(g => g.Totais.Carteira).ThenBy(g => g.Nome).ToArray();
    }

    private static DiaIndicadores[] Dias(DateOnly? inicio, DateOnly corte, bool periodoInformado, DateOnly? mes,
        Item[] itens, ContatoIndicadorLinha[] contatos, bool soQuitadosNoCorte)
    {
        var entradas = itens.GroupBy(n => n.Liberacao).ToDictionary(g => g.Key, g => g.Sum(n => n.Linha.Valor));
        var quitados = itens.Where(n => n.Linha.QuitadoEm.HasValue && (!soQuitadosNoCorte || n.Linha.QuitadoNoCorte))
            .GroupBy(n => Dia(n.Linha.QuitadoEm!.Value))
            .ToDictionary(g => g.Key, g => (Valor: g.Sum(n => n.Linha.Valor), Quantidade: g.Count()));
        var porDia = contatos.GroupBy(c => Dia(c.OcorridoEm)).ToDictionary(g => g.Key, g => g.Count());
        var diasComMovimento = entradas.Keys.Concat(quitados.Keys).Concat(porDia.Keys)
            .Where(data => NoPeriodo(data, inicio, corte)).ToArray();
        if (mes is null && !periodoInformado && diasComMovimento.Length == 0)
            return [];

        var de = inicio ?? diasComMovimento.DefaultIfEmpty(mes ?? corte).Min();
        var ate = periodoInformado ? corte : diasComMovimento.DefaultIfEmpty(mes ?? corte).Max();
        if (mes is { } primeiroDia)
        {
            var ultimoDia = FimDoMes(primeiroDia);
            de = de < primeiroDia ? de : primeiroDia;
            ate = ate > ultimoDia ? ate : ultimoDia;
        }
        return Enumerable.Range(de.DayNumber, ate.DayNumber - de.DayNumber + 1)
            .Select(numero =>
            {
                var dia = DateOnly.FromDayNumber(numero);
                var (valor, quantidade) = quitados.GetValueOrDefault(dia);
                return new DiaIndicadores(dia, entradas.GetValueOrDefault(dia), valor, porDia.GetValueOrDefault(dia), quantidade);
            }).ToArray();
    }

    private static ContatosIndicadores ContarContatos(ContatoIndicadorLinha[] contatos) =>
        new(contatos.Count(c => c.Canal == "ligacao"), contatos.Count(c => c.Canal == "whatsapp"),
            contatos.Count(c => c.Canal == "sms"), contatos.Length);

    private static ProdutividadeIndicadores[] Produtividade(Item[] carteira, ContatoIndicadorLinha[] contatos, decimal meta)
    {
        var porResponsavel = carteira.ToLookup(n => n.Linha.OperadorId);
        var porAutor = contatos.ToLookup(c => (long?)c.UsuarioId);
        return porResponsavel.Select(g => g.Key).Union(porAutor.Select(g => g.Key)).Select(id =>
        {
            var itens = porResponsavel[id].ToArray();
            var eventos = porAutor[id].ToArray();
            var nome = itens.FirstOrDefault()?.Operador ?? eventos.First().Usuario;
            return new ProdutividadeIndicadores(id, nome, Somar(itens, meta), ContarContatos(eventos));
        }).OrderBy(p => p.Cobrador).ToArray();
    }

    private sealed class Item(NegocioIndicadorLinha linha)
    {
        public NegocioIndicadorLinha Linha { get; } = linha;
        public DateOnly Liberacao { get; } = Dia(linha.LiberadoEm);
        private OrigemIndicadores Origem { get; } = OrigemIndicadores.Ler(linha.Origem);
        public string Estipulante => Origem.Empresa;
        public string ChaveEstipulante => Origem.ChaveEmpresa;
        public string Apolice => Origem.Apolice;
        public string NomeApolice => Origem.NomeApolice;
        public string Operador => string.IsNullOrWhiteSpace(Linha.Operador) ? "Sem responsável" : Linha.Operador;
    }
}
