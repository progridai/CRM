using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Routing;
using Npgsql;

namespace ProgridPlus.Api.Infraestrutura;

internal sealed class ErrosApi(ILogger<ErrosApi> logger, IConfiguration configuracao) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excecao, CancellationToken ct)
    {
        if (contexto.Response.HasStarted || ct.IsCancellationRequested) return false;

        var (status, titulo, detalhe) = Classificar(contexto.Request.Path, excecao);
        var endpoint = contexto.Features.Get<IExceptionHandlerFeature>()?.Endpoint ?? contexto.GetEndpoint();
        var rota = (endpoint as RouteEndpoint)?.RoutePattern.RawText;
        logger.LogError(new ExcecaoApiParaLog(excecao),
            "Falha na API. Rota {Rota}, HTTP {Status}, tipo {Tipo}, SQLSTATE {SqlState}, traceId {TraceId}.",
            rota, status, excecao.GetType().Name,
            (excecao as PostgresException)?.SqlState, contexto.TraceIdentifier);
        var extensoes = new Dictionary<string, object?> { ["traceId"] = contexto.TraceIdentifier };
        if (status == StatusCodes.Status500InternalServerError)
        {
            var filtro = new CredenciaisDiagnostico(configuracao, contexto.Request);
            var pilha = excecao.StackTrace;
            extensoes["rota"] = filtro.Limpar(contexto.Request.Path.Value ?? "");
            extensoes["horario"] = DateTimeOffset.UtcNow;
            extensoes["tipoExcecao"] = excecao.GetType().FullName;
            extensoes["mensagemExcecao"] = filtro.Limpar(excecao.Message);
            extensoes["pontoFalha"] = filtro.Limpar(pilha?.Split('\n', 2)[0].Trim()
                ?? $"{excecao.TargetSite?.DeclaringType?.FullName}.{excecao.TargetSite?.Name}");
            // ToString inclui as exceções internas, suas pilhas e os dados adicionais do PostgreSQL.
            extensoes["stackTrace"] = filtro.Limpar(excecao.ToString());
        }
        await ResponderAsync(contexto, status, titulo, detalhe, extensoes);
        return true;
    }

    public static Task ResponderStatusAsync(StatusCodeContext statusContexto)
    {
        var contexto = statusContexto.HttpContext;
        var status = contexto.Response.StatusCode;
        var titulo = status switch
        {
            StatusCodes.Status401Unauthorized => "Autenticação necessária.",
            StatusCodes.Status403Forbidden => "Acesso negado.",
            StatusCodes.Status404NotFound => "Rota ou recurso não encontrado.",
            _ => "Não foi possível concluir a solicitação.",
        };
        return ResponderAsync(contexto, status, titulo, null);
    }

    private static Task ResponderAsync(HttpContext contexto, int status, string titulo, string? detalhe,
        Dictionary<string, object?>? extensoes = null) =>
        Results.Problem(statusCode: status, title: titulo, detail: detalhe,
            extensions: extensoes ?? new Dictionary<string, object?> { ["traceId"] = contexto.TraceIdentifier })
            .ExecuteAsync(contexto);

    private static (int Status, string Titulo, string? Detalhe) Classificar(PathString rota, Exception excecao)
    {
        var rotaSisnetsul = rota.StartsWithSegments("/api/whatsapp/sisnetsul")
            || rota.StartsWithSegments("/api/integracoes/whatsapp");
        if (rotaSisnetsul && excecao is PostgresException postgres)
        {
            if (postgres.SqlState is PostgresErrorCodes.UndefinedTable or PostgresErrorCodes.UndefinedColumn)
                return (503, "Estrutura da integração Sisnetsul indisponível.",
                    "Verifique se as migrations do schema crm foram aplicadas no banco usado pela API.");
            if (postgres.SqlState == PostgresErrorCodes.InsufficientPrivilege)
                return (503, "Estrutura da integração Sisnetsul inacessível.",
                    "Verifique as permissões da API para ler as tabelas do schema crm.");
        }
        if (excecao is NpgsqlException { IsTransient: true })
            return (503, "Banco de dados temporariamente indisponível.",
                "Tente novamente em instantes. Se o problema continuar, informe o identificador do erro ao suporte.");

        return (500, "Não foi possível concluir a solicitação.",
            "Informe o identificador do erro ao suporte.");
    }
}
