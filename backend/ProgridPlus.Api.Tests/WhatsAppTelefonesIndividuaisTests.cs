using ProgridPlus.Api.WhatsApp;
using Xunit;
using static ProgridPlus.Api.WhatsApp.WhatsAppServico;

namespace ProgridPlus.Api.Tests;

public sealed class WhatsAppTelefonesIndividuaisTests
{
    private static readonly Guid NegocioId = Guid.NewGuid();
    private static readonly WhatsAppTelefoneSelecionadoDto Celular = new(1, "5555900000001");
    private static readonly WhatsAppTelefoneSelecionadoDto Fixo = new(2, "555532220002");
    private static readonly IReadOnlyList<WhatsAppTelefoneDto> Telefones = MontarTelefones([
        new(1, "CELULAR", "(55) 90000-0001", "Contato fictício"),
        new(2, "TELEFONE", "(55) 3222-0002", null),
        new(3, "CELULAR", "1234", null),
        new(4, "CELULAR", "+55 55 90000-0001", null),
    ]);

    [Fact]
    public void ListaPrincipalObservacaoEImpedimentosDeNumerosInvalidosOuDuplicados()
    {
        Assert.Equal(1L, Assert.Single(Telefones, item => item.Principal).Id);
        Assert.Equal("Contato fictício", Telefones[0].Observacao);
        Assert.Equal(Celular.Numero, Telefones[0].Numero);
        Assert.Equal(Fixo.Numero, Telefones[1].Numero);
        Assert.NotNull(Telefones[2].Motivo);
        Assert.NotNull(Telefones[3].Motivo);
        Assert.Equal([Celular.Numero, Fixo.Numero], ResolverTelefonesSelecionados(Telefones, []));
    }

    [Fact]
    public void EnviaApenasOsNumerosEscolhidosERecusaNumeroAlheioAlteradoOuInvalido()
    {
        Assert.Equal([Fixo.Numero], ResolverTelefonesSelecionados(Telefones, [Fixo]));
        Assert.Throws<ArgumentException>(() => ResolverTelefonesSelecionados(Telefones, [Celular, new(9, Fixo.Numero)]));
        Assert.Throws<ArgumentException>(() => ResolverTelefonesSelecionados(Telefones, [Celular with { Numero = Fixo.Numero }]));
        Assert.Throws<ArgumentException>(() => ResolverTelefonesSelecionados(Telefones, [new(3, "1234")]));
        Assert.Throws<ArgumentException>(() => ResolverTelefonesSelecionados(Telefones, [new(4, Celular.Numero)]));
    }

    [Fact]
    public void SelecaoSoEPermitidaParaUmNegocioIndividualESemDuplicarIds()
    {
        var pedido = new CriarDisparoWhatsAppRequest("Teste", [NegocioId], "individual", Telefones: [Celular, Fixo]);
        ValidarSelecaoTelefones(pedido, [NegocioId], paraEnvio: true);
        Assert.Throws<ArgumentException>(() => ValidarSelecaoTelefones(pedido with { Tipo = "massa" }, [NegocioId], true));
        Assert.Throws<ArgumentException>(() => ValidarSelecaoTelefones(pedido, [NegocioId, Guid.NewGuid()], true));
        Assert.Throws<ArgumentException>(() => ValidarSelecaoTelefones(pedido with { Telefones = [] }, [NegocioId], true));
        Assert.Throws<ArgumentException>(() => ValidarSelecaoTelefones(pedido with { Telefones = [Celular, Celular] }, [NegocioId], true));
        ValidarSelecaoTelefones(pedido with { Telefones = [] }, [NegocioId], paraEnvio: false);
    }

    [Fact]
    public void ReaproveitaOsDadosEEdicoesDoClienteEmTodosOsNumerosComUmaCampanhaPorTelefone()
    {
        var pedido = new CriarDisparoWhatsAppRequest("Teste", [NegocioId], "individual",
            Variaveis: new Dictionary<string, string?> { ["referencia"] = "FICT-001" }, Telefones: [Celular, Fixo]);
        var template = new WhatsAppTemplateDto(null, "aviso", "5500000000000", "pt_BR", null, "NAMED", null,
            "Olá, {{nome_cliente}}. {{parcela}} — {{referencia}}.", null, [
                new("nome_cliente", "body", null, "nome_cliente"),
                new("parcela", "body", null, "parcela"),
                new("referencia", "body", null, null, "manual"),
            ], true, "Só no individual.");
        var negocio = new NegocioWhatsAppRow
        {
            NegocioId = 1, NegocioPublicId = NegocioId, ClienteId = 1, Nome = "Maria Exemplo",
            CompetenciaMes = 11, CompetenciaAno = 2026, Aberto = true,
        };
        var preparo = PrepararDestinatarios([NegocioId], [negocio], template, pedido, "Operador Exemplo", "Seguro Padrão",
            paraEnvio: true, numerosSelecionados: ResolverTelefonesSelecionados(Telefones, pedido.Telefones!));
        Assert.Equal(2, preparo.TotalSelecionados);
        Assert.Empty(preparo.VariaveisPendentes);
        Assert.All(preparo.Destinatarios, item =>
        {
            Assert.Equal("Olá, Maria Exemplo. 11/2026 — FICT-001.", item.Mensagem);
            Assert.Equal([1L], item.NegocioIdsRelacionados);
        });
        Assert.Equal([Celular.Numero, Fixo.Numero], SepararCampanhas(preparo, true)
            .Select(item => Assert.Single(item.Destinatarios).Numero));
        Assert.Same(preparo, Assert.Single(SepararCampanhas(preparo, false)));
    }

    [Fact]
    public void ResumoPreservaAceiteERecusaPorNumeroComIdsDeHistoricoDistintos()
    {
        var resumo = new WhatsAppDisparoResumoDto(Guid.NewGuid(), "individual", "Teste", "aviso", "rejeitado",
            1, 1, 0, "https://example.test", 400, null, null, "Recusado", DateTime.UtcNow, null, "Operador Exemplo");
        var resultados = new WhatsAppResultadoNumeroDto[]
        {
            new(Celular.Numero, resumo.PublicId, "rejeitado", "Falha fictícia"),
            new(Fixo.Numero, Guid.NewGuid(), "aceito_fornecedor", null),
        };
        var agregado = ResumirNumeros(resumo, resultados);
        Assert.Equal("aceito_fornecedor", agregado.Status);
        Assert.Equal(2, agregado.TotalDestinatarios);
        Assert.Equal(resultados, agregado.ResultadosPorNumero);
    }
}
