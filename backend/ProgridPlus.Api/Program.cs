using ProgridPlus.Api.Infraestrutura;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ProgridPlus.Api.Assertiva;
using ProgridPlus.Api.Comtele;
using ProgridPlus.Api.Auth;
using ProgridPlus.Api.Contatos;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Importacoes;
using ProgridPlus.Api.Seguranca;
using ProgridPlus.Api.Suporte;
using ProgridPlus.Api.Voip;
using ProgridPlus.Api.Webhooks;
using ProgridPlus.Api.WhatsApp;

var builder = WebApplication.CreateBuilder(args);

// Os logs de início e fim de requisição incluem a query string, que pode conter o token do webhook.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
}

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ErrosApi>();
builder.Services.AdicionarCompressaoNegocios();
builder.Services.AddEndpointsApiExplorer();

// IHttpContextAccessor: necessario para o CrmAcessoHandler disponibilizar o UsuarioId
builder.Services.AddHttpContextAccessor();

// CORS Config
var frontendOrigin = builder.Configuration.GetValue<string>("Cors:FrontendOrigin") ?? "http://localhost:5174";
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(frontendOrigin)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
    });
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Missing DefaultConnection string");

// AppDbContext: acesso de leitura ao schema seguranca (tabela usuario).
// Nao gerencia migrations - o schema seguranca e de responsabilidade do WebApolice.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// CrmDbContext: responsavel exclusivamente pelo schema crm.
// Todas as migrations do CRM sao aplicadas por este contexto.
builder.Services.AddDbContext<CrmDbContext>(options =>
    options.UseNpgsql(connectionString,
        npgsql => npgsql.MigrationsHistoryTable("__efmigrationshistory", "crm")));

// SegurancaConsulta: executa a query de acesso CRM no schema seguranca (somente leitura).
// Registrado como Scoped para ter a mesma vida util da request HTTP.
builder.Services.AddScoped<SegurancaConsulta>();

// Contatos: leitura e manutenção dos telefones compartilhados com o WebApólice.
builder.Services.AddScoped<ContatosConsulta>();
builder.Services.AddScoped<ContatoTelefoneComando>();
builder.Services.AddScoped<ContatoEmailComando>();
builder.Services.AddScoped<ClienteObservacaoComando>();
builder.Services.AddScoped<CadastroClienteComando>();
builder.Services.AddScoped<WebhookTokens>();

// NegociosConsulta: executa queries de leitura no schema crm.
builder.Services.AddScoped<ProgridPlus.Api.Negocios.NegociosConsulta>();
builder.Services.AddScoped<ProgridPlus.Api.Indicadores.IndicadoresServico>();
builder.Services.AddScoped<ProgridPlus.Api.Negocios.EtiquetasNegocioServico>();
builder.Services.AddScoped<ProgridPlus.Api.Negocios.AtividadeTipoServico>();
builder.Services.AddScoped<ProgridPlus.Api.Negocios.AtividadeAtalhosConsulta>();

// NegocioComando: serviço de escrita no schema crm (criação de negócios).
builder.Services.AddScoped<ProgridPlus.Api.Negocios.NegocioComando>();
builder.Services.AddScoped<ProgridPlus.Api.Negocios.AtividadeAtalhoComando>();

