using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261229160000_CriarFechamentoMesCobranca")]
public sealed class CriarFechamentoMesCobranca : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.fechamento_mes_cobranca (
            periodo integer PRIMARY KEY CHECK (periodo / 100 BETWEEN 2000 AND 2100 AND periodo % 100 BETWEEN 1 AND 12),
            fechado_por_usuario_id bigint NOT NULL,
            fechado_por_nome varchar(200) NOT NULL,
            fechado_em timestamptz NOT NULL DEFAULT clock_timestamp(),
            importacao_operacao_id bigint NOT NULL UNIQUE REFERENCES crm.importacao_operacao(id) ON DELETE RESTRICT
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE crm.fechamento_mes_cobranca;
        """);
}
