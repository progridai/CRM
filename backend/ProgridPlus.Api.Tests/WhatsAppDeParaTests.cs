using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using ProgridPlus.Api.Data.Migrations;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class WhatsAppDeParaTests
{
    private static readonly WhatsAppTemplateDto Modelo = new(null, "regularizacao", "551100000000", "pt_BR",
        null, "POSITIONAL", null, "Olá, {{1}}. Confira a parcela de {{2}}.", null,
        [new("1", "body", "Nome fictício", "nome_cliente"), new("2", "body", "exemplo_2", "parcela")], false);

    [Theory]
    [InlineData("A parcela de {{2}} do seu seguro", "parcela")]
    [InlineData("O valor da parcela de {{2}} está em aberto", null)]
    public void SugereCompetenciasPorContextoSemConfundirComValor(string corpo, string? esperado) =>
        Assert.Equal(esperado, WhatsAppTemplateMensagem.CampoPadrao("regularizacao", "POSITIONAL", "2", corpo, "exemplo_2"));

    [Theory]
    [InlineData("nome_apresentacao")]
    [InlineData("apresentacao")]
    public void SugereNomeAutenticadoParaApresentacao(string chave)
    {
        var item = new WhatsAppTemplateVariavelDto(chave, "body", "Nome fictício", null);
        Assert.Equal("nome_operador", WhatsAppDePara.Sugerir(Modelo with { ParameterFormat = "NAMED" }, item));
    }

    [Fact]
    public void ClassificaPeloConjuntoDeCamposEPermiteConfirmacaoManual()
    {
        Assert.Equal("sugerido", WhatsAppDePara.Descrever(Modelo, []).Status);
        var chave = Config(Modelo, "1", "manual");
        Assert.Equal("incompleto", WhatsAppDePara.Descrever(Modelo, [chave]).Status);
        var final = WhatsAppDePara.Descrever(Modelo, [chave, Config(Modelo, "2", "todas_competencias")]);
        Assert.Equal("confirmado", final.Status);
        Assert.Contains("manual", WhatsAppDePara.Aplicar(final).BloqueioMassa);
        Assert.Equal("incompleto", WhatsAppDePara.Descrever(Modelo with
        {
            Variaveis = [.. Modelo.Variaveis, new("3", "body", "dica sem sentido", null)],
        }, []).Status);
    }

    [Fact]
    public void AlteracaoNoTextoInvalidaConfirmacoesAnteriores()
    {
        var anterior = Config(Modelo, "1", "manual");
        var descrito = WhatsAppDePara.Descrever(Modelo with { Corpo = Modelo.Corpo + " Novo texto." }, [anterior]);
        Assert.Equal("sugerido", descrito.Status);
        Assert.Null(descrito.Variaveis[0].Configuracao);
        Assert.Throws<ArgumentException>(() => WhatsAppDePara.Validar(descrito, new(anterior.VersaoModelo, ConfirmarSugestoes: true)));
    }

    [Fact]
    public void ConfirmarSugestoesPreservaCamposJaConfirmadosESemSugestao()
    {
        var modelo = Modelo with { Variaveis = [.. Modelo.Variaveis, new("3", "body", "exemplo", null)] };
        var descricao = WhatsAppDePara.Descrever(modelo, [Config(modelo, "1", "manual")]);
        var entrada = Assert.Single(WhatsAppDePara.Validar(descricao, new(descricao.Versao, ConfirmarSugestoes: true)));
        Assert.Equal(new WhatsAppSalvarVariavelDto("2", "todas_competencias", null), entrada);
    }

    [Theory]
    [InlineData("1", "origem_inexistente", null)]
    [InlineData("1", "texto_fixo", " ")]
    [InlineData("3", "manual", null)]
    public void RejeitaOrigemInvalidaTextoAusenteEVariaçãoInexistente(string chave, string fonte, string? texto)
    {
        var descricao = WhatsAppDePara.Descrever(Modelo, []);
        Assert.Throws<ArgumentException>(() => WhatsAppDePara.Validar(descricao, new(descricao.Versao, [new(chave, fonte, texto)])));
        Assert.Throws<ArgumentException>(() => WhatsAppDePara.Validar(descricao,
            new(descricao.Versao, [new("1", "texto_fixo", new string('x', 1025))])));
    }

    [Fact]
    public void ConfirmadoTemPrioridadeEValorDoOperadorNaoPodeVirDoNavegador()
    {
        var modelo = WhatsAppDePara.Aplicar(WhatsAppDePara.Descrever(Modelo, [
            Config(Modelo, "1", "nome_operador"), Config(Modelo, "2", "texto_fixo", "11/2026"),
        ]));
        var montado = WhatsAppTemplateMensagem.Montar(modelo, new("Maria", "Lia Exemplo", "10/2026", "Seguro"),
            new Dictionary<string, string>());
        Assert.Equal("Olá, Lia Exemplo. Confira a parcela de 11/2026.", montado.Mensagem);
        Assert.Throws<ArgumentException>(() => WhatsAppTemplateMensagem.ValidarSobrescritas(modelo,
            new Dictionary<string, string?> { ["1"] = "Pessoa do navegador" }));
        Assert.DoesNotContain("11/2026", JsonSerializer.Serialize(modelo));
        Assert.Null(modelo.BloqueioMassa);
    }

    [Fact]
    public void MassaBloqueiaSugestaoAteComUmAptoEIndividualPodeUsaLa()
    {
        var modelo = WhatsAppDePara.Aplicar(WhatsAppDePara.Descrever(Modelo, []));
        var id = Guid.NewGuid();
        var negocio = new WhatsAppServico.NegocioWhatsAppRow
        {
            NegocioId = 1, NegocioPublicId = id, ClienteId = 1, Nome = "Ana Exemplo", Telefone = "51990000001",
            CompetenciaMes = 10, CompetenciaAno = 2026, Aberto = true,
        };
        var extras = new WhatsAppServico.NegocioWhatsAppRow
        {
            ClienteId = 1, CompetenciaMes = 11, CompetenciaAno = 2026, Aberto = true,
        };
        var request = new CriarDisparoWhatsAppRequest("Teste", [id], "massa");
        Assert.Contains("Confirme as variáveis", Assert.Throws<ArgumentException>(() =>
            WhatsAppServico.PrepararDestinatarios([id], [negocio], modelo, request, "Lia", "Seguro", true)).Message);
        var resultado = WhatsAppServico.PrepararDestinatarios([id], [negocio], modelo,
            request with { Tipo = "individual" }, "Lia", "Seguro", false, [extras]);
        Assert.Equal("10 e 11/26", Assert.Single(resultado.Destinatarios).Variaveis["2"]);
        Assert.Empty(resultado.VariaveisPendentes);
    }

    [Fact]
    public void MigrationCriaEReverteSomenteTabelaCrmComChaveComposta()
    {
        var migration = new AddWhatsAppTemplateVariavelMapeamento();
        var tabela = Assert.IsType<CreateTableOperation>(Assert.Single(migration.UpOperations));
        Assert.Equal("crm", tabela.Schema);
        Assert.Equal(new[] { "canal", "nome", "idioma", "chave" }, tabela.PrimaryKey!.Columns);
        var reversao = Assert.IsType<DropTableOperation>(Assert.Single(migration.DownOperations));
        Assert.Equal((tabela.Schema, tabela.Name), (reversao.Schema, reversao.Name));
    }

    private static WhatsAppVariavelMapeamento Config(WhatsAppTemplateDto modelo, string chave, string fonte, string? texto = null) =>
        new() { Chave = chave, Fonte = fonte, TextoFixo = texto, VersaoModelo = WhatsAppDePara.Versao(modelo) };
}
