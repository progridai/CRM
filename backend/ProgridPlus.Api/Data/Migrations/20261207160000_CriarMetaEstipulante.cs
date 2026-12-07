using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261207160000_CriarMetaEstipulante")]
public sealed class CriarMetaEstipulante : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.meta_indicador_estipulante (
            chave_empresa text NOT NULL CHECK (btrim(chave_empresa) <> ''),
            mes_cobranca varchar(7) NOT NULL CHECK (mes_cobranca ~ '^(20[0-9]{2}|2100)-(0[1-9]|1[0-2])$'),
            valor numeric(16,2) CHECK (valor > 0),
            percentual numeric(5,2) CHECK (percentual > 0 AND percentual <= 100),
            prazo date,
            PRIMARY KEY (mes_cobranca, chave_empresa),
            CHECK (valor IS NOT NULL OR percentual IS NOT NULL)
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE crm.meta_indicador_estipulante;");
}
