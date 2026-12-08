using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public class WhatsAppMensagemTests
{
    private const string Template = "Olá, {{1}}. Sua parcela {{2}} do seguro {{3}} está em aberto.";
    private const string SeguroPadrao = "Seguro padrão";

    [Theory]
    [InlineData("  Associação A  ", "Associação A")]
    [InlineData(null, SeguroPadrao)]
    [InlineData("", SeguroPadrao)]
    [InlineData(" \t ", SeguroPadrao)]
    public void UsaDadosDoNegocioOuSeguroPadrao(string? origem, string seguroEsperado)
    {
        var (mensagem, variaveis) = MontarModeloPadrao(
            Template, "Elizabete", 2, 2026, origem, SeguroPadrao, null, null);

        Assert.Equal("Elizabete", variaveis["1"]);
        Assert.Equal("02/2026", variaveis["2"]);
        Assert.Equal(seguroEsperado, variaveis["3"]);
        Assert.Equal($"Olá, Elizabete. Sua parcela 02/2026 do seguro {seguroEsperado} está em aberto.", mensagem);
    }

    [Theory]
    [InlineData(null, null, "02/2026", "Associação A", "12/2025", "Associação B")]
    [InlineData(" 03/2026 ", "  ", "03/2026", "Associação A", "03/2026", "Associação B")]
    [InlineData("", " Seguro revisado ", "02/2026", "Seguro revisado", "12/2025", "Seguro revisado")]
    [InlineData("03/2026", "Seguro revisado", "03/2026", "Seguro revisado", "03/2026", "Seguro revisado")]
    public void AplicaCadaSobrescritaAosDestinatariosDaCampanha(
        string? parcela, string? seguro, string parcelaA, string seguroA, string parcelaB, string seguroB)
    {
        var (parcelaValidada, seguroValidado) = WhatsAppServico.ValidarSobrescritas(parcela, seguro);
        var primeiro = MontarModeloPadrao(
            Template, "Ana", 2, 2026, "Associação A", SeguroPadrao, parcelaValidada, seguroValidado);
        var segundo = MontarModeloPadrao(
            Template, "Bia", 12, 2025, "Associação B", SeguroPadrao, parcelaValidada, seguroValidado);

        Assert.Equal(parcelaA, primeiro.Variaveis["2"]);
        Assert.Equal(seguroA, primeiro.Variaveis["3"]);
        Assert.Equal($"Olá, Ana. Sua parcela {parcelaA} do seguro {seguroA} está em aberto.", primeiro.Mensagem);
        Assert.Equal(parcelaB, segundo.Variaveis["2"]);
        Assert.Equal(seguroB, segundo.Variaveis["3"]);
        Assert.Equal($"Olá, Bia. Sua parcela {parcelaB} do seguro {seguroB} está em aberto.", segundo.Mensagem);
    }

    [Fact]
    public void InterpolaNomeLegadoETrataValoresComoTextoLiteral()
    {
        var (mensagem, _) = MontarModeloPadrao(
            "{{NoMe}} - {{1}} - {{2}} - {{3}}", "Ana {{2}}", 2, 2026, null, SeguroPadrao, null, "$& {{nome}}");

        Assert.Equal("Ana {{2}} - Ana {{2}} - 02/2026 - $& {{nome}}", mensagem);
    }

    [Fact]
    public void ValidaLimitesDasSobrescritas()
    {
        var seguro = new string('A', 150);
        Assert.Equal(("12/2026", seguro), WhatsAppServico.ValidarSobrescritas("12/2026", seguro));
        Assert.Equal("A parcela deve ter no máximo 60 caracteres.",
            Assert.Throws<ArgumentException>(() => WhatsAppServico.ValidarSobrescritas(new string('1', 61), null)).Message);
        Assert.Equal("O seguro deve ter no máximo 150 caracteres.",
            Assert.Throws<ArgumentException>(() => WhatsAppServico.ValidarSobrescritas(null, seguro + "A")).Message);
    }

    private static (string Mensagem, IReadOnlyDictionary<string, string> Variaveis) MontarModeloPadrao(
        string corpo, string nome, short mes, short ano, string? origem, string seguroPadrao,
        string? parcela, string? seguro)
    {
        var modelo = new WhatsAppTemplateDto(null, "inadimplentes_aviso_parcela", "551100000000", "pt_BR",
            null, "POSITIONAL", null, corpo, null,
            [new("1", "body", null, "nome_cliente"), new("2", "body", null, "parcela"), new("3", "body", null, "seguro")],
            true);
        var dados = new WhatsAppTemplateDados(nome, "Operadora",
            parcela ?? WhatsAppDadosCobranca.FormatarParcelas([(mes, ano)]),
            seguro ?? WhatsAppDadosCobranca.FormatarSeguro([origem], seguroPadrao));
        return WhatsAppTemplateMensagem.Montar(modelo, dados, new Dictionary<string, string>());
    }
}
