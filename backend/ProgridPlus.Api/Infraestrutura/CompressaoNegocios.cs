using Microsoft.AspNetCore.ResponseCompression;

namespace ProgridPlus.Api.Infraestrutura;

public static class CompressaoNegocios
{
    public static IServiceCollection AdicionarCompressaoNegocios(this IServiceCollection services) =>
        services.AddResponseCompression(opcoes =>
        {
            opcoes.EnableForHttps = true;
            opcoes.MimeTypes = ["application/json"];
            opcoes.Providers.Add<BrotliCompressionProvider>();
            opcoes.Providers.Add<GzipCompressionProvider>();
        });

    public static IApplicationBuilder UsarCompressaoNegocios(this IApplicationBuilder app) =>
        app.UseWhen(
            contexto => HttpMethods.IsGet(contexto.Request.Method) &&
                (contexto.Request.Path.Equals("/api/negocios") || contexto.Request.Path.Equals("/api/negocios/")),
            ramo => ramo.UseResponseCompression());
}
