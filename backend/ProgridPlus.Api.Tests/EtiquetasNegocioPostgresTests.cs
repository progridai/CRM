using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Negocios;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class EtiquetasNegocioPostgresTests
{
    internal const string VariavelSocket = "CRM_ETIQUETAS_TEST_PG_SOCKET";
    private const int Porta = 55494;
    private const string Catalogo = "/api/etiquetas-negocio";

    [EtiquetasPostgresLocalFact]
    public async Task MigraEExercitaCatalogoVinculosHistoricoEPermissoesPelaApi()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);

        try
        {
            var contextoOpcoes = new DbContextOptionsBuilder<CrmDbContext>()
                .UseNpgsql(opcoes.ConnectionString, pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm"))
                .Options;
            await using var contexto = new CrmDbContext(contextoOpcoes);
            const string migration = "20261207120000_CriarEtiquetasNegocio";
            const string configuracaoIndicadores = "20261207123000_CriarConfiguracaoIndicadores";
            const string novosPadroes = "20261207130000_AdicionarEtiquetasPadraoNegocio";
            Assert.Contains(migration, contexto.Database.GetMigrations());
            var anteriores = contexto.Database.GetMigrations().TakeWhile(id => id != migration).ToArray();
            await db.ExecuteAsync("""
                CREATE TABLE crm.__efmigrationshistory ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
                INSERT INTO crm.__efmigrationshistory
                SELECT id, '10.0.12' FROM unnest(@anteriores::text[]) AS anterior(id);
                """, new { anteriores });
            await contexto.Database.MigrateAsync();
            var aplicadas = await contexto.Database.GetAppliedMigrationsAsync();
            Assert.Contains(migration, aplicadas);
            Assert.Contains(novosPadroes, aplicadas);
            await using var app = await IniciarAsync(opcoes.ConnectionString);
            using var anonimo = app.GetTestClient();
            using var semAcesso = CriarCliente(app, "sem-acesso");
            using var usuario = CriarCliente(app, "usuario");
            using var admin = CriarCliente(app, "admin");
            var negocio = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio WHERE id = 1");
            var outro = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio WHERE id = 2");
            var vinculo = $"/api/negocios/{negocio}/etiqueta";

            Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Catalogo)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await semAcesso.DeleteAsync(vinculo)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await semAcesso.PutAsJsonAsync(vinculo, new AplicarEtiquetaNegocioCommand(Guid.NewGuid()))).StatusCode);
            var padroes = await ListarCatalogo(usuario);
            Assert.Equal(8, padroes.Length);
            var querCancelar = Assert.Single(padroes, etiqueta => etiqueta.Nome == "Quer cancelar");
            Assert.Equal("rosa", querCancelar.Cor);
            var falecido = Assert.Single(padroes, etiqueta => etiqueta.Nome == "Falecido");
            Assert.Equal("cinza", falecido.Cor);

            var resposta = await usuario.PostAsJsonAsync(Catalogo, new SalvarEtiquetaNegocioCommand("  Em cartório  ", "rosa"));
            Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
            var personalizada = Assert.IsType<EtiquetaNegocioDto>(await resposta.Content.ReadFromJsonAsync<EtiquetaNegocioDto>());
            Assert.Equal("Em cartório", personalizada.Nome);
            var item = $"{Catalogo}/{personalizada.PublicId}";
            Assert.Equal(HttpStatusCode.Conflict, (await usuario.PostAsJsonAsync(Catalogo, new SalvarEtiquetaNegocioCommand("EM CARTORIO", "rosa"))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await usuario.PostAsJsonAsync(Catalogo, new SalvarEtiquetaNegocioCommand("Outra", "invalida"))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await usuario.PutAsJsonAsync(item, new SalvarEtiquetaNegocioCommand("Outra", "rosa"))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await usuario.DeleteAsync(item)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(item, new SalvarEtiquetaNegocioCommand(padroes[0].Nome.ToUpperInvariant(), "rosa"))).StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, await Aplicar(personalizada.PublicId));
            Assert.Equal(HttpStatusCode.NoContent, await Aplicar(personalizada.PublicId));
            var negocios = await ListarNegocios(usuario);
            Assert.Equal(personalizada.PublicId, negocios.Single(n => n.PublicId == negocio).Etiqueta?.PublicId);
            Assert.Null(negocios.Single(n => n.PublicId == outro).Etiqueta);

            var retorno = padroes.Single(e => e.Nome == "Retorno agendado");
            Assert.Equal(HttpStatusCode.NoContent, await Aplicar(retorno.PublicId));
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Catalogo}/{retorno.PublicId}", new SalvarEtiquetaNegocioCommand("Novo retorno", "verde"))).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Catalogo}/{retorno.PublicId}")).StatusCode);
            Assert.DoesNotContain(await ListarCatalogo(usuario), e => e.PublicId == retorno.PublicId);
            var etiquetaMantida = (await ListarNegocios(usuario)).Single(n => n.PublicId == negocio).Etiqueta;
            Assert.Equal("Novo retorno", etiquetaMantida?.Nome);
            Assert.Equal("verde", etiquetaMantida?.Cor);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, await Aplicar(retorno.PublicId));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, await Aplicar(Guid.NewGuid()));
            Assert.Equal(HttpStatusCode.NotFound, (await usuario.DeleteAsync($"/api/negocios/{Guid.NewGuid()}/etiqueta")).StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, (await usuario.DeleteAsync(vinculo)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await usuario.DeleteAsync(vinculo)).StatusCode);
            Assert.Null((await ListarNegocios(usuario)).Single(n => n.PublicId == negocio).Etiqueta);
            var historico = await db.QueryAsync<string>("""
                SELECT descricao FROM crm.negocio_historico
                WHERE negocio_id = 1 AND usuario_id = 1 AND tipo_evento = 'etiqueta_alterada'
                ORDER BY id;
                """);
            Assert.Equal(new[]
            {
                "Etiqueta \"Em cartório\" aplicada.",
                "Etiqueta alterada de \"Em cartório\" para \"Retorno agendado\".",
                "Etiqueta \"Novo retorno\" removida."
            }, historico);
            Assert.Equal(3, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM crm.negocio_historico;"));

            await contexto.Database.MigrateAsync(configuracaoIndicadores);
            Assert.DoesNotContain(novosPadroes, await contexto.Database.GetAppliedMigrationsAsync());
            await db.ExecuteAsync("""
                UPDATE crm.etiqueta_negocio
                SET nome = 'Quér cancelar', nome_normalizado = 'QUER CANCELAR', cor = 'verde'
                WHERE public_id = @PublicId
                """, new { querCancelar.PublicId });
            await contexto.Database.MigrateAsync();
            Assert.Contains(novosPadroes, await contexto.Database.GetAppliedMigrationsAsync());
            var reprocessadas = await ListarCatalogo(usuario);
            Assert.Equal(8, reprocessadas.Length);
            var variante = Assert.Single(reprocessadas, etiqueta => etiqueta.Nome == "Quér cancelar");
            Assert.Equal(querCancelar.PublicId, variante.PublicId);
            Assert.Equal("verde", variante.Cor);
            Assert.DoesNotContain(reprocessadas, etiqueta => etiqueta.Nome == "Quer cancelar");
            Assert.Equal(falecido.PublicId, Assert.Single(reprocessadas, etiqueta => etiqueta.Nome == "Falecido").PublicId);
            await db.ExecuteAsync("DELETE FROM crm.negocio_historico WHERE tipo_evento = 'etiqueta_alterada';");
            await contexto.Database.MigrateAsync(anteriores[^1]);
            Assert.Null(await db.ExecuteScalarAsync<string?>("SELECT to_regclass('crm.etiqueta_negocio')::text"));
            return;

            async Task<HttpStatusCode> Aplicar(Guid etiqueta)
            {
                using var resultado = await usuario.PutAsJsonAsync(vinculo, new AplicarEtiquetaNegocioCommand(etiqueta));
                return resultado.StatusCode;
            }
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    private static async Task<EtiquetaNegocioDto[]> ListarCatalogo(HttpClient client) =>
        (await client.GetFromJsonAsync<EtiquetaNegocioDto[]>(Catalogo))!;

    private static async Task<NegocioListaDto[]> ListarNegocios(HttpClient client) =>
        (await client.GetFromJsonAsync<NegocioListaDto[]>("/api/negocios"))!;

    private static HttpClient CriarCliente(WebApplication app, string perfil)
    {
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Test-Access", perfil);
        return client;
    }

    private static async Task<WebApplication> IniciarAsync(string conexao)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["ConnectionStrings:DefaultConnection"] = conexao;
        builder.Services.AddScoped<EtiquetasNegocioServico>();
        builder.Services.AddScoped<NegociosConsulta>();
        builder.Services.AddScoped<NegocioComando>();
        builder.Services.AddControllers().AddApplicationPart(typeof(EtiquetasNegocioController).Assembly);
        builder.Services.AddAuthentication("teste")
            .AddScheme<AuthenticationSchemeOptions, AuthTeste>("teste", _ => { });
        builder.Services.AddAuthorization(options =>
        {
            options.DefaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().RequireClaim("crm").Build();
            options.AddPolicy("Administrador", policy => policy.RequireClaim("crm").RequireRole("admin"));
        });
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private sealed class AuthTeste(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var perfil = Request.Headers["X-Test-Access"].ToString();
            if (perfil.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
            var identidade = new ClaimsIdentity("teste");
            if (perfil != "sem-acesso")
            {
                identidade.AddClaim(new Claim("crm", "1"));
                Context.Items["UsuarioId"] = perfil == "admin" ? 2L : 1L;
            }
            identidade.AddClaim(new Claim(ClaimTypes.Role, perfil));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidade), Scheme.Name)));
        }
    }

    private const string SchemaInicialSql = """
        CREATE SCHEMA seguranca;
        CREATE SCHEMA core;
        CREATE SCHEMA cadastro;
        CREATE SCHEMA crm;
        CREATE TABLE seguranca.usuario (id bigint PRIMARY KEY, nome text);
        INSERT INTO seguranca.usuario VALUES (1, 'Operadora Teste'), (2, 'Admin Teste');
        CREATE TABLE core.pessoa (id bigint PRIMARY KEY, nome text, data_nascimento date, documento_principal text);
        INSERT INTO core.pessoa VALUES (1, 'Cliente fictício', NULL, NULL);
        CREATE TABLE core.pessoa_contato (id bigint, pessoa_id bigint, tipo_contato text, ativo bool, principal bool, valor text);
        CREATE TABLE cadastro.cliente (id bigint PRIMARY KEY, public_id uuid, pessoa_id bigint);
        INSERT INTO cadastro.cliente VALUES (1, gen_random_uuid(), 1);
        CREATE TABLE crm.negocio_etapa (id bigint PRIMARY KEY, classificacao text, codigo text);
        INSERT INTO crm.negocio_etapa VALUES (1, 'aberta', 'nova_posicao');
        CREATE TABLE crm.negocio (
            id bigint PRIMARY KEY, public_id uuid DEFAULT gen_random_uuid(), etapa_id bigint DEFAULT 1,
            cliente_id bigint DEFAULT 1, valor numeric(14,2) DEFAULT 150, referencia text,
            competencia_mes int DEFAULT 12, competencia_ano int DEFAULT 2026, origem text, notas text,
            data_vencimento date, data_fim_cobranca date, operador_id bigint DEFAULT 1,
            ativo bool DEFAULT true, deleted_at timestamptz, updated_at timestamptz, created_at timestamptz DEFAULT now()
        );
        INSERT INTO crm.negocio (id) VALUES (1), (2);
        CREATE TABLE crm.importacao_operacao (id bigint, ano_cobranca int, mes_cobranca int, resultado text);
        CREATE TABLE crm.importacao_negocio (negocio_id bigint, importacao_operacao_id bigint, encerrado_por_operacao_id bigint);
        CREATE TABLE crm.atividade (negocio_id bigint);
        CREATE TABLE crm.negocio_historico (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, negocio_id bigint, usuario_id bigint,
            tipo_evento text, descricao text, ocorrido_em timestamptz, etapa_nova_id bigint,
            CONSTRAINT chk_negocio_historico_tipo CHECK (tipo_evento IN (
                'importado', 'criado', 'etapa_alterada', 'mudanca_etapa',
                'operador_alterado', 'atividade_registrada', 'encerrado', 'valor_alterado', 'notas_alteradas'
            ))
        );
        """;
}

internal sealed class EtiquetasPostgresLocalFactAttribute : FactAttribute
{
    public EtiquetasPostgresLocalFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EtiquetasNegocioPostgresTests.VariavelSocket)))
            Skip = "Requer socket do PostgreSQL local descartável para etiquetas.";
    }
}
