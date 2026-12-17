using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ProgridPlus.Api.Data;
using Xunit;
using Xunit.Abstractions;

namespace ProgridPlus.Api.Tests;

public sealed class SisnetsulMigracoesTests(ITestOutputHelper output)
{
    private const string Anterior = "20261209130000_AdicionarExclusaoLogicaAtividade";
    private const string Sisnetsul = "20261216020000_SincronizarCatalogoSisnetsul";

    private const string Reparo = "20261217090000_RepararEstruturaSisnetsul";

    private static CrmDbContext CriarContexto() => new(new DbContextOptionsBuilder<CrmDbContext>()
        .UseNpgsql("Host=offline.invalid;Database=offline;Username=offline",
            npgsql => npgsql.MigrationsHistoryTable("__efmigrationshistory", "crm"))
        .Options);

    [Fact]
    public void ListaMigracoesDoCrmSemConectarAoBanco()
    {
        using var contexto = CriarContexto();
        var ids = contexto.Database.GetMigrations().ToArray();
        foreach (var id in ids.Where(id => string.CompareOrdinal(id, Anterior) >= 0))
            output.WriteLine(id);

        Assert.Contains(Anterior, ids);
        Assert.Contains(Sisnetsul, ids);
        Assert.Contains(Reparo, ids);
        Assert.True(Array.IndexOf(ids, Anterior) < Array.IndexOf(ids, Sisnetsul));
        Assert.True(Array.IndexOf(ids, Sisnetsul) < Array.IndexOf(ids, Reparo));
    }

    [Fact]
    public void GeraReparoMesmoQuandoOMarcoOriginalJaFoiAplicado()
    {
        using var contexto = CriarContexto();
        var migrador = contexto.GetService<IMigrator>();
        var script = migrador.GenerateScript(Sisnetsul, Reparo, MigrationsSqlGenerationOptions.Idempotent);

        Assert.Contains(Reparo, script);
        Assert.DoesNotContain(Sisnetsul, script);
        Assert.Contains("crm.__efmigrationshistory", script);
        Assert.Contains("ADD COLUMN IF NOT EXISTS fila_padrao_id", script);
        Assert.Contains("ADD COLUMN IF NOT EXISTS motivo_rejeicao", script);
        Assert.Contains("ADD COLUMN IF NOT EXISTS qualidade", script);
        Assert.Contains("FOREIGN KEY (fila_padrao_id) REFERENCES crm.sisnetsul_fila", script);
        foreach (var tabela in new[] { "fila", "agente", "operador", "sincronizacao" })
            Assert.Contains($"CREATE TABLE IF NOT EXISTS crm.sisnetsul_{tabela}", script);

        var rollback = migrador.GenerateScript(Reparo, Sisnetsul);
        Assert.DoesNotContain("DROP TABLE", rollback);
        Assert.DoesNotContain("DROP COLUMN", rollback);
    }
}
