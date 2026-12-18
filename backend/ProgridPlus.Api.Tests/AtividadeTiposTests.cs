using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Negocios;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class AtividadeTiposTests
{
    private const string Tipos = "/api/atividade-tipos";
    private const string Atalhos = "/api/atividadesrapidas";

    [Fact]
    public async Task PermissoesListagemEProtecaoPelosEndpoints()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<CrmDbContext>(opcoes => opcoes.UseInMemoryDatabase("tipos-atividade-teste"));
        builder.Services.AddScoped<AtividadeTipoServico>();
        // Os atalhos proibidos são rejeitados antes de resolver os serviços que acessam o PostgreSQL.
        builder.Services.AddControllers().AddApplicationPart(typeof(AtividadeTiposController).Assembly);
        builder.Services.AddAuthentication("teste").AddScheme<AuthenticationSchemeOptions, AuthTeste>("teste", _ => { });
        builder.Services.AddAuthorization(opcoes =>
        {
            opcoes.AddPolicy("CrmAcesso", policy => policy.RequireAuthenticatedUser());
            opcoes.AddPolicy("Administrador", policy => policy.RequireAuthenticatedUser().RequireRole("admin"));
        });
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            db.AddRange(
                new AtividadeTipo { PublicId = Guid.NewGuid(), Codigo = "sistema", Nome = "Sistema", Sistema = true, Protegido = true },
                new AtividadeTipo { PublicId = Guid.NewGuid(), Codigo = "sms", Nome = "SMS", Protegido = true },
                new AtividadeTipo { PublicId = Guid.NewGuid(), Codigo = "email", Nome = "E-mail", Protegido = true, Ativo = false });
            await db.SaveChangesAsync();
        }

        await app.StartAsync();
        using var anonimo = app.GetTestClient();
        using var usuario = Cliente(app, "usuario");
        using var admin = Cliente(app, "admin");
        var dados = new SalvarAtividadeTipoCommand("  Revisão Jurídica  ", "tarefa", "roxo");
        var item = $"{Tipos}/{Guid.NewGuid()}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Tipos)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.GetAsync(Tipos + "/todos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.PostAsJsonAsync(Tipos, dados)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.PutAsJsonAsync(item, dados)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.PatchAsJsonAsync(item + "/status", new { ativo = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.DeleteAsync(item)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.PostAsJsonAsync(Atalhos, new SalvarAtividadeAtalhoCommand())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.PutAsJsonAsync($"{Atalhos}/{Guid.NewGuid()}", new SalvarAtividadeAtalhoCommand())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.DeleteAsync($"{Atalhos}/{Guid.NewGuid()}")).StatusCode);

        Assert.DoesNotContain(await Listar(usuario, Tipos), tipo => tipo.Codigo == "email");
        var todos = await Listar(admin, Tipos + "/todos");
        Assert.Contains(todos, tipo => tipo.Codigo == "email" && !tipo.Ativo);
        var sistema = Assert.Single(todos, tipo => tipo.Sistema);
        var sms = Assert.Single(todos, tipo => tipo.Codigo == "sms");
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"{Tipos}/{sms.PublicId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PatchAsJsonAsync($"{Tipos}/{sistema.PublicId}/status", new { ativo = false })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Tipos, dados with { Icone = "invalido" })).StatusCode);

        var resposta = await admin.PostAsJsonAsync(Tipos, dados);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = Assert.IsType<AtividadeTipoDto>(await resposta.Content.ReadFromJsonAsync<AtividadeTipoDto>());
        Assert.Equal("revisao-juridica", criado.Codigo);
        Assert.Equal("Revisão Jurídica", criado.Nome);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(Tipos, dados with { Nome = "Revisao juridica" })).StatusCode);
        item = $"{Tipos}/{criado.PublicId}";
        resposta = await admin.PutAsJsonAsync(item, new { nome = "Análise", icone = "email", cor = "azul", codigo = "sms" });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var editado = Assert.IsType<AtividadeTipoDto>(await resposta.Content.ReadFromJsonAsync<AtividadeTipoDto>());
        Assert.Equal(("revisao-juridica", "Análise", "email", "azul"), (editado.Codigo, editado.Nome, editado.Icone, editado.Cor));
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync(item + "/status", new { ativo = false })).StatusCode);
        Assert.DoesNotContain(await Listar(usuario, Tipos), tipo => tipo.PublicId == criado.PublicId);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync(item + "/status", new { ativo = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(item)).StatusCode);
    }

    [Fact]
    public void ModeloEFIncluiCatalogoESnapshotEstaAtualizado()
    {
        using var db = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseNpgsql("Host=localhost;Database=teste").Options);
        Assert.Contains("20261217180000_CriarTiposAtividade", db.Database.GetMigrations());
        Assert.False(db.Database.HasPendingModelChanges());
        var entidade = db.Model.FindEntityType(typeof(AtividadeTipo));
        Assert.Equal("crm", entidade?.GetSchema());
        Assert.Equal("atividade_tipo", entidade?.GetTableName());
    }

    private static async Task<AtividadeTipoDto[]> Listar(HttpClient cliente, string rota) =>
        (await cliente.GetFromJsonAsync<AtividadeTipoDto[]>(rota))!;

    private static HttpClient Cliente(WebApplication app, string perfil)
    {
        var cliente = app.GetTestClient();
        cliente.DefaultRequestHeaders.Add("X-Perfil", perfil);
        return cliente;
    }

    private sealed class AuthTeste(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var perfil = Request.Headers["X-Perfil"].ToString();
            if (perfil.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
            Context.Items["UsuarioId"] = 1L;
            var identidade = new ClaimsIdentity([new Claim(ClaimTypes.Role, perfil)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidade), Scheme.Name)));
        }
    }
}
