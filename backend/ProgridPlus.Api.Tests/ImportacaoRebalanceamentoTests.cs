using ProgridPlus.Api.Importacoes;
using Xunit;
using static ProgridPlus.Api.Importacoes.ImportacaoRebalanceamento;

namespace ProgridPlus.Api.Tests;

public class ImportacaoRebalanceamentoTests
{
    [Fact]
    public void EquilibrarPreencheCarteiraVaziaEDeixaOsValoresProximos()
    {
        Cliente[] clientes = [new(10, 1, 30m, 0), new(11, 1, 30m, 0), new(12, 1, 30m, 0),
            new(20, 2, 30m, 0), new(21, 2, 30m, 0), new(22, 2, 30m, 0)];
        var resultado = Planejar(new("equilibrar"), [1, 2, 3], clientes, 180m);

        Assert.False(resultado.Insuficiente);
        Assert.Equal([new(10, 1, 3), new(20, 2, 3)], resultado.Movimentos);
        var destinos = resultado.Movimentos.ToDictionary(m => m.ClienteId, m => m.Para);
        Assert.All(clientes.GroupBy(c => destinos.GetValueOrDefault(c.Id, c.OperadorId)), g => Assert.Equal(60m, g.Sum(c => c.Valor)));
        Assert.Equal(resultado.Movimentos, Planejar(new("equilibrar"), [3, 2, 1], clientes.Reverse().ToArray(), 180m).Movimentos);
        Assert.Empty(Planejar(new("equilibrar"), [1, 2, 3], clientes.Select(c => c with
            { OperadorId = destinos.GetValueOrDefault(c.Id, c.OperadorId) }).ToArray(), 180m).Movimentos);
    }

    [Fact]
    public void TransferirPorQuantidadeDaUmClienteParaCadaDestinatariaAntesDeCompletarMetas()
    {
        Cliente[] clientes = [new(10, 1, 60m, 0), new(11, 1, 30m, 0), new(12, 1, 20m, 0), new(13, 1, 10m, 0)];
        var resultado = Planejar(new("transferir", QuantidadeClientes: 2), [1, 2, 3], clientes, 120m);

        Assert.Equal(3, resultado.Movimentos.Length);
        Assert.Equal(2, resultado.Movimentos.Count(m => m.Para == 2));
        Assert.Single(resultado.Movimentos, m => m.Para == 3);
        Assert.True(resultado.Insuficiente);
    }

    [Fact]
    public void TransferirPorPercentualConsideraTodaCargaEPreservaNaoMarcadas()
    {
        Cliente[] clientes = [new(10, 1, 30m, 0), new(11, 1, 25m, 0), new(12, 1, 15m, 0), new(99, 9, 130m, 0)];
        var resultado = Planejar(new("transferir", Percentual: 20), [1, 2], clientes, 200m);

        Assert.Equal([new(10, 1, 2), new(11, 1, 2)], resultado.Movimentos);
        Assert.False(resultado.Insuficiente);
    }

    [Fact]
    public void PrefereSemAtividadeDepoisAtividadeEPreservaPromessaQuandoHaAlternativa()
    {
        Cliente[] clientes = [new(10, 1, 100m, Prioridade(true, true, true)), new(11, 1, 70m, Prioridade(true, true, false)),
            new(12, 1, 40m, Prioridade(false, false, false)), new(13, 1, 20m, Prioridade(true, false, false)),
            new(14, 1, 10m, Prioridade(false, false, false))];

        var um = Planejar(new("transferir", QuantidadeClientes: 1), [1, 2], clientes, 240m);
        var quatro = Planejar(new("transferir", QuantidadeClientes: 4), [1, 2], clientes, 240m);
        Assert.Equal([new(12, 1, 2)], um.Movimentos);
        Assert.Equal([11L, 12L, 13L, 14L], quatro.Movimentos.Select(m => m.ClienteId));
    }

    [Fact]
    public void SoMovePromessaDepoisDasAlternativasDeTodasAsDoadoras()
    {
        Cliente[] clientes = [new(10, 1, 80m, 3), new(11, 1, 70m, 3), new(20, 2, 30m, 2), new(21, 2, 20m, 1)];
        Assert.Equal([new(21, 2, 3)], Planejar(new("transferir", QuantidadeClientes: 1), [1, 2, 3], clientes, 200m).Movimentos);
        Assert.Contains(new Movimento(10, 1, 3), Planejar(new("transferir", QuantidadeClientes: 2), [1, 2, 3], clientes, 200m).Movimentos);
    }

    [Fact]
    public void NaoMoveClientesComResponsaveisMisturadosNemRetiraOUnicoClienteDaDoadora()
    {
        Cliente[] clientes = [new(10, 1, 100m, 0, Movivel: false), new(10, 2, 80m, 0, Movivel: false), new(11, 1, 20m, 0)];
        var resultado = Planejar(new("equilibrar"), [1, 2, 3, 4], clientes, 200m);
        Assert.Equal([new(11, 1, 3)], resultado.Movimentos);
        Assert.True(resultado.Insuficiente);
    }

    [Theory]
    [InlineData(true, false, false, false, true)]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, false, false, true, false)]
    public void LimparSoReiniciaNegocioExclusivoDoMesSemTrabalho(
        bool vinculoNoMes, bool outroMes, bool atividade, bool historicoExtra, bool esperado) =>
        Assert.Equal(esperado, PodeReiniciar(vinculoNoMes, outroMes, atividade, historicoExtra));

    [Theory]
    [InlineData("{\"modo\":\"transferir\",\"percentual\":51}")]
    [InlineData("{\"modo\":\"transferir\",\"quantidadeClientes\":0}")]
    [InlineData("{\"modo\":\"transferir\",\"percentual\":10,\"quantidadeClientes\":1}")]
    [InlineData("{\"modo\":\"equilibrar\",\"movimentos\":[]}")]
    public void RejeitaParametrosInvalidosOuMovimentosDoCliente(string json) =>
        Assert.Throws<ArgumentException>(() => LerParametros(json, true));

    [Fact]
    public void RebalanceamentoExigeAdministrador() =>
        Assert.Throws<UnauthorizedAccessException>(() => LerParametros("""{"modo":"equilibrar"}""", false));
}