// Importação de planilhas de inadimplência para o Kanban.
builder.Services.AddScoped<ImportacaoNegociosServico>();
builder.Services.AddScoped<ImportacaoOperacoesServico>();
// Integração WhatsApp/Sisnetsul. A chave é lida somente da configuração do processo.
builder.Services.AddHttpClient<SisnetsulWhatsAppClient>(client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddHttpClient<SisnetsulCatalogoClient>(client =>
    {
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.MaxResponseContentBufferSize = 10 * 1024 * 1024;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
builder.Services.AddScoped<SisnetsulSincronizador>();
builder.Services.AddScoped<SisnetsulDiretorioConsulta>();
builder.Services.AddHostedService<SisnetsulSincronizacaoWorker>();
builder.Services.AddSingleton<SisnetsulProcessadorWebhook>();
builder.Services.AddSingleton<SisnetsulAlertas>();
builder.Services.AddHostedService<SisnetsulWebhookWorker>();
builder.Services.AddScoped<WhatsAppServico>();

builder.Services.AddSingleton<ComteleSegredo>();
builder.Services.AddScoped<ComteleServico>();
builder.Services.AddHttpClient<ComteleClient>(client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddSingleton<VoipSegredo>();
builder.Services.AddSingleton<VoipClient>();
builder.Services.AddScoped<VoipServico>();
builder.Services.AddHttpClient(VoipClient.NomeHttpClient, client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
builder.Services.AddSingleton<AssertivaSegredo>();
builder.Services.AddSingleton<AssertivaClient>();
builder.Services.AddScoped<AssertivaServico>();
builder.Services.AddHostedService<AssertivaRetencao>();
builder.Services.AddHttpClient(AssertivaClient.NomeHttpClient, client =>
    {
        client.BaseAddress = new Uri("https://api.assertivasolucoes.com.br/");
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.MaxResponseContentBufferSize = 2 * 1024 * 1024;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
builder.Services.Configure<SuporteOpcoes>(builder.Configuration.GetSection("Suporte"));
builder.Services.AddHttpClient(SuporteWebhookServico.NomeHttpClient, client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
builder.Services.AddHostedService<SuporteWebhookServico>();

// Authentication via Keycloak JWT Bearer
var authority = builder.Configuration.GetValue<string>("Authentication:Authority")
    ?? throw new InvalidOperationException("Missing Authentication:Authority");
var audience = builder.Configuration.GetValue<string>("Authentication:Audience") ?? "account";
var requireHttps = builder.Configuration.GetValue<bool>("Authentication:RequireHttpsMetadata");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = authority;
        options.RequireHttpsMetadata = requireHttps;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = authority,
            ValidateAudience = true,
            ValidAudiences = new[] { audience, "webapolice-web", "account" },
            ValidateLifetime = true,
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                var metadados = ctx.HttpContext.GetEndpoint()?.Metadata;
                if (metadados?.GetMetadata<SuporteAnonimoAttribute>() is not null
                    || metadados?.GetOrderedMetadata<IAuthorizeData>().Any(
                        atributo => atributo.Policy == WebhookClientesAutenticacao.NomeEsquema) == true)
                    ctx.NoResult();
                return Task.CompletedTask;
            },
            OnChallenge = KeycloakBackchannel.ResponderFalhaAsync,
            OnAuthenticationFailed = ctx =>
            {
                var logger = ctx.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>();
                logger.LogWarning("Falha na autenticação JWT. Tipo={Tipo} TraceId={TraceId}",
                    ctx.Exception.GetType().Name, ctx.HttpContext.TraceIdentifier);
                return Task.CompletedTask;
            }
        };
    })
    .AddScheme<AuthenticationSchemeOptions, WebhookClientesAutenticacao>(WebhookClientesAutenticacao.NomeEsquema, _ => { });
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<ILogger<KeycloakBackchannel>, IHttpContextAccessor>((options, logger, contexto) =>
    {
        options.BackchannelHttpHandler = new KeycloakBackchannel(new HttpClientHandler(), logger, contexto);
    });

// Transforma realm_access.roles em ClaimTypes.Role do .NET
builder.Services.AddTransient<IClaimsTransformation, TransformadorRolesDoRealm>();

// Authorization: policy "CrmAcesso" - valida acesso ao CRM via seguranca.usuario
builder.Services.AddScoped<IAuthorizationHandler, CrmAcessoHandler>();
builder.Services.AddAuthorization(options =>
{
    // Policy padrao: qualquer endpoint [Authorize] sem policy explicita exige CrmAcesso
    options.DefaultPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .AddRequirements(new CrmAcessoRequirement())
        .Build();

    // Policy nomeada para uso explicito: [Authorize(Policy = "CrmAcesso")]
    options.AddPolicy("CrmAcesso", policy =>
        policy.RequireAuthenticatedUser()
              .AddRequirements(new CrmAcessoRequirement()));

    // Enquanto não existe um módulo/permissão próprios no WebApólice, as configurações
    // técnicas ficam restritas aos perfis que já possuem acesso_total.
    options.AddPolicy("Administrador", policy =>
        policy.RequireAuthenticatedUser()
              .AddRequirements(new CrmAcessoRequirement(exigirAcessoTotal: true)));

    options.AddPolicy(WebhookClientesAutenticacao.NomeEsquema, policy =>
        policy.AddAuthenticationSchemes(WebhookClientesAutenticacao.NomeEsquema).RequireAuthenticatedUser());

    options.AddPolicy("Assertiva", policy =>
        policy.RequireAuthenticatedUser()
              .AddRequirements(new CrmAcessoRequirement(exigirAssertiva: true)));

    options.AddPolicy("DiscadorVoip", policy =>
        policy.RequireAuthenticatedUser()
              .AddRequirements(new CrmAcessoRequirement(exigirDiscadorVoip: true)));

    options.AddPolicy("Comtele", policy =>
        policy.RequireAuthenticatedUser()
              .AddRequirements(new CrmAcessoRequirement(exigirComtele: true)));
});

var app = builder.Build();

// Aplica migrations do schema crm automaticamente na inicializacao.
// O schema seguranca e gerenciado exclusivamente pelo WebApolice.
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    string? ultimaMigration = null;
    try
    {
        var crmDb = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        ultimaMigration = crmDb.Database.GetMigrations().LastOrDefault();
        logger.LogInformation("Última migration do CRM conhecida pelo assembly: {MigrationId}.", ultimaMigration);
        crmDb.Database.Migrate();
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Falha ao aplicar migrations do schema crm. Última migration conhecida: {MigrationId}.",
            ultimaMigration);
    }
}

app.UseCors("FrontendPolicy");
app.UseExceptionHandler();
app.UseStatusCodePages(ErrosApi.ResponderStatusAsync);
app.UseAuthentication();
app.UseAuthorization();
app.UsarCompressaoNegocios();
app.MapControllers();

app.Run();
