using System.Data;
using Dapper;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SisnetsulDiretorioTests
{
    [Fact]
    public void ConfiguracaoAceitaNumeroLegadoQuandoAColunaNaoEInteger()
    {
        using var tabela = new DataTable();
        (string Nome, Type Tipo)[] colunas =
        [
            ("IntegracaoId", typeof(long)), ("PublicId", typeof(Guid)), ("Nome", typeof(string)),
            ("Fornecedor", typeof(string)), ("BaseUrl", typeof(string)), ("EndpointDisparo", typeof(string)),
            ("Canal", typeof(string)), ("TemplatePadrao", typeof(string)), ("TemplateLanguage", typeof(string)),
            ("MensagemTemplate", typeof(string)), ("SeguroPadrao", typeof(string)), ("AbrirAtendimento", typeof(bool)),
            ("FilaDisparo", typeof(string)), ("AgenteDisparo", typeof(string)), ("TimeoutSegundos", typeof(short)),
            ("AtualizadoEm", typeof(DateTime)), ("AtualizadoPor", typeof(string)), ("FilaPadraoId", typeof(long)),
            ("CanalSincronizado", typeof(bool)),
        ];
        foreach (var (nome, tipo) in colunas) tabela.Columns.Add(nome, tipo);
        tabela.Rows.Add(1L, Guid.Empty, "Sisnetsul", "Sisnet", "https://exemplo.test", "/disparoMeta",
            "550000000000", "template", "pt_BR", "Olá", "Exemplo", false, DBNull.Value, DBNull.Value,
            (short)30, DateTime.UnixEpoch, DBNull.Value, DBNull.Value, false);
        using var leitor = tabela.CreateDataReader();
        Assert.True(leitor.Read());

        var config = leitor.GetRowParser<WhatsAppConfiguracaoInterna>()(leitor);

        Assert.Equal(30, config.TimeoutSegundos);
        Assert.Null(config.FilaPadraoId);
        Assert.False(config.CanalSincronizado);
    }
}
