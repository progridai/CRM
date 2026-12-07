using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261207123000_CriarConfiguracaoIndicadores")]
public sealed class CriarConfiguracaoIndicadores : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.configuracao_indicador (
            id smallint PRIMARY KEY DEFAULT 1 CHECK (id = 1),
            meta_percentual numeric(5,2) NOT NULL CHECK (meta_percentual > 0 AND meta_percentual <= 100)
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE crm.configuracao_indicador;");
}
