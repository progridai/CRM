using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Suporte;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SuporteTests
{
    [Theory]
    [InlineData("Bearer chave-teste", "chave-teste", 200)]
    [InlineData("bearer chave-teste", "chave-teste", 200)]
    [InlineData("Bearer chave-errada", "chave-teste", 401)]
    [InlineData("Basic chave-teste", "chave-teste", 401)]
    [InlineData(null, "chave-teste", 401)]
    [InlineData("Bearer", "chave-teste", 401)]
    [InlineData("Bearer chave-teste", null, 503)]
    [InlineData(null, " ", 503)]
    public void ValidaBearer(string? authorization, string? chave, int esperado) =>
        Assert.Equal(esperado, SuporteBearer.Validar(authorization, chave));

    [Fact]
    public async Task CriaPayloadComUrlsAbsolutasECopiaLegadaDaNovaNoFim()
    {
        var conversa = new SuporteConversa
        {
            UsuarioId = "sub-teste", UsuarioNome = "Pessoa", UsuarioEmail = "sac@example.test", Modo = "relato"
        };
        var inicio = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
        var mensagem = new SuporteMensagem
        {
            ConversaId = conversa.Id, Autor = "usuario", Texto = "Erro ao salvar", Tela = "/negocios", CriadoEm = inicio
        };
        var token = SuporteAnexos.GerarTokenPublico();
        mensagem.Anexos.Add(new SuporteAnexo
        {
            MensagemId = mensagem.Id, Nome = "print.png", Tipo = "image/png", Tamanho = 5, Conteudo = new byte[5],
            TokenPublico = token
        });
        var resposta = new SuporteMensagem
        {
            ConversaId = conversa.Id, Autor = "assistente", Texto = "Entendido.", CriadoEm = inicio.AddSeconds(5)
        };
        var contexto = new SuporteContextoEnvio("https://crm.example.test/", "2026.12", ["admin"]);
        var envio = SuportePayloadBuilder.Criar(conversa, mensagem, contexto,
            [SuporteMensagemDto.DeEntidade(resposta), SuporteMensagemDto.DeEntidade(mensagem)], 2, new SuporteOpcoes());
        var payload = envio.Payload;

        Assert.Equal(conversa.Id, payload.ConversaId);
        Assert.Equal(mensagem.Id, payload.MensagemId);
        Assert.Equal("relato", payload.Modo);
        Assert.Equal("/negocios", payload.Tela);
        Assert.Equal("2026.12", payload.Versao);
        Assert.Equal("sub-teste", payload.Usuario.Id);
        Assert.Equal(["admin"], payload.Usuario.Perfil);
        Assert.Equal("https://crm.example.test/api/suporte/respostas", payload.CallbackUrl);
        Assert.Equal([resposta.Id, mensagem.Id], payload.Mensagens.Select(m => m.Id));
        Assert.Equal(mensagem.Id, payload.MensagemNova.Id);
        Assert.Equal(mensagem.Texto, payload.MensagemNova.Texto);
        Assert.Equal(mensagem.Texto, payload.Mensagens[^1].Texto);
        Assert.False(payload.Mensagens[^1].TextoTruncado);
        var anexo = Assert.Single(payload.MensagemNova.Anexos);
        Assert.Equal($"https://crm.example.test/api/suporte/anexos/{anexo.Id}/assistente", anexo.Url);
        Assert.True(Uri.IsWellFormedUriString(anexo.Url, UriKind.Absolute));
        Assert.Equal($"https://crm.example.test/api/suporte/anexos/publico/{token}", anexo.UrlPublica);
        Assert.True(Uri.IsWellFormedUriString(anexo.UrlPublica, UriKind.Absolute));

        using var conteudo = envio.CriarConteudo();
        Assert.Equal("application/json; charset=utf-8", conteudo.Headers.ContentType?.ToString());
        Assert.Equal(envio.Json.Length, conteudo.Headers.ContentLength);
        Assert.Equal(envio.Json, await conteudo.ReadAsByteArrayAsync());
        using var documento = JsonDocument.Parse(envio.Json);
        var json = documento.RootElement;
        Assert.Equal(2, json.GetProperty("totalMensagens").GetInt32());
        Assert.Equal(2, json.GetProperty("mensagensEnviadas").GetInt32());
        Assert.False(json.GetProperty("historicoParcial").GetBoolean());
        Assert.Equal(payload.CallbackUrl, json.GetProperty("callbackUrl").GetString());
        Assert.Equal(inicio, json.GetProperty("mensagens")[1].GetProperty("criadoEm").GetDateTime());
        Assert.Equal(anexo.UrlPublica, json.GetProperty("mensagens")[1].GetProperty("anexos")[0].GetProperty("urlPublica").GetString());

        var mensagemHttp = JsonSerializer.SerializeToElement(SuporteMensagemDto.DeEntidade(mensagem), JsonSerializerOptions.Web);
        Assert.False(mensagemHttp.GetProperty("anexos")[0].TryGetProperty("tokenPublico", out _));
    }

    [Fact]
    public void GeraTokenPublicoDe32BytesSemPadding()
    {
        var token = SuporteAnexos.GerarTokenPublico();
        Assert.True(SuporteAnexos.TokenPublicoValido(token));
        Assert.Equal(32, WebEncoders.Base64UrlDecode(token).Length);
        Assert.DoesNotContain('=', token);
        Assert.NotEqual(token, SuporteAnexos.GerarTokenPublico());
    }

    [Theory]
    [InlineData("curto")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    public async Task AnexoPublicoComTokenInvalidoRetorna404SemAutenticacao(string token)
    {
        await using var app = await IniciarApiTeste();
        using var client = app.GetTestClient();
        using var response = await client.GetAsync($"/api/suporte/anexos/publico/{Uri.EscapeDataString(token)}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RespostaComChaveErradaRetorna401AntesDeLerCorpo()
    {
        await using var app = await IniciarApiTeste();
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "errada");
        using var content = new StringContent("{", System.Text.Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/api/suporte/respostas", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<WebApplication> IniciarApiTeste()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(SuporteController).Assembly);
        builder.Services.AddDbContext<CrmDbContext>();
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorization(opcoes =>
            opcoes.AddPolicy("CrmAcesso", policy => policy.RequireAuthenticatedUser()));
        builder.Configuration["Suporte:CallbackKey"] = "chave-teste";
        builder.Services.Configure<SuporteOpcoes>(builder.Configuration.GetSection("Suporte"));
        var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    [Fact]
    public void ModeloCrmNaoTemAlteracoesPendentes()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseNpgsql("Host=localhost;Database=crm_teste")
            .Options;
        using var db = new CrmDbContext(options);

        Assert.False(db.Database.HasPendingModelChanges());
    }
}
