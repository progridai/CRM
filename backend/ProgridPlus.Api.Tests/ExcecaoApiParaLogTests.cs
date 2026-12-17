using System.Data;
using Dapper;
using ProgridPlus.Api.Infraestrutura;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class ExcecaoApiParaLogTests
{
    [Fact]
    public void PreservaMensagemDoDapperEStackSemIncluirValorDaLinha()
    {
        using var tabela = new DataTable();
        tabela.Columns.Add("Id", typeof(string));
        tabela.Rows.Add("segredo-ficticio");
        using var leitor = tabela.CreateDataReader();
        var original = Assert.Throws<InvalidOperationException>(() => leitor.GetRowParser<RegistroPosicional>());

        var segura = new ExcecaoApiParaLog(original);

        Assert.Equal(original.Message, segura.Message);
        Assert.Contains("GenerateDeserializerFromMap", segura.StackTrace);
        Assert.DoesNotContain("segredo-ficticio", segura.ToString());
    }

    [Fact]
    public void MascaraMensagemArbitrariaEConservaLugarDaFalha()
    {
        var original = Assert.Throws<InvalidOperationException>(() => Lancar());
        var segura = new ExcecaoApiParaLog(original);

        Assert.Contains("omitida", segura.Message);
        Assert.Contains(nameof(Lancar), segura.StackTrace);
        Assert.DoesNotContain("segredo-ficticio", segura.ToString());
        Assert.Null(segura.InnerException);
        Assert.Empty(segura.Data);
    }

    private static void Lancar() => throw new InvalidOperationException("Password=segredo-ficticio",
        new Exception("Authorization: Bearer segredo-ficticio"));

    private sealed record RegistroPosicional(long Id);
}
