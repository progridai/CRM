using System.Text;
using Npgsql;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class WhatsAppTemplatesTests
{
    internal const string Canal = "551100000000";
    internal const string OutroCanal = "552200000000";
    internal const string NomePadrao = "inadimplentes_aviso_parcela";
    internal const string ModeloPosicional = """
        {"name":"inadimplentes_aviso_parcela","language":"pt_BR","status":"APPROVED","category":"UTILITY",
         "parameter_format":"POSITIONAL","id":"101","components":[
           {"type":"HEADER","format":"TEXT","text":"Aviso de parcela"},
           {"type":"BODY","text":"Olá, {{1}}! Parcela {{2}}. Seguro {{3}}. Sua referência é {{4}}.",
            "example":{"body_text":[["Ana","12/2026","Associação Exemplo","ABC"]]}},
           {"type":"BUTTONS","buttons":[{"type":"QUICK_REPLY","text":"Entendi"}]},
           {"type":"FOOTER","text":"Atendimento"}]}
        """;
    internal const string ModeloNomeado = """
        {"name":"aviso_contato","language":"pt_BR","status":"APPROVED","category":"MARKETING",
         "parameter_format":"NAMED","id":"102","components":[
           {"type":"HEADER","format":"TEXT","text":"Olá, {{nome_cliente}}",
            "example":{"header_text_named_params":[{"param_name":"nome_cliente","example":"Ana"}]}},
           {"type":"BODY","text":"{{nome_assessor}} informa: {{nome_seguro}}, {{data_vencimento}}, {{valor_parcela}}."}]}
        """;

    [Fact]
    public void LeCsvUtf8ComVirgulasAspasEQuebrasDeLinha()
    {
        using var arquivo = Csv((Canal, ModeloPosicional), (OutroCanal, ModeloNomeado));
        var (templates, ignorados) = WhatsAppTemplateCsv.Ler(arquivo);

        Assert.Equal(0, ignorados);
        Assert.Collection(templates, posicional =>
        {
            Assert.Equal(NomePadrao, posicional.Nome);
            Assert.Equal("101", posicional.IdExterno);
            Assert.Equal(5, posicional.Ordem);
            Assert.Equal("Aviso de parcela", posicional.Cabecalho);
            Assert.Equal("Atendimento", posicional.Rodape);
            Assert.Contains("QUICK_REPLY", posicional.Botoes);
            Assert.Equal(new[] { "nome_cliente", "parcela", "seguro", null }, posicional.Variaveis.Select(v => v.CampoPadrao));
            Assert.Equal("ABC", posicional.Variaveis[3].Exemplo);
        }, nomeado =>
        {
            Assert.Equal(OutroCanal, nomeado.Canal);
            Assert.Equal(new[] { "nome_cliente", "nome_operador", "seguro", "parcela", null },
                nomeado.Variaveis.Select(v => v.CampoPadrao));
            Assert.Equal("header", nomeado.Variaveis[0].Componente);
            Assert.Equal("Ana", nomeado.Variaveis[0].Exemplo);
        });
    }

    [Fact]
    public void ContaLinhasInvalidasOuDuplicadasAceitandoMesmoNomeEmOutroCanal()
    {
        using var arquivo = Csv((Canal, ModeloPosicional), (Canal, ModeloPosicional),
            (Canal, "{"), (OutroCanal, ModeloPosicional), ("inválido", ModeloNomeado),
            (OutroCanal, ModeloNomeado.Replace("\"TEXT\"", "\"IMAGE\"", StringComparison.Ordinal)));

        var (templates, ignorados) = WhatsAppTemplateCsv.Ler(arquivo);
        Assert.Equal(2, templates.Count);
        Assert.Equal(4, ignorados);
    }

    [Fact]
    public async Task ImportacaoSemModelosDoCanalConfiguradoInformaMotivoEContaIgnorados()
    {
        await using var conexao = new NpgsqlConnection();
        using var arquivo = Csv((OutroCanal, ModeloPosicional), (OutroCanal, ModeloNomeado));

        var resultado = await WhatsAppCatalogoTemplates.ImportarAsync(conexao, arquivo, Canal, default);

        Assert.Equal(0, resultado.Inseridos);
        Assert.Equal(0, resultado.Atualizados);
        Assert.Equal(2, resultado.Ignorados);
        Assert.Contains($"canal configurado ({Canal})", resultado.Mensagem);
    }

    [Fact]
    public void RejeitaCabecalhoCsvSemColunasObrigatorias()
    {
        using var arquivo = new MemoryStream("nome;canal\nmodelo;551100000000"u8.ToArray());
        Assert.Throws<ArgumentException>(() => WhatsAppTemplateCsv.Ler(arquivo));
    }

    [Fact]
    public void UsaChavesPosicionaisEExigeValorParaCampoSemPadrao()
    {
        var modelo = LerModelo(ModeloPosicional);
        var dados = new WhatsAppTemplateDados("Ana", "Lia", "12/2026", "Associação Exemplo");
        var previa = WhatsAppTemplateMensagem.Montar(modelo, dados, WhatsAppTemplateMensagem.ValidarSobrescritas(modelo,
            new Dictionary<string, string?> { ["4"] = "  " }));
        Assert.Contains("{{4}}", previa.Mensagem);
        var erro = Assert.Throws<ArgumentException>(() => WhatsAppTemplateMensagem.ExigirVariaveisPreenchidas(
            previa.Variaveis.Where(v => string.IsNullOrWhiteSpace(v.Value)).Select(v => v.Key).ToArray()));
        Assert.Contains("4", erro.Message);

        var valores = WhatsAppTemplateMensagem.ValidarSobrescritas(modelo, new Dictionary<string, string?> { ["4"] = " ABC " });
        var final = WhatsAppTemplateMensagem.Montar(modelo, dados, valores);
        Assert.Equal(new[] { "1", "2", "3", "4" }, final.Variaveis.Keys);
        Assert.Equal("Aviso de parcela\n\nOlá, Ana! Parcela 12/2026. Seguro Associação Exemplo. Sua referência é ABC.", final.Mensagem);
    }

    [Fact]
    public void UsaChavesNomeadasEMesmaSobrescritaParaDestinatariosDiferentes()
    {
        var modelo = LerModelo(ModeloNomeado);
        var valores = WhatsAppTemplateMensagem.ValidarSobrescritas(modelo,
            new Dictionary<string, string?> { ["valor_parcela"] = "R$ 55,00", ["nome_assessor"] = "Bia" });
        var ana = WhatsAppTemplateMensagem.Montar(modelo, new("Ana", "Lia", "12/2026", "Seguro padrão"), valores);
        var caio = WhatsAppTemplateMensagem.Montar(modelo, new("Caio", "Lia", "01/2027", "Associação B"), valores);

        Assert.Equal("Olá, Ana\n\nBia informa: Seguro padrão, 12/2026, R$ 55,00.", ana.Mensagem);
        Assert.Equal("Olá, Caio\n\nBia informa: Associação B, 01/2027, R$ 55,00.", caio.Mensagem);
        Assert.Equal("Ana", ana.Variaveis["nome_cliente"]);
        Assert.Equal("R$ 55,00", caio.Variaveis["valor_parcela"]);
        var semSobrescrita = WhatsAppTemplateMensagem.Montar(modelo, new("Ana", "Lia", "12/2026", "Seguro padrão"),
            new Dictionary<string, string>());
        Assert.Equal("Lia", semSobrescrita.Variaveis["nome_assessor"]);
    }

    [Theory]
    [InlineData("contato_simples", "POSITIONAL", "2", null)]
    [InlineData("contato_simples", "NAMED", "nome_usuario", "nome_operador")]
    [InlineData("contato_simples", "NAMED", "estipulante", "seguro")]
    [InlineData("contato_simples", "NAMED", "nome_estipulante", "seguro")]
    [InlineData("contato_simples", "NAMED", "apresentacao", null)]
    public void MapeiaCamposSemInventarValores(string nome, string formato, string chave, string? esperado) =>
        Assert.Equal(esperado, WhatsAppTemplateMensagem.CampoPadrao(nome, formato, chave));

    [Fact]
    public void ResolveCatalogoJaImportadoEPreencheDadosNoModeloEscolhido()
    {
        const string corpo = "Olá, {{1}}. Sua parcela {{2}} de cobertura do seu seguro {{3}}. Sou {{4}}.";
        const string json = """
            [{"chave":"1","componente":"body","campoPadrao":"nome_cliente"},
             {"chave":"2","componente":"body","campoPadrao":null},
             {"chave":"3","componente":"body","campoPadrao":null},
             {"chave":"4","componente":"body","campoPadrao":null}]
            """;
        var variaveis = WhatsAppCatalogoTemplates.ResolverVariaveis("aviso_de_cobertura", "POSITIONAL", null, corpo, json);
        var modelo = LerModelo(ModeloPosicional) with { Nome = "aviso_de_cobertura", Cabecalho = null, Corpo = corpo, Variaveis = variaveis };

        var resultado = WhatsAppTemplateMensagem.Montar(modelo, new("Ana", "Lia", "10 e 11/26", "Postales"),
            new Dictionary<string, string>());

        Assert.Equal("Olá, Ana. Sua parcela 10 e 11/26 de cobertura do seu seguro Postales. Sou Lia.", resultado.Mensagem);
        Assert.All(resultado.Variaveis.Values, valor => Assert.False(string.IsNullOrWhiteSpace(valor)));
    }

    [Theory]
    [InlineData("Sobre {{2}}", "11/2026", "parcela")]
    [InlineData("Sobre {{2}}", "12/01", null)]
    [InlineData("Sobre {{2}}", "R$ 15,00", null)]
    [InlineData("Valor da parcela {{2}}", "11/2026", null)]
    [InlineData("Seu código é {{2}}", null, null)]
    [InlineData("Sua parcela {{2}} e seu seguro {{2}}", null, null)]
    public void InfereCamposPosicionaisSomenteComSinalClaro(string corpo, string? exemplo, string? esperado) =>
        Assert.Equal(esperado, WhatsAppTemplateMensagem.CampoPadrao("outro_modelo", "POSITIONAL", "2", corpo, exemplo));

    [Fact]
    public void DataVencimentoMantemCompetenciasEPermiteSobrescritaMaior()
    {
        var modelo = LerModelo(ModeloNomeado);
        var ajustadas = WhatsAppTemplateMensagem.ValidarSobrescritas(modelo,
            new Dictionary<string, string?> { ["data_vencimento"] = "09, 10 e 11/26" });
        var mensagem = WhatsAppTemplateMensagem.Montar(modelo, new("Ana", "Lia", "10 e 11/26", "Postales"), ajustadas);
        Assert.Equal("09, 10 e 11/26", mensagem.Variaveis["data_vencimento"]);
    }

    [Fact]
    public void RejeitaVariavelInexistenteOuAcimaDoLimite()
    {
        var modelo = LerModelo(ModeloNomeado);
        Assert.Throws<ArgumentException>(() => WhatsAppTemplateMensagem.ValidarSobrescritas(modelo,
            new Dictionary<string, string?> { ["1"] = "Engano" }));
        Assert.Throws<ArgumentException>(() => WhatsAppTemplateMensagem.ValidarSobrescritas(modelo,
            new Dictionary<string, string?> { ["data_vencimento"] = new string('1', 61) }));
    }

    [Theory]
    [InlineData(OutroCanal, true, "outro canal")]
    [InlineData(Canal, false, "inativo")]
    public void RejeitaTemplateNaoDisponivel(string canal, bool ativo, string motivo) =>
        Assert.Contains(motivo, Assert.Throws<ArgumentException>(() =>
            WhatsAppCatalogoTemplates.ValidarDisponibilidade(Canal, canal, ativo)).Message);

    internal static MemoryStream Csv(params (string Canal, string Json)[] linhas)
    {
        var csv = new StringBuilder("id,json_template,categoria,nome,canal,ordem,created_at,updated_at\r\n");
        foreach (var (canal, json) in linhas)
            csv.Append("x,\"").Append(json.Replace("\"", "\"\"")).Append("\",,ignorado,")
                .Append(canal).Append(",5,,\r\n");
        return new MemoryStream(Encoding.UTF8.GetBytes(csv.ToString()));
    }

    private static WhatsAppTemplateDto LerModelo(string json)
    {
        using var csv = Csv((Canal, json));
        var fonte = Assert.Single(WhatsAppTemplateCsv.Ler(csv).Templates);
        return new(null, fonte.Nome, fonte.Canal, fonte.Idioma, fonte.Categoria, fonte.ParameterFormat,
            fonte.Cabecalho, fonte.Corpo, fonte.Rodape, fonte.Variaveis, false);
    }
}
