using ProgridPlus.Api.WhatsApp;
using Xunit;
using static ProgridPlus.Api.WhatsApp.WhatsAppServico;

namespace ProgridPlus.Api.Tests;

public sealed class WhatsAppDisparoDestinatariosTests
{
    private static readonly WhatsAppTemplateDto Automatico = new(
        null, "aviso", "551100000000", "pt_BR", null, "POSITIONAL", null, "Olá, {{1}}. {{2}} - {{3}}.", null,
        [new("1", "body", null, "nome_cliente"), new("2", "body", null, "parcela"), new("3", "body", null, "seguro")],
        true);

    private static readonly WhatsAppTemplateDto Manual = Automatico with
    {
        Corpo = Automatico.Corpo + " Referência: {{4}}.",
        Variaveis = [..Automatico.Variaveis, new("4", "body", null, null)],
    };

    private static readonly NegocioWhatsAppRow Ana = Negocio(1, "Ana", "51990000001", "Associação A", 12);
    private static readonly NegocioWhatsAppRow Repetido = Negocio(2, "Ana", "+55 (51) 99000-0001", "Associação B", 1, clienteId: 1);
    private static readonly NegocioWhatsAppRow Caio = Negocio(3, "Caio", "51990000002", "Associação C", 2);
    private static readonly NegocioWhatsAppRow SemTelefone = Negocio(4, "Duda", null, "Associação D", 3);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RejeitaSobrescritaAposResolverDoisNumerosMesmoComTipoIndividual(bool paraEnvio)
    {
        NegocioWhatsAppRow[] negocios = [Ana, Repetido, Caio, SemTelefone];
        var pedido = Pedido(negocios) with
        {
            Tipo = "individual",
            Variaveis = new Dictionary<string, string?> { ["1"] = "Nome fixo" },
        };

        var erro = Assert.Throws<ArgumentException>(() => Preparar(negocios, Automatico, pedido, paraEnvio));
        Assert.Contains("não podem ser alterados", erro.Message);
    }

    [Fact]
    public void AplicaSobrescritasQuandoOsNegociosResultamEmUmUnicoNumero()
    {
        NegocioWhatsAppRow[] negocios = [Ana, Repetido, SemTelefone];
        var pedido = Pedido(negocios) with
        {
            Variaveis = new Dictionary<string, string?> { ["1"] = "Nome revisado" },
            Parcela = "03/2027",
            Seguro = "Seguro revisado",
        };

        var resultado = Preparar(negocios, Automatico, pedido);
        var destinatario = Assert.Single(resultado.Destinatarios);
        Assert.Equal("Olá, Nome revisado. 03/2027 - Seguro revisado.", destinatario.Mensagem);
        Assert.Equal(2, resultado.Excluidos.Count);
    }

    [Theory]
    [InlineData("03/2027", null)]
    [InlineData(null, "Seguro fixo")]
    public void RejeitaParametrosLegadosQuandoRestamDoisDestinatarios(string? parcela, string? seguro)
    {
        NegocioWhatsAppRow[] negocios = [Ana, Repetido, Caio];
        var pedido = Pedido(negocios) with { Parcela = parcela, Seguro = seguro };

        var erro = Assert.Throws<ArgumentException>(() => Preparar(negocios, Automatico, pedido));
        Assert.Contains("mais de um destinatário", erro.Message);
    }

    [Fact]
    public void RecusaModeloManualNoEnvioMasAConsultaContinuaInformandoAptos()
    {
        NegocioWhatsAppRow[] negocios = [Ana, Repetido, Caio];

        var erro = Assert.Throws<ArgumentException>(() => Preparar(negocios, Manual, Pedido(negocios)));
        Assert.Contains("sem preenchimento automático", erro.Message);

        var previa = Preparar(negocios, Manual, Pedido(negocios), paraEnvio: false);
        Assert.Equal(2, previa.Destinatarios.Count);
        Assert.Equal("4", Assert.Single(previa.VariaveisPendentes));
    }

    [Fact]
    public void AceitaModeloManualComUmaPessoaQuandoAReferenciaFoiPreenchida()
    {
        NegocioWhatsAppRow[] negocios = [Ana];
        var pedido = Pedido(negocios) with
        {
            Tipo = "individual",
            Variaveis = new Dictionary<string, string?> { ["4"] = "EX-012" },
        };

        var resultado = Preparar(negocios, Manual, pedido);
        Assert.Empty(resultado.VariaveisPendentes);
        Assert.Contains("Referência: EX-012.", Assert.Single(resultado.Destinatarios).Mensagem);
    }

