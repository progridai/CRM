using ProgridPlus.Api.Contatos;
using ProgridPlus.Api.Importacoes;
using Xunit;

namespace ProgridPlus.Api.Tests;

public class CadastroClienteTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 3);
    private static readonly CriarClienteRequest Basico = new("F", "529.982.247-25", "Cliente Teste",
        "1989-06-15", null, null, null);

    [Theory]
    [InlineData("529.982.247-25", 1, true)]
    [InlineData("012.345.678-90", 1, true)]
    [InlineData("52998224724", 1, false)]
    [InlineData("11111111111", 1, false)]
    [InlineData("04.252.011/0001-10", 2, true)]
    [InlineData("04252011000111", 2, false)]
    [InlineData("00000000000000", 2, false)]
    [InlineData("52998224725", 2, false)]
    [InlineData("", 1, false)]
    public void ValidaDigitosVerificadores(string documento, short tipo, bool esperado) =>
        Assert.Equal(esperado, DocumentoCadastro.Valido(documento, tipo));

    [Fact]
    public void NormalizaCadastroEUsaMesmasRegrasDosContatosExistentes()
    {
        var cadastro = CadastroClienteComando.Normalizar(Basico with
        {
            Nome = "  ANA  da\tSILVA  ", Sexo = 2, Telefone = "(11) 91234-5678", Email = "  Ana@Example.test  ",
        }, Hoje);

        Assert.Equal(1, cadastro.TipoPessoa);
        Assert.Equal("52998224725", cadastro.Documento);
        Assert.Equal("ANA da SILVA", cadastro.Nome);
        Assert.Equal(new DateOnly(1989, 6, 15), cadastro.Nascimento);
        Assert.Equal((short?)2, cadastro.Sexo);
        Assert.Equal("Ana@Example.test", cadastro.Email);
        var telefone = Assert.IsType<ContatoTelefoneComando.TelefoneNormalizado>(cadastro.Telefone);
        Assert.Equal("CELULAR", telefone.Tipo);
        Assert.Equal("(11) 91234-5678", telefone.Valor);
        Assert.Equal("11912345678", telefone.ValorNormalizado);
        Assert.True(telefone.Principal);
    }

    [Fact]
    public void PessoaJuridicaAceitaFundacaoETelefoneFixo()
    {
        var cadastro = CadastroClienteComando.Normalizar(Basico with
        {
            TipoPessoa = "J", Documento = "04.252.011/0001-10", DataNascimento = "1900-01-01", Telefone = "1134567890",
        }, Hoje);
        Assert.Equal(2, cadastro.TipoPessoa);
        Assert.Equal(new DateOnly(1900, 1, 1), cadastro.Nascimento);
        Assert.Equal("TELEFONE", cadastro.Telefone?.Tipo);
        Assert.Null(cadastro.Sexo);
    }

    [Fact]
    public void PessoaJuridicaRecusaSexo()
    {
        var request = Basico with { TipoPessoa = "J", Documento = "04252011000110", Sexo = 1 };
        Assert.Equal("Sexo só pode ser informado para pessoa física.",
            Assert.Throws<ArgumentException>(() => CadastroClienteComando.Normalizar(request, Hoje)).Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("03/12/2026")]
    [InlineData("2026-12-04")]
    [InlineData("1899-12-31")]
    [InlineData("2026-02-30")]
    public void RecusaDataAusenteOuInvalida(string? data) =>
        Assert.Throws<ArgumentException>(() => CadastroClienteComando.Normalizar(Basico with { DataNascimento = data }, Hoje));

    [Fact]
    public void ValidaContatoSexoENomeAntesDeGravar()
    {
        Assert.Throws<ArgumentException>(() => CadastroClienteComando.Normalizar(Basico with { Telefone = "123" }, Hoje));
        Assert.Throws<FormatException>(() => CadastroClienteComando.Normalizar(Basico with { Email = "nome <a@b.test>" }, Hoje));
        Assert.Throws<ArgumentException>(() => CadastroClienteComando.Normalizar(Basico with { Email = new string('a', 60) + "@" + new string('b', 60) + "." + new string('c', 60) + ".test" }, Hoje));
        Assert.Throws<ArgumentException>(() => CadastroClienteComando.Normalizar(Basico with { Nome = new string('a', 151) }, Hoje));
        Assert.Throws<ArgumentException>(() => CadastroClienteComando.Normalizar(Basico with { Sexo = 3 }, Hoje));
    }

    [Theory]
    [InlineData("52998224725", 0, true)]
    [InlineData("52998224725", 1, false)]
    [InlineData("52998224725", 2, false)]
    [InlineData("52998224724", 0, false)]
    [InlineData("11111111111", 0, false)]
    [InlineData(null, 0, false)]
    public void ImportacaoSoSinalizaCpfValidoNaoEncontrado(string? cpf, int encontrados, bool esperado)
    {
        var paraCadastro = ImportacaoNegociosServico.CpfParaCadastro(cpf, encontrados);
        var original = new ImportacaoLinhaOriginal("Estipulante", "1", "Nome", cpf ?? "", "11/2026", "", "", "5", "", "");
        using var excel = new MemoryStream(PlanilhaPendenciasXlsx.Gerar([new ImportacaoPendenciaLinha(original, "")]));
        var linha = Assert.Single(PlanilhaXlsxLeitor.Ler(excel).Linhas);
        var log = ImportacaoNegociosServico.Log(linha, "nao_importado", "Motivo preservado.", 5, null, paraCadastro);

        Assert.Equal(esperado, log.ClienteNaoEncontrado);
        Assert.Equal(esperado ? cpf : null, log.CpfParaCadastro);
        Assert.Equal("Motivo preservado.", log.Mensagem);
        if (esperado) Assert.StartsWith("***.***.", log.Cpf);
    }
}
