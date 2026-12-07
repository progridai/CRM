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
        var nova = CriarMensagem(199, "usuario", new string('á', 16_000));
        nova.Anexos.Add(new SuporteAnexo
        {
            MensagemId = nova.Id, Nome = "relatório.pdf", Tipo = "application/pdf", Tamanho = 6,
            Conteudo = [1, 2, 3, 4, 5, 6], TokenPublico = "token-de-teste"
        });
        var opcoes = new SuporteOpcoes { PayloadMaxBytes = 48_000 };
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

        Assert.InRange(envio.Json.Length, 1, opcoes.PayloadMaxBytes);
        var textoJson = Encoding.UTF8.GetString(envio.Json);
        Assert.Contains("João", textoJson);
        Assert.Contains("ááá", textoJson);
        Assert.DoesNotContain("\\u00E1", textoJson);
        Assert.DoesNotContain("AQIDBAUG", textoJson);
        using var doc = JsonDocument.Parse(envio.Json);
        var anexo = Assert.Single(doc.RootElement.GetProperty("mensagens")[9].GetProperty("anexos").EnumerateArray());
        Assert.Equal(new[] { "id", "nome", "tipo", "tamanho", "url", "urlPublica" },
            anexo.EnumerateObject().Select(p => p.Name));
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

    [Fact]
    public void ReduzContextoPorBytesAntesDeTruncarNova()
    {
        var antigas = Enumerable.Range(0, 8).Select(i => CriarMensagem(i, "usuario", new string('ç', 1_500))).ToArray();
        var resposta = CriarMensagem(8, "assistente", new string('à', 1_500));
        var nova = CriarMensagem(9, "usuario", new string('é', 430));
        var opcoes = new SuporteOpcoes { PayloadMaxBytes = 1_550 };
        var envio = Criar(nova, [.. antigas, resposta, nova], 10, opcoes);

        using var doc = JsonDocument.Parse(envio.Json);
        Assert.InRange(envio.Json.Length, 1, opcoes.PayloadMaxBytes);
        Assert.True(envio.Payload.HistoricoParcial);
        Assert.True(envio.Payload.MensagensEnviadas < 10);
        Assert.Contains(envio.Payload.Mensagens, m => m.Id == resposta.Id);
        Assert.Equal(nova.Texto, envio.Payload.Mensagens[^1].Texto);
        Assert.False(envio.Payload.Mensagens[^1].TextoTruncado);
    }

    [Fact]
    public void TruncaNovaSomenteAteCaberMesmoComCaracteresMultibyte()
    {
        var resposta = CriarMensagem(1, "assistente", "OK");
        var nova = CriarMensagem(2, "usuario", string.Concat(Enumerable.Repeat("á😀", 1_000)));
        var opcoes = new SuporteOpcoes { PayloadMaxBytes = 1_400 };
        var envio = Criar(nova, [resposta, nova], 2, opcoes);

        using var doc = JsonDocument.Parse(envio.Json);
        Assert.InRange(envio.Json.Length, 1_388, opcoes.PayloadMaxBytes);
        Assert.True(envio.Payload.HistoricoParcial);
        Assert.Equal(2, envio.Payload.MensagensEnviadas);
        var textoNova = envio.Payload.Mensagens[^1];
        Assert.True(textoNova.TextoTruncado);
        Assert.EndsWith("… [truncado]", textoNova.Texto);
        Assert.DoesNotContain('�', textoNova.Texto);
    }

    [Fact]
    public void SinalizaQuandoNemDadosObrigatoriosCabem()
    {
        var nova = CriarMensagem(0, "usuario", "Olá");
        Assert.Throws<SuportePayloadExcedeLimiteException>(() =>
            Criar(nova, [nova], 1, new SuporteOpcoes { PayloadMaxBytes = 80 }));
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
