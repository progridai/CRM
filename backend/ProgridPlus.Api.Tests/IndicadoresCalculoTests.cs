using System.IO.Compression;
using System.Xml.Linq;
using ProgridPlus.Api.Indicadores;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class IndicadoresCalculoTests
{
    private static readonly DateOnly Inicio = new(2026, 10, 1);
    private static readonly DateOnly Corte = new(2026, 10, 5);
    private static readonly IndicadoresFiltro Filtro = new(Inicio, Corte, null, null, null, null, null);

    [Fact]
    public void SeparaAbertoEncerradoEQuitadoECalculaTaxasEMeta()
    {
        var r = Gerar("visao-geral", [
            Negocio(1, 100, quitacao: Momento(2)),
            Negocio(2, 50, encerrado: true),
            Negocio(3, 250),
        ]);

        Assert.Equal(400m, r.Totais.Carteira);
        Assert.Equal(100m, r.Totais.Recuperado);
        Assert.Equal(250m, r.Totais.Pendente);
        Assert.Equal(50m, r.Totais.EncerradoSemPagamento);
        Assert.Equal(25m, r.Totais.PercentualRecuperacao);
        Assert.Equal(70m, r.MetaPercentual);
        Assert.Equal(280m, r.Totais.Meta);
        Assert.Equal(100m * 100 / 280, r.Totais.AtingimentoMeta);
        Assert.Equal(100m, r.Totais.TicketMedio);
        Assert.Equal(3, r.Totais.Negocios);
        Assert.Equal(1, r.Totais.Quitados);
        Assert.Equal(1, r.Totais.Boletos);
        Assert.Equal(200m, Gerar("visao-geral", [Negocio(1, 400)], meta: 50).Totais.Meta);
        Assert.Null(Gerar("visao-geral", []).Totais.PercentualRecuperacao);
    }

    [Fact]
    public void DiarioContaQuitacaoDeCarteiraAnteriorEIncluiDiasZeradosNoFuso()
    {
        var anterior = Negocio(1, 150, liberacao: new DateTime(2026, 9, 20, 15, 0, 0, DateTimeKind.Utc),
            quitacao: new DateTime(2026, 10, 2, 1, 15, 0, DateTimeKind.Utc));
        var atual = Negocio(2, 350, liberacao: Momento(2));
        var contato = Contato(1, 1, Momento(3));
        var coorte = Gerar("visao-geral", [anterior, atual], [contato]);
        var diario = Gerar("diario", [anterior, atual], [contato]);

        Assert.Equal(350m, coorte.Totais.Carteira);
        Assert.Equal(0m, coorte.Totais.Recuperado);
        Assert.Equal(0, coorte.Contatos.Total);
        Assert.Equal(5, diario.Dias.Count);
        Assert.Equal(new DiaIndicadores(Inicio, 0, 150, 0, 1), diario.Dias[0]);
        Assert.Equal(new DiaIndicadores(Inicio.AddDays(1), 350, 0, 0, 0), diario.Dias[1]);
        Assert.Equal(new DiaIndicadores(Inicio.AddDays(2), 0, 0, 1, 0), diario.Dias[2]);
        Assert.Equal(new TotaisDiariosIndicadores(350, 150, 1, 1), diario.TotaisDiarios);
    }

    [Fact]
    public void AgrupaEFiltraPeloNomeCompletoDaEmpresaComApolicesPontuadasECurtas()
    {
        var negocios = new[]
        {
            Negocio(1, 120, origem: "Postalis Exemplo - 93.749.379"),
            Negocio(2, 100, origem: "  postalis  exemplo / 93.749.380  "),
            Negocio(3, 50, origem: "379 / Postalis Exemplo"),
            Negocio(4, 10, origem: "Faec Exemplo"),
        };
        var geral = Gerar("visao-geral", negocios);
        Assert.Equal(2, geral.Grupos.Count);
        Assert.Equal(2, geral.Opcoes.Estipulantes.Count);
        var filtrado = Gerar("estipulantes", negocios, filtro: Filtro with { Estipulante = "POSTALIS EXEMPLO" });
        var empresa = Assert.Single(filtrado.Grupos);
        Assert.Equal("Postalis Exemplo", empresa.Nome);
        Assert.Equal(270, empresa.Totais.Carteira);
        Assert.Equal(new[] { "93.749.379", "93.749.380", "379" }, empresa.Apolices.Select(a => a.Nome));
        var curta = Gerar("estipulantes", negocios, filtro: Filtro with { Apolice = "379" });
        Assert.Equal(50, curta.Totais.Carteira);
    }

    [Fact]
    public void DiarioDoMesIncluiQuitacaoETentativaPosterioresAoMesCivil()
    {
        var entrada = new DateTime(2026, 9, 30, 15, 0, 0, DateTimeKind.Utc);
        var quitacao = new DateTime(2026, 11, 1, 15, 0, 0, DateTimeKind.Utc);
        var tentativa = quitacao.AddDays(1);
        var negocio = Negocio(1, 250, liberacao: entrada, quitacao: quitacao, meses: ["2026-10"]);
        var filtro = Filtro with { Inicio = null, Fim = null, MesCobranca = "2026-10" };
        var r = IndicadoresCalculo.Gerar("diario", filtro, (null, new DateOnly(2026, 11, 5)),
            70, null, [negocio], [Contato(1, 1, tentativa)]);
        Assert.Equal(new DateOnly(2026, 9, 30), r.Dias[0].Data);
        Assert.Equal(new DiaIndicadores(new DateOnly(2026, 11, 1), 0, 250, 0, 1), r.Dias[^2]);
        Assert.Equal(new DiaIndicadores(new DateOnly(2026, 11, 2), 0, 0, 1, 0), r.Dias[^1]);
        Assert.Equal(new TotaisDiariosIndicadores(250, 250, 1, 1), r.TotaisDiarios);
    }

    [Fact]
    public void InicioDoDiaRespeitaAMudancaHistoricaDoHorarioDeVerao()
    {
        var dia = new DateOnly(2018, 11, 4);
        var inicioUtc = IndicadoresCalculo.InicioUtc(dia);
        Assert.Equal(new DateTime(2018, 11, 4, 3, 0, 0, DateTimeKind.Utc), inicioUtc);
        Assert.Equal(dia, IndicadoresCalculo.Dia(inicioUtc));
        Assert.Equal(dia.AddDays(-1), IndicadoresCalculo.Dia(inicioUtc.AddTicks(-1)));
    }

    [Fact]
    public void AgrupaApoliceComoAImportacaoEPreservaSemVinculoEPrazos()
    {
        var r = Gerar("estipulantes", [
            Negocio(1, 100, origem: "Estipulante Teste 11.222.333", prazo: new DateTime(2026, 10, 12)),
            Negocio(2, 250, origem: "  estipulante teste 11.222.333  ", prazo: new DateTime(2026, 10, 15)),
            Negocio(3, 100, origem: "Grupo Teste"),
            Negocio(4, 50, origem: " "),
        ]);
        var grupo = r.Grupos[0];
        Assert.Equal("11.222.333", Assert.Single(grupo.Apolices).Nome);
        Assert.Equal(70m, grupo.Participacao);
        Assert.Equal(new DateOnly(2026, 10, 12), grupo.Totais.PrazoInicial);
        Assert.Equal(new DateOnly(2026, 10, 15), grupo.Totais.PrazoFinal);
        Assert.Equal("Grupo Teste", Assert.Single(r.Grupos[1].Apolices).Nome);
        Assert.Equal("Sem vínculo", r.Grupos[2].Nome);
        Assert.Equal(500m, r.Grupos.Sum(g => g.Totais.Carteira));
    }

    [Fact]
    public void ProdutividadeUsaAutorDeduplicaInteracoesERecalculaTicketPelosTotais()
    {
        var r = Gerar("produtividade", [
            Negocio(1, 100, quitacao: Momento(3)),
            Negocio(2, 300, quitacao: Momento(2)),
            Negocio(3, 800, operador: 2, quitacao: Momento(4)),
        ], [
            Contato(1, 2, Momento(2), integracao: true),
            Contato(1, 2, Momento(2).AddMinutes(1)),
            Contato(1, 2, Momento(2).AddMinutes(3)),
            Contato(1, 2, Momento(2).AddMinutes(1), "sms", true),
            Contato(1, 1, Momento(2).AddMinutes(1)),
            Contato(2, 2, Momento(2).AddMinutes(1)),
        ]);
        var a = r.Produtividade[0];
        var b = r.Produtividade[1];
        Assert.Equal(400m, a.Totais.Carteira);
        Assert.Equal(1, a.Contatos.Total);
        Assert.Equal(200m, a.Totais.TicketMedio);
        Assert.Equal(800m, b.Totais.Carteira);
        Assert.Equal(4, b.Contatos.Total);
        Assert.Equal(3, b.Contatos.Ligacao);
        Assert.Equal(1, b.Contatos.Sms);
        Assert.Equal(800m, b.Totais.TicketMedio);
        Assert.Equal(400m, r.Totais.TicketMedio);
        Assert.Equal(5, r.Contatos.Total);
    }

    [Fact]
    public void CobradorVeSomenteCarteiraPropriaEAutoriaPropria()
    {
        NegocioIndicadorLinha[] negocios = [Negocio(1, 50), Negocio(2, 99, operador: 2)];
        ContatoIndicadorLinha[] contatos = [Contato(1, 1, Momento(2)), Contato(1, 2, Momento(2)), Contato(2, 1, Momento(2))];
        var admin = Gerar("produtividade", negocios, contatos);
        var cobrador = Gerar("produtividade", negocios, contatos, escopo: 1);
        Assert.Equal(149m, admin.Totais.Carteira);
        Assert.Equal(3, admin.Contatos.Total);
        Assert.Equal(50m, cobrador.Totais.Carteira);
        Assert.Equal(1, cobrador.Contatos.Total);
        Assert.Single(cobrador.Opcoes.Cobradores);
        var filtroOutro = Gerar("produtividade", negocios, contatos, escopo: 1, filtro: Filtro with { Cobrador = 2 });
        Assert.Empty(filtroOutro.Produtividade);
    }

    [Fact]
    public void ExportacaoIncluiTodasAsPaginasETotalDoFiltroEmCelulaNumerica()
    {
        var negocios = Enumerable.Range(1, 53).Select(id => Negocio(id, 10, etapa: id % 2 == 0 ? "nova_posicao" : "quitado"))
            .Append(Negocio(54, 900, etapa: "encerrado_sem_pagamento")).ToArray();
        var filtro = Filtro with { Etiqueta = "sem-etiqueta", Etapas = "nova_posicao, quitado" };
        var pagina = Gerar("etiquetas", negocios, filtro: filtro);
        var exportacao = Gerar("etiquetas", negocios, filtro: filtro, exportar: true);
        Assert.Equal(50, pagina.Negocios.Count);
        Assert.Equal(2, pagina.TotalPaginas);
        Assert.Equal(530, pagina.Totais.Carteira);
        Assert.Equal(53, exportacao.Negocios.Count);
        Assert.Equal(54, Gerar("etiquetas", negocios, filtro: filtro with { Etapas = "" }).Totais.Negocios);
        Assert.Equal(54, Gerar("visao-geral", negocios, filtro: filtro).Totais.Negocios);

        using var zip = new ZipArchive(new MemoryStream(IndicadoresXlsx.Gerar("etiquetas", exportacao, filtro)));
        using var xml = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var planilha = XDocument.Load(xml);
        var ns = planilha.Root!.Name.Namespace;
        var linhas = planilha.Descendants(ns + "row").ToArray();
        Assert.Equal(53, linhas.Count(l => l.Elements(ns + "c").FirstOrDefault()?.Value.StartsWith("Cliente Fictício ") == true));
        Assert.DoesNotContain(linhas.SelectMany(l => l.Elements(ns + "c")), c => Guid.TryParse(c.Value, out _));
        Assert.Equal("530", linhas[^1].Elements(ns + "c").ElementAt(7).Element(ns + "v")!.Value);
        Assert.Contains("05/10/2026", planilha.ToString());
        Assert.DoesNotContain("CPF", planilha.ToString());
    }

    private static RelatorioIndicadores Gerar(string aba, NegocioIndicadorLinha[] negocios, ContatoIndicadorLinha[]? contatos = null,
        long? escopo = null, decimal meta = IndicadoresCalculo.MetaPadrao, IndicadoresFiltro? filtro = null, bool exportar = false) =>
        IndicadoresCalculo.Gerar(aba, filtro ?? Filtro, (Inicio, Corte), meta, escopo, negocios, contatos ?? [], exportar);

    private static NegocioIndicadorLinha Negocio(long id, decimal valor, long operador = 1, DateTime? liberacao = null,
        DateTime? quitacao = null, bool encerrado = false, string origem = "Estipulante Teste", DateTime? prazo = null,
        string[]? meses = null, string etapa = "nova_posicao") => new()
    {
        Id = id, PublicId = Guid.NewGuid(), NomeCliente = $"Cliente Fictício {id}", Valor = valor, OperadorId = operador, Operador = $"Cobrador Teste {operador}",
        Origem = origem, Competencia = 202610, LiberadoEm = liberacao ?? Momento(1), QuitadoEm = quitacao,
        QuitadoNoCorte = quitacao.HasValue, CodigoNoCorte = encerrado ? "encerrado_sem_pagamento" : null,
        Boleto = id == 1, Prazo = prazo, MesesCobranca = meses ?? [], EtapaCodigo = etapa,
    };

    private static ContatoIndicadorLinha Contato(long negocio, long autor, DateTime data, string canal = "ligacao",
        bool integracao = false) => new()
    {
        NegocioId = negocio, UsuarioId = autor, Usuario = $"Cobrador Teste {autor}", Canal = canal,
        OcorridoEm = data, Integracao = integracao,
    };

    private static DateTime Momento(int dia) => new(2026, 10, dia, 14, 0, 0, DateTimeKind.Utc);
}
