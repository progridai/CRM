using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261217090000_RepararEstruturaSisnetsul")]
public sealed class RepararEstruturaSisnetsul : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql(SincronizarCatalogoSisnetsul.GarantirEstruturaSql);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // A estrutura pertence à migration original e continua em uso ao voltar para ela.
    }
}
