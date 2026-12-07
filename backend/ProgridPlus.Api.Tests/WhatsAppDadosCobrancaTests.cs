using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class WhatsAppDadosCobrancaTests
{
    [Theory]
    [InlineData(new[] { 202610 }, "10/2026")]
    [InlineData(new[] { 202611, 202610 }, "10 e 11/26")]
    [InlineData(new[] { 202611, 202609, 202610 }, "09, 10 e 11/26")]
    [InlineData(new[] { 202601, 202512 }, "12/25 e 01/26")]
    [InlineData(new[] { 202611, 202610, 202610 }, "10 e 11/26")]
    [InlineData(new[] { 202610, 202610 }, "10/2026")]
    [InlineData(new[] { 202601, 202511, 202512 }, "11/25, 12/25 e 01/26")]
    public void FormataCompetenciasEmOrdemSemRepeticao(int[] competencias, string esperado) =>
        Assert.Equal(esperado, WhatsAppDadosCobranca.FormatarParcelas(
            competencias.Select(valor => ((short)(valor % 100), (short)(valor / 100)))));

    [Theory]
    [InlineData(new string?[] { "POSTALES 379", "postales 380" }, "Postales")]
    [InlineData(new string?[] { "AAFCORSAN 633 VG MIGRACAO FOLHA - 93.104.633 ANT 459" }, "Aafcorsan")]
    [InlineData(new string?[] { "AEA 93.701.089 VG - ANTIGA 393 ENCAMPADA" }, "AEA")]
    [InlineData(new string?[] { "POSTALES - 379", "FAEC 380" }, "Postales e Faec")]
    [InlineData(new string?[] { "ASSOCIAÇÃO DE MORADORES 379", "FAEC 380", "AEA 93.701.089" }, "Associação de Moradores, Faec e AEA")]
    [InlineData(new string?[] { null, "   ", "93.701.089" }, "Seguro padrão")]
    [InlineData(new string?[] { null, "POSTALES 379" }, "Postales")]
    public void LimpaCodigosENomesRepetidosSemInventarUmNome(string?[] origens, string esperado) =>
        Assert.Equal(esperado, WhatsAppDadosCobranca.FormatarSeguro(origens, "Seguro padrão"));
}