    [Fact]
    public void PreencheCadaNumeroComSeusPropriosDadosDepoisDaDeduplicacao()
    {
        NegocioWhatsAppRow[] negocios = [Ana, Repetido, Caio];
        var pedido = Pedido(negocios) with { Variaveis = new Dictionary<string, string?>() };
        var resultado = Preparar(negocios, Automatico, pedido);

        Assert.Collection(resultado.Destinatarios,
            primeiro => Assert.Equal("Olá, Ana. 01 e 12/26 - Associação A e Associação B.", primeiro.Mensagem),
            segundo => Assert.Equal("Olá, Caio. 02/2026 - Associação C.", segundo.Mensagem));
        Assert.Equal(Repetido.NegocioPublicId, Assert.Single(resultado.Excluidos).NegocioPublicId);
    }

    [Theory]
    [InlineData("individual", "01 e 12/26", "Associação A e Associação B")]
    [InlineData("massa", "12/2026", "Associação A")]
    public void NegociosAbertosAdicionaisSoComplementamOsDadosNoIndividual(string tipo, string parcelas, string seguros)
    {
        NegocioWhatsAppRow[] selecionados = [Ana];
        var resultado = PrepararDestinatarios([Ana.NegocioPublicId], selecionados, Automatico,
            Pedido(selecionados) with { Tipo = tipo }, "Operadora", "Seguro padrão", paraEnvio: false,
            outrosNegocios: [Repetido, Caio]);

        var destinatario = Assert.Single(resultado.Destinatarios);
        Assert.Equal($"Olá, Ana. {parcelas} - {seguros}.", destinatario.Mensagem);
        Assert.Equal(Ana.NegocioId, Assert.Single(destinatario.NegocioIdsRelacionados));
        Assert.Empty(resultado.Excluidos);
    }

    [Fact]
    public void NumeroCompartilhadoNaoMisturaDadosDeClientesDiferentes()
    {
        var outroCliente = Negocio(5, "Eva", Ana.Telefone, "Outro seguro", 9);
        NegocioWhatsAppRow[] selecionados = [Ana, outroCliente];
        var resultado = Preparar(selecionados, Automatico, Pedido(selecionados));

        Assert.Equal("Olá, Ana. 12/2026 - Associação A.", Assert.Single(resultado.Destinatarios).Mensagem);
        Assert.Equal(outroCliente.NegocioPublicId, Assert.Single(resultado.Excluidos).NegocioPublicId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OcultoNaMassaNaoOcupaNumeroDeOutroNegocioMasAceitaEnvioIndividual(bool paraEnvio)
    {
        var oculto = new NegocioWhatsAppRow
        {
            NegocioId = Repetido.NegocioId, NegocioPublicId = Repetido.NegocioPublicId, Nome = Repetido.Nome,
            ClienteId = Repetido.ClienteId, Telefone = Repetido.Telefone, Oculto = true,
            CompetenciaMes = 1, CompetenciaAno = 2026, Origem = Repetido.Origem, Aberto = true,
        };
        NegocioWhatsAppRow[] negocios = [oculto, Ana];
        var massa = Preparar(negocios, Automatico, Pedido(negocios), paraEnvio);
        Assert.Equal(Ana.NegocioPublicId, Assert.Single(massa.Destinatarios).NegocioPublicId);
        Assert.Equal("Negócio fora das cargas ativas.", Assert.Single(massa.Excluidos).Motivo);

        var individual = Preparar([oculto], Automatico, Pedido([oculto]) with { Tipo = "individual" }, paraEnvio);
        Assert.Equal(oculto.NegocioPublicId, Assert.Single(individual.Destinatarios).NegocioPublicId);
        Assert.Empty(individual.Excluidos);
    }

    private static PreparacaoDestinatarios Preparar(
        NegocioWhatsAppRow[] negocios, WhatsAppTemplateDto template, CriarDisparoWhatsAppRequest pedido, bool paraEnvio = true) =>
        PrepararDestinatarios(pedido.NegocioIds.ToArray(), negocios, template, pedido, "Operadora", "Seguro padrão", paraEnvio);

    private static CriarDisparoWhatsAppRequest Pedido(NegocioWhatsAppRow[] negocios) =>
        new("Campanha de teste", negocios.Select(negocio => negocio.NegocioPublicId).ToArray(), "massa");

    private static NegocioWhatsAppRow Negocio(int id, string nome, string? telefone, string origem, short mes, long? clienteId = null) => new()
    {
        NegocioId = id,
        ClienteId = clienteId ?? id,
        NegocioPublicId = new Guid(id, 0, 0, new byte[8]),
        Nome = nome,
        Telefone = telefone,
        Origem = origem,
        CompetenciaMes = mes,
        CompetenciaAno = 2026,
    };
}
