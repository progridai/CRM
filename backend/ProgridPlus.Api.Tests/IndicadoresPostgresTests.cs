using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Xml.Linq;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Data.Migrations;
using ProgridPlus.Api.Indicadores;
using ProgridPlus.Api.Seguranca;
using ProgridPlus.Api.Voip;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class IndicadoresPostgresTests
{
    [EtiquetasPostgresLocalFact]
    public async Task ConsultaComHistoricoImportacaoCanaisETestaPermissoesPelaApi()
    {
        const int porta = 55494;
        var socket = Environment.GetEnvironmentVariable(EtiquetasNegocioPostgresTests.VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = porta, Database = "indicadores_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(BaseDeTeste);
        try
        {
            var contextoOpcoes = new DbContextOptionsBuilder<CrmDbContext>()
                .UseNpgsql(opcoes.ConnectionString, pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm"))
                .Options;
            await using var contexto = new CrmDbContext(contextoOpcoes);
            const string migration = "20261207123000_CriarConfiguracaoIndicadores";
            var anteriores = contexto.Database.GetMigrations().TakeWhile(id => id != migration).ToArray();
            await db.ExecuteAsync("""
                CREATE TABLE crm.__efmigrationshistory ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
                INSERT INTO crm.__efmigrationshistory SELECT id, '10.0.12' FROM unnest(@anteriores::text[]) AS anterior(id);
                """, new { anteriores });
            await contexto.Database.MigrateAsync("20261209130000_AdicionarExclusaoLogicaAtividade");
            Assert.Contains(migration, await contexto.Database.GetAppliedMigrationsAsync());
            await db.ExecuteAsync("""
                INSERT INTO crm.atividade (negocio_id, usuario_id, ocorrido_em, tipo, titulo, deleted_at, excluida_por, motivo_exclusao)
                SELECT negocio_id, usuario_id, ocorrido_em + interval '4 hours', tipo, 'Atividade excluída',
                       ocorrido_em + interval '1 day', usuario_id, 'Duplicada'
                FROM crm.atividade WHERE tipo = 'ligacao' LIMIT 1;
                INSERT INTO crm.atividade (public_id, negocio_id, usuario_id, ocorrido_em, tipo, titulo)
                SELECT id, negocio_id, usuario_id, criado_em, 'ligacao', @Titulo
                FROM crm.voip_chamada WHERE status = 'aceito';
                """, new { Titulo = VoipServico.TituloAtividade });
            var migracaoVoip = new VincularAtividadesLigacaoVoip();
            await db.ExecuteAsync(Assert.IsType<SqlOperation>(Assert.Single(migracaoVoip.UpOperations)).Sql);

            await db.ExecuteAsync(Assert.IsType<SqlOperation>(
                Assert.Single(new CriarFechamentoMesCobranca().UpOperations)).Sql);
            await using var app = await IniciarApp(opcoes.ConnectionString);
            using var anonimo = app.GetTestClient();
            using var semAcesso = Cliente(app, "sem-acesso");
            using var admin = Cliente(app, "admin");
            using var cobrador = Cliente(app, "cobrador");

            const string relatorio = "/api/indicadores/";
            const string periodo = "?inicio=2025-10-01&fim=2025-10-04";
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(relatorio + "visao-geral" + periodo)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await semAcesso.GetAsync(relatorio + "visao-geral" + periodo)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cobrador.GetAsync(relatorio + "etiquetas/excel" + periodo)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cobrador.PutAsJsonAsync(relatorio + "meta", new MetaIndicadores(50))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(relatorio + "meta", new MetaIndicadores(101))).StatusCode);

            await db.ExecuteAsync("""
                INSERT INTO crm.negocio (id, valor, origem, operador_id, etapa_id, referencia, created_at, updated_at)
                VALUES (9, 999, 'Empresa Oculta', 1, 1, 'REF-OCULTA', '2025-10-02 15:00Z', '2025-10-03 15:00Z');
                INSERT INTO crm.importacao_negocio VALUES (9,2,4);
                INSERT INTO crm.negocio (id, valor, origem, operador_id, etapa_id, created_at, ocultado_manualmente)
                VALUES (10, 999, 'Empresa Manualmente Oculta', 1, 1, '2025-10-02 15:00Z', true);
                INSERT INTO crm.atividade (negocio_id, usuario_id, tipo, titulo, descricao, ocorrido_em)
                VALUES (9,1,'ligacao','Atividade oculta',NULL,'2025-10-03 15:00Z');
                """);
            var global = await Consultar(admin, relatorio + "visao-geral" + periodo);
            Assert.DoesNotContain(global.Opcoes.Estipulantes, opcao => opcao.Nome.Contains("Oculta"));
            Assert.Equal(750, global.Totais.Carteira);
            Assert.Equal(400, global.Totais.Recuperado);
            Assert.Equal(100, global.Totais.Pendente);
            Assert.Equal(250, global.Totais.EncerradoSemPagamento);
            Assert.Equal(70, global.MetaPercentual);
            Assert.Equal(525, global.Totais.Meta);
            Assert.Equal(3, global.Totais.Negocios);
            Assert.Equal(2, global.Contatos.Total);

            var corteAntigo = await Consultar(admin, relatorio + "visao-geral?inicio=2025-10-01&fim=2025-10-02");
            Assert.Equal(0, corteAntigo.Totais.Quitados);
            Assert.Equal(350, corteAntigo.Totais.Pendente);

            var diario = await Consultar(admin, relatorio + "diario" + periodo);
            Assert.Equal(new DateOnly(2025, 10, 1), diario.Dias[0].Data);
            Assert.Equal(100, diario.Dias[0].Carteira);
            Assert.Equal(250, diario.Dias[1].Carteira);
            Assert.Equal(200, diario.Dias[1].Recuperado);
            Assert.Equal(400, diario.Dias[2].Carteira);
            Assert.Equal(400, diario.Dias[3].Recuperado);
            Assert.Equal(600, diario.TotaisDiarios.Recuperado);
            Assert.Equal(3, diario.TotaisDiarios.Contatos);

            var restrito = await Consultar(cobrador, relatorio + "produtividade" + periodo);
            Assert.Equal(350, restrito.Totais.Carteira);
            Assert.Equal(1, restrito.Contatos.Total);
            Assert.Equal(1, Assert.Single(restrito.Produtividade).CobradorId);
            Assert.Equal(1, Assert.Single(restrito.Produtividade).Contatos.Ligacao);
            Assert.Single(restrito.Opcoes.Cobradores);

            var etiquetas = await Consultar(admin, relatorio + "etiquetas");
            var marcado = Assert.Single(etiquetas.Negocios, n => n.Etiqueta == "Boleto enviado");
            Assert.Equal("Quitado", marcado.Etapa);
            Assert.Equal("Cliente Fictício", marcado.NomeCliente);
            Assert.Equal("REF-EXEMPLO", marcado.Referencia);
            Assert.Equal("11.222.333", marcado.Apolice);
            Assert.Equal(new DateOnly(2025, 9, 24), marcado.LiberadoEm);
            var semEtiqueta = await Consultar(admin, relatorio + "etiquetas?etiqueta=sem-etiqueta");
            Assert.All(semEtiqueta.Negocios, n => Assert.Null(n.Etiqueta));
            Assert.Equal(3, semEtiqueta.Negocios.Count);
            using var excel = await admin.GetAsync(relatorio + "etiquetas/excel");
            Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excel.Content.Headers.ContentType?.MediaType);
            using var zipTodos = new System.IO.Compression.ZipArchive(await excel.Content.ReadAsStreamAsync());
            using var xmlTodos = new StreamReader(zipTodos.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            Assert.DoesNotContain("REF-OCULTA", await xmlTodos.ReadToEndAsync());

            var semDatas = await Consultar(admin, relatorio + "visao-geral?mesCobranca=Todos");
            Assert.Null(semDatas.Inicio);
            Assert.Equal(IndicadoresCalculo.Dia(DateTime.UtcNow), semDatas.Corte);
            Assert.Equal(950, semDatas.Totais.Carteira);
            Assert.Equal(semDatas.Totais.Carteira, etiquetas.Totais.Carteira);
            Assert.Equal(semDatas.Totais.Negocios, etiquetas.Totais.Negocios);
            var recente = await Consultar(admin, relatorio + "visao-geral?mesCobranca=recente");
            Assert.Equal("2025-11", recente.MesCobranca);
            Assert.Equal(0, recente.Totais.Carteira);
            Assert.Equal(0, recente.Totais.Recuperado);
            var soHoje = "?mesCobranca=Todos&inicio=2025-10-06&fim=2025-10-06";
            Assert.Equal(0, (await Consultar(admin, relatorio + "visao-geral" + soHoje)).Totais.Carteira);
            Assert.Empty((await Consultar(admin, relatorio + "etiquetas" + soHoje)).Negocios);
            Assert.Equal(4, semDatas.Totais.Negocios);
            Assert.Equal(new[] { "2025-11", "2025-10", "2025-09" }, semDatas.Opcoes.MesesCobranca);
            const string outubro = "?mesCobranca=2025-10";
            var mes = await Consultar(admin, relatorio + "visao-geral" + outubro);
            Assert.Equal(600, mes.Totais.Carteira);
            Assert.Equal(600, mes.Totais.Recuperado);
            Assert.Equal(1, mes.Contatos.Total);
            Assert.Equal(420, mes.Totais.Meta);
            Assert.Equal(300, mes.Totais.TicketMedio);
            Assert.Equal(1, mes.Totais.Boletos);
            Assert.Equal(new[] { "2025-11", "2025-10", "2025-09" }, mes.Opcoes.MesesCobranca);
            var porEstipulante = await Consultar(admin, relatorio + "estipulantes" + outubro);
            Assert.Equal(600, porEstipulante.Grupos.Sum(g => g.Totais.Carteira));
            var produtividadeMes = await Consultar(admin, relatorio + "produtividade" + outubro);
            Assert.Equal(600, produtividadeMes.Produtividade.Sum(p => p.Totais.Carteira));
            Assert.Equal(1, produtividadeMes.Produtividade.Sum(p => p.Contatos.Total));
            var outubroEtiquetas = await Consultar(admin, relatorio + "etiquetas" + outubro);
            var setembro = await Consultar(admin, relatorio + "etiquetas?mesCobranca=2025-09");
            Assert.Equal(2, outubroEtiquetas.Negocios.Count);
            Assert.Equal(marcado.PublicId, Assert.Single(setembro.Negocios).PublicId);
            Assert.Contains(outubroEtiquetas.Negocios, n => n.PublicId == marcado.PublicId);
            const string etapas = "&etapas=nova_posicao%2Cquitado";
            var semEncerrados = await Consultar(admin, relatorio + "etiquetas?mesCobranca=Todos" + etapas);
            Assert.Equal(3, semEncerrados.Totais.Negocios);
            Assert.Contains(semEncerrados.Negocios, n => n.Etapa == "Nova Posição");
            Assert.Contains(semEncerrados.Negocios, n => n.Etapa == "Quitado");
            var recorteEtapas = outubro + "&etiqueta=sem-etiqueta" + etapas;
            var porEtapas = await Consultar(admin, relatorio + "etiquetas" + recorteEtapas);
            Assert.Equal(400, porEtapas.Totais.Carteira);
            Assert.Equal("Quitado", Assert.Single(porEtapas.Negocios).Etapa);
            using var excelPorEtapas = await admin.GetAsync(relatorio + "etiquetas/excel" + recorteEtapas);
            excelPorEtapas.EnsureSuccessStatusCode();
            using var zipPorEtapas = new System.IO.Compression.ZipArchive(await excelPorEtapas.Content.ReadAsStreamAsync());
            using var xmlPorEtapas = zipPorEtapas.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var planilhaPorEtapas = XDocument.Load(xmlPorEtapas);
            var ns = planilhaPorEtapas.Root!.Name.Namespace;
            var linhaNegocio = Assert.Single(planilhaPorEtapas.Descendants(ns + "row"),
                linha => linha.Elements(ns + "c").FirstOrDefault()?.Value == "Cliente Fictício");
            Assert.Contains(linhaNegocio.Elements(ns + "c"), celula => celula.Value == "Quitado");
            Assert.Contains(linhaNegocio.Elements(ns + "c"), celula => celula.Value == "400");
            Assert.Empty((await Consultar(admin, relatorio + "etiquetas?mesCobranca=2025-11")).Negocios);
            Assert.Empty((await Consultar(admin, relatorio + "etiquetas?mesCobranca=2025-12")).Negocios);
            Assert.Equal(100, (await Consultar(admin, relatorio + "visao-geral" + outubro + "&cobrador=1")).Totais.PercentualRecuperacao);
            Assert.Equal(200, (await Consultar(cobrador, relatorio + "visao-geral" + outubro)).Totais.Carteira);
            var comDatas = await Consultar(admin, relatorio + "visao-geral" + outubro + "&inicio=2025-10-01&fim=2025-10-04");
            Assert.Equal(400, comDatas.Totais.Carteira);
            Assert.Equal(new DateOnly(2025, 10, 4), comDatas.Corte);
            var soFim = await Consultar(admin, relatorio + "visao-geral" + outubro + "&fim=2025-10-02");
            Assert.Equal(200, soFim.Totais.Carteira);
            var diaMes = await Consultar(admin, relatorio + "diario" + outubro);
            Assert.Equal(new DateOnly(2025, 9, 24), diaMes.Dias[0].Data);
            Assert.Equal(new DateOnly(2025, 10, 31), diaMes.Dias[^1].Data);
            Assert.Equal(mes.Totais.Carteira, diaMes.TotaisDiarios.Carteira);
            Assert.Equal(600, diaMes.TotaisDiarios.Recuperado);
            Assert.Equal(1, diaMes.TotaisDiarios.Contatos);
            var diarioComDatas = await Consultar(admin, relatorio + "diario" + outubro + "&inicio=2025-10-01&fim=2025-10-04");
            Assert.Equal(4, diarioComDatas.Dias.Count);
            Assert.Equal(200, diarioComDatas.Dias[1].Recuperado);
            var diarioAutomatico = await Consultar(admin, relatorio + "diario");
            Assert.Equal(new DateOnly(2025, 9, 24), diarioAutomatico.Dias[0].Data);
            Assert.Equal(new DateOnly(2025, 10, 6), diarioAutomatico.Dias[^1].Data);

            using var excelMes = await admin.GetAsync(relatorio + "etiquetas/excel" + outubro);
            excelMes.EnsureSuccessStatusCode();
            using var zipMes = new System.IO.Compression.ZipArchive(await excelMes.Content.ReadAsStreamAsync());
            using var xmlMes = new StreamReader(zipMes.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var excelEtiquetas = await xmlMes.ReadToEndAsync();
            Assert.Contains("10/2025", excelEtiquetas);
            Assert.Contains("Cliente Fictício", excelEtiquetas);
            Assert.Contains("REF-EXEMPLO", excelEtiquetas);
            Assert.DoesNotContain(marcado.PublicId.ToString(), excelEtiquetas);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await admin.GetAsync(relatorio + "diario?mesCobranca=2025-13")).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(relatorio + "meta", new MetaIndicadores(55.25m))).StatusCode);
            var atual = await Consultar(admin, relatorio + "visao-geral" + periodo);
            Assert.Equal(55.25m, atual.MetaPercentual);
            Assert.Equal(414.38m, atual.Totais.Meta);

            var prazo = IndicadoresCalculo.Dia(DateTime.UtcNow).AddDays(-2);
            var metaEmpresa = new SalvarMetaEstipulante("ESTIPULANTE TESTE", "2025-10", 300, 25, prazo);
            const string metaRota = relatorio + "meta-estipulante";
            const string deletarMeta = metaRota + "?chaveEmpresa=ESTIPULANTE%20TESTE&mesCobranca=2025-10";
            Assert.Equal(HttpStatusCode.Forbidden, (await cobrador.PutAsJsonAsync(metaRota, metaEmpresa)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cobrador.DeleteAsync(deletarMeta)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await admin.PutAsJsonAsync(metaRota, metaEmpresa with { Valor = null, Percentual = null })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await admin.PutAsJsonAsync(metaRota, metaEmpresa with { MesCobranca = "Todos" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await admin.PutAsJsonAsync(metaRota, metaEmpresa with { Percentual = 100.01m })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(metaRota, metaEmpresa)).StatusCode);

            var metasOutubro = await Consultar(admin, relatorio + "estipulantes" + outubro);
            var empresa = Assert.Single(metasOutubro.Grupos, g => g.Chave == metaEmpresa.ChaveEmpresa);
            Assert.Equal("Estipulante Teste", empresa.Nome);
            Assert.Equal(new MetaEstipulante(300, 25, prazo), empresa.MetaEspecifica);
            Assert.Equal(300, empresa.Totais.Meta);
            Assert.Equal(100m * 200 / 300, empresa.Totais.AtingimentoMeta);
            Assert.Equal(-2, empresa.DiasParaMeta);
            Assert.Equal(521, metasOutubro.Totais.Meta);
            var leituraCobrador = await Consultar(cobrador, relatorio + "estipulantes" + outubro);
            Assert.Equal(300, Assert.Single(leituraCobrador.Grupos).Totais.Meta);
            var outroMes = await Consultar(admin, relatorio + "estipulantes?mesCobranca=2025-09");
            Assert.Null(Assert.Single(outroMes.Grupos).MetaEspecifica);
            Assert.Equal(110.50m, outroMes.Totais.Meta);
            var todosMeses = await Consultar(admin, relatorio + "estipulantes?mesCobranca=Todos");
            Assert.All(todosMeses.Grupos, g => Assert.Null(g.MetaEspecifica));

            using var excelMetas = await admin.GetAsync(relatorio + "estipulantes/excel" + outubro);
            excelMetas.EnsureSuccessStatusCode();
            using var zipMetas = new System.IO.Compression.ZipArchive(await excelMetas.Content.ReadAsStreamAsync());
            using var xmlMetas = new StreamReader(zipMetas.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var planilhaMetas = await xmlMetas.ReadToEndAsync();
            Assert.Contains("Prazo da meta", planilhaMetas);
            Assert.Contains("Venceu há 2 dias", planilhaMetas);

            Assert.Equal(HttpStatusCode.NoContent,
                (await admin.PutAsJsonAsync(metaRota, metaEmpresa with { Valor = null, Prazo = null })).StatusCode);
            var percentualEmpresa = await Consultar(admin, relatorio + "estipulantes" + outubro);
            Assert.Equal(50, Assert.Single(percentualEmpresa.Grupos, g => g.Chave == metaEmpresa.ChaveEmpresa).Totais.Meta);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(deletarMeta)).StatusCode);
            var restaurada = await Consultar(admin, relatorio + "estipulantes" + outubro);
            var empresaRestaurada = Assert.Single(restaurada.Grupos, g => g.Chave == metaEmpresa.ChaveEmpresa);
            Assert.Null(empresaRestaurada.MetaEspecifica);
            Assert.Null(empresaRestaurada.DiasParaMeta);
            Assert.Equal(110.50m, empresaRestaurada.Totais.Meta);

            await VerificarAtividadesVoipAsync(db);
            var comReplicas = await Consultar(admin, relatorio + "visao-geral" + periodo);
            Assert.Equal(global.Contatos.Ligacao + 1, comReplicas.Contatos.Ligacao);
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, seguranca, cadastro, core CASCADE;");
        }
    }

    private static async Task VerificarAtividadesVoipAsync(NpgsqlConnection db)
    {
        await db.ExecuteAsync("""
            INSERT INTO crm.negocio (id, cliente_id, etapa_id, ativo, deleted_at, ocultado_manualmente, created_at, valor, operador_id)
            SELECT id, cliente, etapa, ativo, excluido::timestamptz, oculto, '2025-10-02 12:00Z', 0, 1
            FROM (VALUES (11, 1, 1, true, NULL, false),
                         (12, 1, 2, true, NULL, false),
                         (13, 1, 3, true, NULL, false),
                         (14, 1, 1, false, NULL, false),
                         (15, 1, 1, true, '2025-10-02 12:00Z', false),
                         (16, 1, 1, true, NULL, true),
                         (17, 1, 1, true, NULL, false),
                         (18, 2, 1, true, NULL, false)) AS parcela(id, cliente, etapa, ativo, excluido, oculto);
            -- O ciclo de novembro foi importado dentro do intervalo consultado no relatório.
            INSERT INTO crm.importacao_operacao VALUES (8, '2025-10-02 01:30Z', 'SUCESSO', 'IMPORTACAO', 2025, 11);
            INSERT INTO crm.importacao_negocio VALUES
                (2,8,NULL), (11,8,NULL), (12,8,NULL), (13,8,NULL), (14,8,NULL),
                (15,8,NULL), (16,8,NULL), (17,2,4), (18,8,NULL);
            """);

        var legado = await db.QuerySingleAsync<Guid>(
            "SELECT id FROM crm.voip_chamada WHERE status = 'aceito';");
        var ligacao = new VoipServico.AtividadeLigacao(legado, 2, 1, 1, VoipServico.TituloAtividade,
            "Ligação aceita pela Sisnetsul.", new DateTime(2025, 10, 2, 13, 1, 0, DateTimeKind.Utc));

        Assert.Equal(1, await VoipServico.InserirAtividadesAsync(db, ligacao, default));
        Assert.Equal(0, await VoipServico.InserirAtividadesAsync(db, ligacao, default));
        Assert.Equal(new long[] { 2, 11 }, await ParcelasDaLigacao(db, legado));

        // A parcela quitada do ciclo anterior recebe a ligação sem afetar novembro.
        var anterior = ligacao with { ChamadaId = Guid.NewGuid(), NegocioId = 1 };
        Assert.Equal(1, await VoipServico.InserirAtividadesAsync(db, anterior, default));
        Assert.Equal(new long[] { 1 }, await ParcelasDaLigacao(db, anterior.ChamadaId));

        // A origem quitada e as parcelas abertas do mesmo ciclo recebem a atividade.
        var nova = ligacao with { ChamadaId = Guid.NewGuid(), NegocioId = 12, OcorridoEm = ligacao.OcorridoEm.AddMinutes(1) };
        Assert.Equal(3, await VoipServico.InserirAtividadesAsync(db, nova, default));
        Assert.Equal(0, await VoipServico.InserirAtividadesAsync(db, nova, default));
        Assert.Equal(new long[] { 2, 11, 12 }, await ParcelasDaLigacao(db, nova.ChamadaId));
    }

    private static Task<IEnumerable<long>> ParcelasDaLigacao(NpgsqlConnection db, Guid chamadaId) =>
        db.QueryAsync<long>("""
            SELECT negocio_id FROM crm.atividade WHERE voip_chamada_id = @chamadaId ORDER BY negocio_id;
            """, new { chamadaId });

    private static async Task<RelatorioIndicadores> Consultar(HttpClient cliente, string rota) =>
        Assert.IsType<RelatorioIndicadores>(await cliente.GetFromJsonAsync<RelatorioIndicadores>(rota));

    private static HttpClient Cliente(WebApplication app, string perfil)
    {
        var cliente = app.GetTestClient();
        cliente.DefaultRequestHeaders.Add("X-Test-Access", perfil);
        return cliente;
    }

    private static async Task<WebApplication> IniciarApp(string conexao)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["ConnectionStrings:DefaultConnection"] = conexao;
        builder.Services.AddScoped<IndicadoresServico>();
        builder.Services.AddControllers().AddApplicationPart(typeof(IndicadoresController).Assembly);
        builder.Services.AddAuthentication("teste")
            .AddScheme<AuthenticationSchemeOptions, AuthTeste>("teste", _ => { });
        builder.Services.AddAuthorization(options =>
        {
            options.DefaultPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim("crm").Build();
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
            var admin = perfil == "admin";
            var identidade = new ClaimsIdentity([new Claim(ClaimTypes.Role, perfil)], Scheme.Name);
            if (perfil != "sem-acesso")
            {
                identidade.AddClaim(new Claim("crm", "1"));
                Context.Items["UsuarioAcesso"] = new UsuarioAcesso(admin ? 2 : 1, "Cobrador Teste", "", "", true, admin,
                    true, false, false, false, false, false, false);
            }
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidade), Scheme.Name)));
        }
    }

    private const string BaseDeTeste = """
        CREATE SCHEMA crm;
        CREATE SCHEMA seguranca;
        CREATE SCHEMA cadastro;
        CREATE SCHEMA core;
        CREATE TABLE core.pessoa (id bigint PRIMARY KEY, nome text);
        CREATE TABLE cadastro.cliente (id bigint PRIMARY KEY, pessoa_id bigint);
        INSERT INTO core.pessoa VALUES (1, 'Cliente Fictício');
        INSERT INTO cadastro.cliente VALUES (1, 1);
        CREATE TABLE seguranca.usuario (id bigint PRIMARY KEY, nome text);
        INSERT INTO seguranca.usuario VALUES (1, 'Cobrador Teste A'), (2, 'Cobrador Teste B');
        CREATE TABLE crm.negocio_etapa (id bigint PRIMARY KEY, codigo text, nome text, classificacao text);
        INSERT INTO crm.negocio_etapa VALUES
            (1, 'nova_posicao', 'Nova Posição', 'aberta'), (2, 'quitado', 'Quitado', 'fechada_positiva'),
            (3, 'encerrado_sem_pagamento', 'Encerrado sem Pagamento', 'fechada_negativa');
        CREATE TABLE crm.etiqueta_negocio (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, public_id uuid DEFAULT gen_random_uuid(),
            nome text, nome_normalizado text UNIQUE, cor text NOT NULL
        );
        INSERT INTO crm.etiqueta_negocio (nome, nome_normalizado, cor)
        VALUES ('Boleto enviado', 'boleto enviado', 'indigo');
        CREATE TABLE crm.negocio (
            ocultado_manualmente boolean NOT NULL DEFAULT false,
            id bigint PRIMARY KEY, public_id uuid DEFAULT gen_random_uuid(), valor numeric, origem text,
            operador_id bigint, competencia_int int DEFAULT 202510, etapa_id bigint, data_fim_cobranca date,
            cliente_id bigint DEFAULT 1, referencia text DEFAULT 'REF-EXEMPLO',
            etiqueta_id bigint, ativo bool DEFAULT true, deleted_at timestamptz, created_at timestamptz, updated_at timestamptz
        );
        INSERT INTO crm.negocio (id, valor, origem, operador_id, etapa_id, etiqueta_id, created_at, updated_at) VALUES
            (1, 200, 'Estipulante Teste 11.222.333', 1, 2, 1, '2025-09-23 12:00Z', '2025-10-04 18:00Z'),
            (2, 100, 'Estipulante Teste 11.222.333', 1, 1, NULL, '2025-10-02 01:30Z', '2025-10-02 01:30Z'),
            (3, 400, 'Grupo Teste', 2, 2, NULL, '2025-10-01 14:00Z', '2025-10-06 15:00Z'),
            (4, 250, '', 1, 3, NULL, '2025-10-02 15:00Z', '2025-10-03 15:00Z');
        CREATE TABLE crm.importacao_operacao (
            id bigint PRIMARY KEY, data_hora timestamptz, resultado text, tipo_operacao text,
            ano_cobranca smallint, mes_cobranca smallint
        );
        INSERT INTO crm.importacao_operacao VALUES
            (1, '2025-09-24 14:00Z', 'SUCESSO', 'IMPORTACAO', 2025, 9),
            (2, '2025-10-03 17:00Z', 'SUCESSO', 'IMPORTACAO', 2025, 10),
            (3, '2025-10-04 17:00Z', 'SUCESSO', 'IMPORTACAO', 2025, 10),
            (4, '2025-10-05 17:00Z', 'SUCESSO', 'IMPORTACAO', 2025, 10),
            (5, '2025-11-04 17:00Z', 'SUCESSO', 'IMPORTACAO', 2025, 11),
            (6, '2025-12-04 17:00Z', 'ERRO', 'IMPORTACAO', 2025, 12),
            (7, '2025-10-07 17:00Z', 'SUCESSO', 'IMPORTACAO', NULL, NULL);
        CREATE TABLE crm.importacao_negocio (
            negocio_id bigint, importacao_operacao_id bigint, encerrado_por_operacao_id bigint
        );
        INSERT INTO crm.importacao_negocio VALUES
            (1, 1, NULL), (3, 2, NULL), (3, 3, NULL), (1, 4, NULL),
            (3, 5, 4), (4, 6, NULL), (3, 7, NULL);
        CREATE TABLE crm.negocio_historico (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, negocio_id bigint, tipo_evento text,
            etapa_anterior_id bigint, etapa_nova_id bigint, ocorrido_em timestamptz,
            CONSTRAINT chk_negocio_historico_tipo CHECK (tipo_evento IN (
                'importado', 'criado', 'etapa_alterada', 'mudanca_etapa', 'operador_alterado',
                'atividade_registrada', 'encerrado', 'valor_alterado', 'notas_alteradas', 'etiqueta_alterada'
            ))
        );
        INSERT INTO crm.negocio_historico (negocio_id, tipo_evento, etapa_anterior_id, etapa_nova_id, ocorrido_em) VALUES
            (1, 'criado', NULL, 1, '2025-09-23 12:00Z'),
            (1, 'mudanca_etapa', 1, 2, '2025-10-03 01:00Z'),
            (3, 'criado', NULL, 1, '2025-10-01 14:00Z'),
            (3, 'mudanca_etapa', 1, 2, '2025-10-04 12:00Z'),
            (3, 'mudanca_etapa', 2, 1, '2025-10-05 12:00Z'),
            (3, 'mudanca_etapa', 1, 2, '2025-10-06 12:00Z'),
            (4, 'criado', NULL, 1, '2025-10-02 15:00Z'),
            (4, 'mudanca_etapa', 1, 3, '2025-10-03 15:00Z');
        CREATE TABLE crm.atividade (
            public_id uuid UNIQUE DEFAULT gen_random_uuid(), negocio_id bigint, usuario_id bigint, ocorrido_em timestamptz,
            tipo text, titulo text, descricao text
        );
        INSERT INTO crm.atividade (negocio_id, usuario_id, ocorrido_em, tipo, titulo, descricao) VALUES
            (2, 1, '2025-10-02 13:00Z', 'ligacao', 'Ligação teste', NULL),
            (4, 2, '2025-10-02 13:01Z', 'whatsapp', 'Mensagem inicial enviada', 'Mensagem inicial aceita pela Sisnetsul.'),
            (2, 1, '2025-10-03 13:00Z', 'pagamento', 'Pagamento teste', NULL);

        CREATE TABLE crm.voip_chamada (id uuid DEFAULT gen_random_uuid(), negocio_id bigint, usuario_id bigint, criado_em timestamptz, status text);
        INSERT INTO crm.voip_chamada (negocio_id, usuario_id, criado_em, status)
        VALUES (2, 1, '2025-10-02 13:01Z', 'aceito'), (2, 1, '2025-10-02 16:00Z', 'erro');
        CREATE TABLE crm.whatsapp_template (id bigint PRIMARY KEY);
        CREATE TABLE crm.integracao_whatsapp_configuracao (integracao_id bigint PRIMARY KEY);
        CREATE TABLE crm.whatsapp_disparo (id bigint, usuario_id bigint, concluido_em timestamptz);
        CREATE TABLE crm.whatsapp_disparo_destinatario (disparo_id bigint, negocio_id bigint, criado_em timestamptz, status text);
        INSERT INTO crm.whatsapp_disparo VALUES (1, 2, '2025-10-02 13:00Z');
        INSERT INTO crm.whatsapp_disparo_destinatario VALUES (1, 2, '2025-10-02 12:55Z', 'aceito_fornecedor');
        CREATE TABLE crm.sms_disparo (id bigint, usuario_id bigint);
        CREATE TABLE crm.sms_destinatario (disparo_id bigint, negocio_id bigint, criado_em timestamptz, status text);
        INSERT INTO crm.sms_disparo VALUES (1, 1);
        INSERT INTO crm.sms_destinatario VALUES
            (1, 1, '2025-10-03 14:00Z', 'aceito'), (1, NULL, '2025-10-03 14:00Z', 'aceito');
        """;
}
