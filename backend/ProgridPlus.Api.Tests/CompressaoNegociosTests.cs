using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using ProgridPlus.Api.Infraestrutura;
using Xunit;

namespace ProgridPlus.Api.Tests;

public class CompressaoNegociosTests
{
    [Theory]
    [InlineData("/api/negocios", "application/json", "br", "br")]
    [InlineData("/api/negocios/", "application/json", "gzip", "gzip")]
    [InlineData("/api/negocios", "application/json", "identity", null)]
    [InlineData("/api/negocios", "text/plain", "gzip", null)]
    [InlineData("/api/negocios/etapas", "application/json", "br", null)]
    public async Task ComprimeApenasJsonDaListagem(string rota, string tipo, string aceitar, string? esperado)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AdicionarCompressaoNegocios();
        await using var app = builder.Build();
        app.UsarCompressaoNegocios();
        app.MapGet("/{**rota}", () => Results.Text(new string('a', 1024), tipo));
        await app.StartAsync();

        using var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost");
        client.DefaultRequestHeaders.AcceptEncoding.Add(new StringWithQualityHeaderValue(aceitar));
        using var response = await client.GetAsync(rota);

        response.EnsureSuccessStatusCode();
        Assert.Equal(esperado, response.Content.Headers.ContentEncoding.SingleOrDefault());
        if (esperado is not null)
            Assert.Contains("Accept-Encoding", response.Headers.Vary);
    }
}
