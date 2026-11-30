using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261130120000_AdicionarDataFimCobrancaNegocio")]
public sealed class AdicionarDataFimCobrancaNegocio : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.negocio ADD COLUMN data_fim_cobranca date NULL;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.negocio DROP COLUMN data_fim_cobranca;
        """);
}
