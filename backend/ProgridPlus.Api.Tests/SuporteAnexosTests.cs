using Microsoft.AspNetCore.Http;
using ProgridPlus.Api.Suporte;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SuporteAnexosTests
{
    [Theory]
    [InlineData("dados.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("dados.xls", "application/vnd.ms-excel")]
    [InlineData("dados.csv", "application/vnd.ms-excel")]
    [InlineData("dados.csv", "text/csv")]
    [InlineData("dados.csv", "application/csv")]
    [InlineData("dados.XLSX", "application/octet-stream")]
    [InlineData("dados.xls", "application/octet-stream")]
    [InlineData("dados.csv", "application/octet-stream")]
    [InlineData("dados.csv", "text/plain")]
    [InlineData("dados.xlsx", "")]
    [InlineData("dados.xls", "")]
    [InlineData("dados.csv", "")]
    [InlineData("print.png", "image/png")]
    [InlineData("foto.jpeg", "image/jpeg")]
    [InlineData("documento.pdf", "application/pdf")]
    public void AceitaMimeCompativelComExtensao(string nome, string tipo)
    {
        using var conteudo = new MemoryStream([0]);
        Assert.True(SuporteAnexos.Valido(CriarArquivo(conteudo, nome, tipo)));
    }

    [Theory]
    [InlineData("programa.exe", "application/octet-stream")]
    [InlineData("dados.xlsx", "image/png")]
    [InlineData("dados.xls", "text/plain")]
    [InlineData("csv", "text/csv")]
    [InlineData("print.png", "application/octet-stream")]
    [InlineData("documento.pdf", "application/octet-stream")]
    [InlineData("documento.pdf", "")]
    public void RejeitaMimeIncompativelComExtensao(string nome, string tipo)
    {
        using var conteudo = new MemoryStream([0]);
        Assert.False(SuporteAnexos.Valido(CriarArquivo(conteudo, nome, tipo)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(SuporteAnexos.MaxPorArquivo, true)]
    [InlineData(SuporteAnexos.MaxPorArquivo + 1, false)]
    public void ValidaLimiteDeTamanho(int tamanho, bool valido)
    {
        using var conteudo = new MemoryStream(new byte[tamanho]);
        Assert.Equal(valido, SuporteAnexos.Valido(CriarArquivo(conteudo, "dados.csv", "text/csv")));
    }

    [Fact]
    public void UsaTipoBinarioParaServirAnexoSemMime()
    {
        using var conteudo = new MemoryStream([0]);
        var arquivo = new FormFile(conteudo, 0, conteudo.Length, "arquivos", "dados.csv")
        {
            Headers = new HeaderDictionary()
        };

        Assert.True(SuporteAnexos.Valido(arquivo));
        Assert.Equal("application/octet-stream", SuporteAnexos.TipoDeConteudo(arquivo));
    }

    private static FormFile CriarArquivo(MemoryStream conteudo, string nome, string tipo) =>
        new(conteudo, 0, conteudo.Length, "arquivos", nome) { Headers = new HeaderDictionary(), ContentType = tipo };
}
