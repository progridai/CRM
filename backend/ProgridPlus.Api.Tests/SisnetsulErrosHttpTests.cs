using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Npgsql;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Infraestrutura;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SisnetsulErrosHttpTests
{
    private const string Rota = "/api/whatsapp/sisnetsul";
    private const string Origem = "https://crm.exemplo.test";
    private const string MensagemInterna = "Dados técnicos e credencial-ficticia";

    [Fact]
    public async Task ExcecaoDoGetEscapaDoPipelineSemTratamento()
    {
        await using var app = await IniciarAsync(PostgresErrorCodes.UndefinedTable, tratarErros: false);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", Origem);

        await Assert.ThrowsAsync<PostgresException>(() => client.GetAsync(Rota));
    }

    [Theory]
    [InlineData(PostgresErrorCodes.UndefinedTable, "migrations do schema crm")]
    [InlineData(PostgresErrorCodes.UndefinedColumn, "migrations do schema crm")]
    [InlineData(PostgresErrorCodes.InsufficientPrivilege, "permissões da API")]
    public async Task FalhaNoGetRetornaProblemDetailsComCorsETraceId(string sqlState, string detalhe)
    {
        await using var app = await IniciarAsync(sqlState);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", Origem);
        using var response = await client.GetAsync(Rota);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(Origem, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(503, problem.Status);
        Assert.Contains(detalhe, problem.Detail);
        Assert.False(string.IsNullOrWhiteSpace(problem.Extensions["traceId"]?.ToString()));
        var corpo = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("credencial-ficticia", corpo);
        Assert.DoesNotContain("PostgresException", corpo);
    }

    [Fact]
    public async Task ErroInesperadoRetorna500CorsEDiagnosticoSemCredenciais()
    {
        await using var app = await IniciarAsync(sqlState: null);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", Origem);
        using var response = await client.GetAsync(Rota);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(Origem, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(500, problem.Status);
        Assert.Contains("identificador do erro", problem.Detail);
        Assert.False(string.IsNullOrWhiteSpace(problem.Extensions["traceId"]?.ToString()));
        Assert.Equal(typeof(InvalidOperationException).FullName, problem.Extensions["tipoExcecao"]?.ToString());
        Assert.Equal(Rota, problem.Extensions["rota"]?.ToString());
        Assert.True(DateTimeOffset.TryParse(problem.Extensions["horario"]?.ToString(), out _));
        Assert.Contains("Dados técnicos", problem.Extensions["mensagemExcecao"]?.ToString());
        Assert.Contains(nameof(SimularFalha.OnActionExecuting), problem.Extensions["pontoFalha"]?.ToString());
        Assert.Contains(nameof(SimularFalha.OnActionExecuting), problem.Extensions["stackTrace"]?.ToString());
        Assert.DoesNotContain("credencial-ficticia", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void DiagnosticoPreservaDadosDeNegocioEOmiteCredenciaisInclusiveNaExcecaoInterna()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Integracoes:Sisnetsul:ApiKey"] = "chave-configurada",
            ["ConnectionStrings:DefaultConnection"] = "Host=local;Database=crm;Username=teste;Password=senha-configurada"
        }).Build();
        var request = new DefaultHttpContext().Request;
        request.Headers.Authorization = "Bearer valor-requisicao";
        var filtro = new CredenciaisDiagnostico(config, request);
        var interna = new PostgresException("Cliente Ana, negócio 45", "ERROR", "ERROR", "23503",
            detail: "Key (negocio_id)=(0) Key (api_key)=(valor-chave) token=valor-token; senha='senha com espaços'");
        var erro = new InvalidOperationException("""
            Cliente Ana, CPF 123.456.789-00. Chave da integração chave-configurada.
            Host=local;Database=crm;Username=teste;Password=senha-configurada
            {"apiKey":"valor-json","cliente":"Ana"}
            Authorization: Bearer valor-requisicao
            """, interna);
        var texto = filtro.Limpar(erro.ToString());
        Assert.Contains("CPF 123.456.789-00", texto);
        Assert.Contains("Cliente Ana, negócio 45", texto);
        Assert.Contains("(negocio_id)=(0)", texto);
        Assert.Contains("23503", texto);
        Assert.Contains("\"cliente\":\"Ana\"", texto);
        foreach (var segredo in new[] { "chave-configurada", "senha-configurada", "Host=local", "valor-json",
            "valor-requisicao", "valor-token", "senha com espaços", "valor-chave" })
            Assert.DoesNotContain(segredo, texto);
    }

    [Fact]
    public async Task StatusSemCorpoTambemRetornaProblemDetailsComCors()
    {
        await using var app = await IniciarAsync(sqlState: null);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", Origem);
        using var response = await client.GetAsync("/api/rota-ausente");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(Origem, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(404, problem.Status);
        Assert.False(string.IsNullOrWhiteSpace(problem.Extensions["traceId"]?.ToString()));
    }

    [Fact]
    public async Task RespostaDeErroContinuaRestritaAOrigemCadastrada()
    {
        await using var app = await IniciarAsync(PostgresErrorCodes.UndefinedTable);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", "https://outra-origem.exemplo.test");
        using var response = await client.GetAsync(Rota);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, true, true)]
    public async Task ObtemDiretorioCom200NosEstadosDeConfiguracao(
        bool ativo, bool configurado, bool temCatalogo, bool sincronizado)
    {
        using var tabela = new DataTable();
        tabela.Columns.Add("Agentes", typeof(string));
        tabela.Columns.Add("Filas", typeof(string));
        tabela.Columns.Add("UltimaSincronizacao", typeof(string));
        if (ativo && configurado)
        {
            tabela.Rows.Add(
                temCatalogo ? """[{"id":1,"nome":"Agente exemplo","filas":["Fila exemplo"]}]""" : "[]",
                temCatalogo ? """[{"id":2,"nome":"Fila exemplo","canais":[],"padrao":false}]""" : "[]",
                sincronizado ? """
                    {"realizadoEm":"2026-12-17T05:00:00Z","templates":{"inseridos":0,"atualizados":0,"inativados":0},
                    "agentes":{"inseridos":1,"atualizados":0,"inativados":0},"filas":{"inseridos":1,"atualizados":0,"inativados":0}}
                    """ : DBNull.Value);
        }
        // O leitor em memória entrega a projeção do SELECT, sem conexão ou cliente Sisnetsul.
        var consulta = new SisnetsulDiretorioConsulta(() => new ConexaoDeTeste(tabela));
        await using var app = await IniciarAsync(sqlState: null, consulta: consulta);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", Origem);
        using var response = await client.GetAsync(Rota);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Origem, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        var diretorio = await response.Content.ReadFromJsonAsync<SisnetsulDiretorio>();
        Assert.NotNull(diretorio);
        Assert.Equal(ativo && configurado, diretorio.Ativo);
        Assert.Equal(temCatalogo ? 1 : 0, diretorio.Agentes.Count);
        Assert.Equal(temCatalogo ? 1 : 0, diretorio.Filas.Count);
        Assert.Equal(sincronizado, diretorio.UltimaSincronizacao is not null);
    }

    [Fact]
    public async Task ListaOperadoresComESemVinculoEmUmaChamada()
    {
        using var tabela = new DataTable();
        tabela.Columns.Add("UsuarioId", typeof(long));
        tabela.Columns.Add("Nome", typeof(string));
        tabela.Columns.Add("Login", typeof(string));
        tabela.Columns.Add("AgenteId", typeof(long));
        tabela.Columns.Add("AgenteNome", typeof(string));
        tabela.Columns.Add("FilaId", typeof(long));
        tabela.Rows.Add(1L, "Exemplo Um", "operador.um", 10L, "Agente Exemplo", DBNull.Value);
        tabela.Rows.Add(2L, "Exemplo Dois", "operador.dois", DBNull.Value, DBNull.Value, DBNull.Value);
        var consulta = new SisnetsulDiretorioConsulta(() => new ConexaoDeTeste(tabela, (sql, _) =>
        {
            Assert.Contains("FROM seguranca.usuario u", sql);
            Assert.Contains("LEFT JOIN crm.sisnetsul_operador", sql);
            Assert.Contains("WHERE u.ativo AND EXISTS", sql);
            Assert.Contains("AND i.ativo", sql);
        }));
        await using var app = await IniciarAsync(sqlState: null, consulta: consulta);
        using var client = app.GetTestClient();

        var operadores = await client.GetFromJsonAsync<SisnetsulOperadorDto[]>(Rota + "/operadores");

        Assert.NotNull(operadores);
        Assert.Collection(operadores,
            operador => { Assert.Equal(10L, operador.AgenteId); Assert.Null(operador.FilaId); },
            operador => { Assert.Equal("operador.dois", operador.Login); Assert.Null(operador.AgenteId); });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AcessoDeDisparoConsideraModuloEAgenteAtivo(bool ativo, bool vinculado)
    {
        using var tabela = new DataTable();
        tabela.Columns.Add("Ativo", typeof(bool));
        tabela.Columns.Add("AgenteVinculado", typeof(bool));
        if (ativo) tabela.Rows.Add(true, vinculado);
        var consulta = new SisnetsulDiretorioConsulta(() => new ConexaoDeTeste(tabela, (sql, parametros) =>
        {
            Assert.Contains("AND a.ativo", sql);
            Assert.Contains("AND i.ativo", sql);
            Assert.Equal(9L, parametros["operadorId"].Value);
        }));

        var acesso = await consulta.ObterAcessoDisparoAsync(9, default);

        Assert.Equal(new SisnetsulAcessoDisparoDto(ativo, vinculado), acesso);
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData(12L, true, true)]
    [InlineData(12L, true, false)]
    [InlineData(null, false, false)]
    public async Task MaterializaAgenteDoVinculoSemProjetarArrayDeFilas(long? filaId, bool agenteAtivo, bool filaValida)
    {
        using var tabela = new DataTable();
        tabela.Columns.Add("Nome", typeof(string));
        tabela.Columns.Add("FilaValida", typeof(bool));
        if (agenteAtivo) tabela.Rows.Add("Agente Exemplo", filaValida);
        await using var conexao = new ConexaoDeTeste(tabela, (sql, parametros) =>
        {
            Assert.Contains("f.ativo AND f.nome = ANY(a.filas)", sql);
            Assert.Contains("@filaId IS NULL OR EXISTS", sql);
            Assert.Contains("a.id_externo = @agenteId AND a.ativo", sql);
            Assert.DoesNotContain("AS Filas", sql);
            Assert.Equal(9L, parametros["agenteId"].Value);
            Assert.Equal((object?)filaId ?? DBNull.Value, parametros["filaId"].Value);
            Assert.Equal(DbType.Int64, parametros["filaId"].DbType);
        });

        var agente = await WhatsAppServico.ConsultarAgenteParaVinculoAsync(conexao, null, 9, filaId, default);

        Assert.Equal(agenteAtivo ? new WhatsAppServico.AgenteParaVinculo("Agente Exemplo", filaValida) : null, agente);
    }

    private sealed class ConexaoDeTeste(DataTable tabela, Action<string, DbParameterCollection>? validar = null)
        : DbConnection
    {
        [AllowNull] public override string ConnectionString { get; set; } = "teste-em-memoria";
        public override string Database => "fixture";
        public override string DataSource => "fixture";
        public override string ServerVersion => "fixture";
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        public override void Close() { }
        public override void Open() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => new ComandoDeTeste(this, tabela, validar);
    }

    private sealed class ComandoDeTeste(ConexaoDeTeste conexao, DataTable tabela,
        Action<string, DbParameterCollection>? validar) : DbCommand
    {
        [AllowNull] public override string CommandText { get; set; } = "";
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        public override bool DesignTimeVisible { get; set; }
        protected override DbConnection? DbConnection { get; set; } = conexao;
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbParameterCollection DbParameterCollection { get; } = new NpgsqlCommand().Parameters;
        public override void Cancel() { }
        public override void Prepare() { }
        public override int ExecuteNonQuery() => throw new NotSupportedException();
        public override object? ExecuteScalar() => throw new NotSupportedException();
        protected override DbParameter CreateDbParameter() => new NpgsqlParameter();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            if (validar is not null)
            {
                validar(CommandText, DbParameterCollection);
            }
            else
            {
                Assert.Contains("AND i.ativo", CommandText);
                Assert.Contains("INNER JOIN crm.integracao_whatsapp_configuracao", CommandText);
                Assert.Contains("LEFT JOIN crm.sisnetsul_sincronizacao", CommandText);
                Assert.DoesNotContain("fila_padrao_id", CommandText);
            }

            return tabela.CreateDataReader();
        }
    }

    private static async Task<WebApplication> IniciarAsync(
        string? sqlState, bool tratarErros = true, SisnetsulDiretorioConsulta? consulta = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Configuration["ConnectionStrings:DefaultConnection"] = "Host=offline.invalid;Database=offline;Username=offline";
        builder.Configuration["Integracoes:Sisnetsul:ApiKey"] = "credencial-ficticia";
        builder.Services.AddControllers(opcoes =>
            {
                if (consulta is null) opcoes.Filters.Add(new SimularFalha(sqlState));
            })
            .AddApplicationPart(typeof(SisnetsulController).Assembly);
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("Administrador", politica => politica.RequireAssertion(_ => true));
        builder.Services.AddCors(opcoes =>
            opcoes.AddDefaultPolicy(cors => cors.WithOrigins(Origem).AllowAnyHeader().AllowAnyMethod()));
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ErrosApi>();
        if (consulta is null) builder.Services.AddScoped<SisnetsulDiretorioConsulta>();
        else builder.Services.AddSingleton(consulta);

        var app = builder.Build();
        app.UseCors();
        if (tratarErros)
        {
            app.UseExceptionHandler();
            app.UseStatusCodePages(ErrosApi.ResponderStatusAsync);
        }
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private sealed class SimularFalha(string? sqlState) : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context) =>
            throw (sqlState is { } codigo
                ? new PostgresException(MensagemInterna, "ERROR", "ERROR", codigo)
                : new InvalidOperationException(MensagemInterna));

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}
