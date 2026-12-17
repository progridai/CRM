using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ProgridPlus.Api.Comtele;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class ComteleHistoricoTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ListarDisparosPreparaParametrosAntesDeTentarAbrirConexao(int pagina)
    {
        var configuration = new ConfigurationBuilder().Build();
        var segredo = new ComteleSegredo(configuration);
        using var http = new HttpClient();
        var client = new ComteleClient(http, NullLogger<ComteleClient>.Instance, new HttpContextAccessor());
        var servico = new ComteleServico(configuration, segredo, client);

        // Sem configuração de banco, o Npgsql falha sem acessar a rede.
        // Uma tupla no CommandDefinition faz o Dapper falhar antes, com NotSupportedException.
        var erro = await Assert.ThrowsAsync<InvalidOperationException>(
            () => servico.ListarDisparosAsync(pagina, CancellationToken.None));

        Assert.Contains("ConnectionString", erro.Message);
    }
}
