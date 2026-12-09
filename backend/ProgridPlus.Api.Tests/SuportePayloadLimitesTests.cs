using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Suporte;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SuportePayloadLimitesTests
{
    private readonly SuporteConversa _conversa = new()
    {
        UsuarioId = "pessoa", UsuarioNome = "João", UsuarioEmail = "teste@example.test", Modo = "relato"
    };

    [Fact]
    public void LimitaHistoricoDeDuzentasMensagensPreservandoNovaRespostaEPendencias()
    {
        var antigas = Enumerable.Range(0, 195)
            .Select(i => CriarMensagem(i, i % 2 == 0 ? "usuario" : "assistente", "Mensagem antiga."))
            .ToList();
        var resposta = CriarMensagem(195, "assistente", new string('â', 4_000));
        var pendentes = Enumerable.Range(196, 3).Select(i => CriarMensagem(i, "usuario", $"Questão {i}")).ToArray();
        var nova = CriarMensagem(199, "usuario", "Não consigo concluir a operação, segue o relatório.");
        nova.Anexos.Add(new SuporteAnexo
        {
            MensagemId = nova.Id, Nome = "relatório.pdf", Tipo = "application/pdf", Tamanho = 6,
            Conteudo = [1, 2, 3, 4, 5, 6], TokenPublico = "token-de-teste"
        });
        var opcoes = new SuporteOpcoes();
        var envio = Criar(nova, [nova, .. pendentes.Reverse(), resposta, .. antigas.AsEnumerable().Reverse()], 200, opcoes);

        Assert.Equal(200, envio.Payload.TotalMensagens);
        Assert.Equal(10, envio.Payload.MensagensEnviadas);
        Assert.True(envio.Payload.HistoricoParcial);
        Assert.Equal(nova.Id, envio.Payload.Mensagens[^1].Id);
        Assert.Equal(nova.Texto, envio.Payload.Mensagens[^1].Texto);
        Assert.False(envio.Payload.Mensagens[^1].TextoTruncado);
        Assert.Equal(pendentes.Select(m => m.Id), envio.Payload.Mensagens[^4..^1].Select(m => m.Id));
        var respostaEnviada = Assert.Single(envio.Payload.Mensagens, m => m.Id == resposta.Id);
        Assert.True(respostaEnviada.TextoTruncado);
        Assert.EndsWith("… [truncado]", respostaEnviada.Texto);
        Assert.Equal(opcoes.TextoHistoricoMaxChars, respostaEnviada.Texto.Length);

        Assert.Equal(6_000, opcoes.PayloadMaxBytes);
        Assert.Equal(400, opcoes.TextoHistoricoMaxChars);
        Assert.InRange(envio.Json.Length, 1, opcoes.PayloadMaxBytes);

        // Simula o receptor que só lê os primeiros 8 KiB.
        var prefixo = envio.Json.AsMemory(0, Math.Min(8_192, envio.Json.Length));
        var textoJson = Encoding.UTF8.GetString(prefixo.Span);
        Assert.Contains("João", textoJson);
        Assert.Contains(nova.Texto, textoJson);
        Assert.DoesNotContain("\\u00", textoJson);
        Assert.DoesNotContain("AQIDBAUG", textoJson);
        using var doc = JsonDocument.Parse(prefixo);
        var objeto = doc.RootElement;
        Assert.Equal(new[] { "conversaId", "mensagemId", "modo", "usuario", "tela", "versao", "callbackUrl",
                "totalMensagens", "mensagensEnviadas", "historicoParcial", "mensagemNova", "mensagens" },
            objeto.EnumerateObject().Select(p => p.Name));
        Assert.True(prefixo.Span.IndexOf("\"mensagemNova\":"u8) < prefixo.Span.IndexOf("\"mensagens\":"u8));
        Assert.InRange(envio.MedirBytesEssenciais(), 1, 8_192);
        var novaJson = objeto.GetProperty("mensagemNova");
        Assert.Equal(new[] { "id", "autor", "texto", "criadoEm", "anexos" },
            novaJson.EnumerateObject().Select(p => p.Name));
        Assert.Equal(nova.Texto, novaJson.GetProperty("texto").GetString());
        Assert.Equal(200, objeto.GetProperty("totalMensagens").GetInt32());
        Assert.Equal(10, objeto.GetProperty("mensagensEnviadas").GetInt32());
        Assert.True(objeto.GetProperty("historicoParcial").GetBoolean());
        var anexo = Assert.Single(novaJson.GetProperty("anexos").EnumerateArray());
        Assert.Equal(new[] { "id", "nome", "tipo", "tamanho", "url", "urlPublica" },
            anexo.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public void ReceptorQueSoLeOitoKiBRecebeJsonInteiroComHistoricoGrande()
    {
        var antigas = Enumerable.Range(0, 199)
            .Select(i => CriarMensagem(i, i % 2 == 0 ? "usuario" : "assistente", new string('ç', 1_500))).ToArray();
        var nova = CriarMensagem(199, "usuario", "Ainda não consegui finalizar a operação. Podem verificar?");
        var opcoes = new SuporteOpcoes();
        var envio = Criar(nova, [.. antigas, nova], 200, opcoes);
        var recebido = envio.Json.AsMemory(0, Math.Min(envio.Json.Length, 8_192));

        Assert.InRange(envio.Json.Length, 1, 6_000);
        using var documento = JsonDocument.Parse(recebido);
        var payload = documento.RootElement;
        Assert.Equal(nova.Texto, payload.GetProperty("mensagemNova").GetProperty("texto").GetString());
        Assert.Equal(200, payload.GetProperty("totalMensagens").GetInt32());
        Assert.Equal(envio.Payload.Mensagens.Length, payload.GetProperty("mensagensEnviadas").GetInt32());
        Assert.True(payload.GetProperty("historicoParcial").GetBoolean());
        Assert.Contains(envio.Payload.Mensagens, m => m.Id == antigas[^2].Id);
        Assert.Equal(nova.Id, envio.Payload.Mensagens[^1].Id);
    }

    [Fact]
    public void PreservaBlocoPendenteMesmoQuandoUltrapassaQuantidadeDeContextoConfigurada()
    {
        var resposta = CriarMensagem(1, "assistente", "Resposta");
        var pendentes = Enumerable.Range(2, 12).Select(i => CriarMensagem(i, "usuario", "Complemento")).ToArray();
        var nova = CriarMensagem(14, "usuario", "Nova");
        var envio = Criar(nova, [resposta, .. pendentes, nova], 14, new SuporteOpcoes());
        Assert.Equal(14, envio.Payload.MensagensEnviadas);
        Assert.False(envio.Payload.HistoricoParcial);
    }

    [Theory]
    [InlineData(1_720, false)]
    [InlineData(1_900, true)]
    public void EncolheCopiaLegadaEContextoPreservandoNovaEResposta(int limite, bool cabePendencia)
    {
        var antigas = Enumerable.Range(0, 6)
            .Select(i => CriarMensagem(i, "usuario", new string('ç', 1_500))).ToArray();
        var resposta = CriarMensagem(6, "assistente", "Orientação enviada.");
        var pendente = CriarMensagem(7, "usuario", "Informação pendente.");
        var nova = CriarMensagem(8, "usuario", new string('é', 430));
        var opcoes = new SuporteOpcoes { PayloadMaxBytes = limite };
        var envio = Criar(nova, [.. antigas, resposta, pendente, nova], 9, opcoes);

        using var doc = JsonDocument.Parse(envio.Json);
        Assert.InRange(envio.Json.Length, 1, opcoes.PayloadMaxBytes);
        Assert.True(envio.Payload.HistoricoParcial);
        Assert.Equal(9, envio.Payload.TotalMensagens);
        Assert.Equal(envio.Payload.Mensagens.Length, envio.Payload.MensagensEnviadas);
        Assert.True(envio.Payload.MensagensEnviadas < 9);
        Assert.Contains(envio.Payload.Mensagens, m => m.Id == resposta.Id && m.Texto == resposta.Texto);
        Assert.Equal(cabePendencia, envio.Payload.Mensagens.Any(m => m.Id == pendente.Id));
        Assert.Equal(nova.Texto, envio.Payload.MensagemNova.Texto);
        Assert.Equal(nova.Id, envio.Payload.Mensagens[^1].Id);
        Assert.Equal("[texto completo em mensagemNova]", envio.Payload.Mensagens[^1].Texto);
        Assert.True(envio.Payload.Mensagens[^1].TextoTruncado);
    }

    [Theory]
    [InlineData(16_000, false)]
    [InlineData(16_001, true)]
    public void EnviaNovidadeAcentuadaAcimaDoOrcamentoSemHistorico(int caracteres, bool truncada)
    {
        var resposta = CriarMensagem(1, "assistente", "OK");
        var nova = CriarMensagem(2, "usuario", new string('á', caracteres));
        var opcoes = new SuporteOpcoes();
        var envio = Criar(nova, [resposta, nova], 2, opcoes);

        using var doc = JsonDocument.Parse(envio.Json);
        var json = doc.RootElement;
        Assert.True(envio.Json.Length > opcoes.PayloadMaxBytes);
        Assert.Equal(2, json.GetProperty("totalMensagens").GetInt32());
        Assert.Equal(0, json.GetProperty("mensagensEnviadas").GetInt32());
        Assert.True(json.GetProperty("historicoParcial").GetBoolean());
        Assert.Empty(json.GetProperty("mensagens").EnumerateArray());
        var texto = json.GetProperty("mensagemNova").GetProperty("texto").GetString();
        Assert.NotNull(texto);
        if (truncada)
        {
            Assert.EndsWith("… [truncado]", texto);
            Assert.Equal(opcoes.TextoNovaMaxChars, texto.Length);
        }
        else
        {
            Assert.Equal(nova.Texto, texto);
        }

        var posicaoHistorico = envio.Json.AsSpan().IndexOf(",\"mensagens\":"u8);
        Assert.Equal(posicaoHistorico, envio.MedirBytesEssenciais());
    }

    [Theory]
    [InlineData(80)]
    [InlineData(0)]
    public void AindaEnviaQuandoMetadadosExcedemLimiteConfigurado(int limite)
    {
        var nova = CriarMensagem(0, "usuario", "Olá");
        var envio = Criar(nova, [nova], 1, new SuporteOpcoes { PayloadMaxBytes = limite });
        Assert.Equal("Olá", envio.Payload.MensagemNova.Texto);
        Assert.Empty(envio.Payload.Mensagens);
        Assert.True(envio.Payload.HistoricoParcial);
        Assert.True(envio.Json.Length > limite);
    }

    [Fact]
    public void MantemTetoQuandoSoAMensagemPrincipalCabe()
    {
        var nova = CriarMensagem(0, "usuario", new string('a', 400));
        var limite = Criar(nova, [nova], 1, new SuporteOpcoes { PayloadMaxBytes = 0 }).Json.Length;
        var envio = Criar(nova, [nova], 1, new SuporteOpcoes { PayloadMaxBytes = limite });

        Assert.Equal(nova.Texto, envio.Payload.MensagemNova.Texto);
        Assert.Empty(envio.Payload.Mensagens);
        Assert.Equal(limite, envio.Json.Length);
    }

    [Fact]
    public void ConsultasDeContextoGeramSqlComOrdemPorDataEIdSemAbrirConexao()
    {
        using var db = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseNpgsql("Host=localhost;Database=teste_sem_conexao").Options);
        var mensagens = db.Set<SuporteMensagem>().Where(m => m.ConversaId == _conversa.Id);
        var agora = DateTime.UtcNow;
        var id = Guid.NewGuid();
        var sql = SuporteWebhookServico.PosterioresA(SuporteWebhookServico.AnterioresA(mensagens, agora, id), agora, id)
            .OrderByDescending(m => m.CriadoEm).ThenByDescending(m => m.Id).Take(10)
            .Select(SuporteMensagemDto.Projetar).ToQueryString();

        Assert.Contains("(s.criado_em, s.id) <", sql);
        Assert.Contains("(s.criado_em, s.id) >", sql);
        Assert.Contains("LIMIT", sql);
        Assert.DoesNotContain("conteudo", sql);
    }

    private SuporteMensagem CriarMensagem(int minuto, string autor, string texto) => new()
    {
        ConversaId = _conversa.Id, Autor = autor, Texto = texto,
        CriadoEm = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc).AddMinutes(minuto)
    };

    private SuporteWebhookEnvio Criar(SuporteMensagem nova, IEnumerable<SuporteMensagem> historico, int total,
        SuporteOpcoes opcoes) =>
        SuportePayloadBuilder.Criar(_conversa, nova, new("https://crm.example.test", "teste", []),
            historico.Select(SuporteMensagemDto.DeEntidade), total, opcoes);
}
