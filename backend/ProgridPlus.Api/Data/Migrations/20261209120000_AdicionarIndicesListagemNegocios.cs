using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261209120000_AdicionarIndicesListagemNegocios")]
public sealed class AdicionarIndicesListagemNegocios : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE INDEX IF NOT EXISTS idx_importacao_negocio_aberto_operacao
            ON crm.importacao_negocio (importacao_operacao_id, negocio_id)
            WHERE encerrado_por_operacao_id IS NULL;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP INDEX IF EXISTS crm.idx_importacao_negocio_aberto_operacao;
        """);
}
