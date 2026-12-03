using System.Text.Json;
using ProgridPlus.Api.Assertiva;
using ProgridPlus.Api.Contatos;
using Xunit;

namespace ProgridPlus.Api.Tests;

public class ContatoEmailTests
{
    [Theory]
    [InlineData("  Cliente+crm@exemplo.com  ", "Cliente+crm@exemplo.com")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void NormalizaEmailOuRemocao(string? entrada, string? esperado) =>
        Assert.Equal(esperado, ContatoEmailComando.Normalizar(entrada));

    [Theory]
    [InlineData("cliente")]
    [InlineData("cliente@")]
    [InlineData("Cliente <cliente@exemplo.com>")]
    [InlineData("cliente@exemplo.com\r\nBcc:outro@exemplo.com")]
    public void RejeitaEmailInvalido(string entrada) =>
        Assert.Throws<FormatException>(() => ContatoEmailComando.Normalizar(entrada));

    [Fact]
    public void RemocaoExigeCampoEmailExplicito()
    {
        var opcoes = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        foreach (var corpo in new[] { """{"email":null}""", """{"email":""}""" })
        {
            var request = JsonSerializer.Deserialize<AtualizarEmailRequest>(corpo, opcoes)!;
            Assert.Null(ContatoEmailComando.Normalizar(request.Email));
        }
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<AtualizarEmailRequest>("{}", opcoes));
    }

    [Theory]
    [InlineData("  Cliente@exemplo.com  ", null, true)]
    [InlineData(null, "CLIENTE@exemplo.com", true)]
    [InlineData("outro@exemplo.com", "CLIENTE@exemplo.com", false)]
    public void ReaproveitaEmailAtivoIgualUsandoValorNormalizadoQuandoValorEstaVazio(
        string? valor, string? valorNormalizado, bool reaproveita)
    {
        var registro = new ContatoEmailComando.EmailExistente(42, valor, valorNormalizado, "Cadastro original");

        Assert.Same(reaproveita ? registro : null,
            ContatoEmailComando.EncontrarEmailAtivo([registro], "cliente@exemplo.com"));
    }

    [Theory]
    [InlineData("ATUAL@exemplo.com", "atual@exemplo.com", null, false)]
    [InlineData("novo@exemplo.com", null, null, true)]
    [InlineData("novo@exemplo.com", "atual@exemplo.com", "ATUAL@exemplo.com", true)]
    public void InclusaoIgnoraDuplicataEAceitaSubstituicaoConfirmada(
        string encontrado, string? atual, string? confirmado, bool deveGravar) =>
        Assert.Equal(deveGravar, AssertivaServico.DeveGravarEmail(encontrado, atual, confirmado));

    [Theory]
    [InlineData(null)]
    [InlineData("desatualizado@exemplo.com")]
    public void InclusaoRecusaSubstituicaoSemConfirmacaoDoEmailAtual(string? confirmado)
    {
        var erro = Assert.Throws<AssertivaFalha>(() =>
            AssertivaServico.DeveGravarEmail("novo@exemplo.com", "atual@exemplo.com", confirmado));
        Assert.Equal(409, erro.Status);
        Assert.Equal("email_alterado", erro.Codigo);
    }

    [Fact]
    public void InclusaoRecusaConfirmacaoFeitaAntesDaRemocaoDoEmailAtual()
    {
        var erro = Assert.Throws<AssertivaFalha>(() =>
            AssertivaServico.DeveGravarEmail("novo@exemplo.com", null, "antigo@exemplo.com"));
        Assert.Equal(409, erro.Status);
    }
}
