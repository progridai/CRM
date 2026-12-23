using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261223120000_CriarObservacaoCliente")]
public sealed class CriarObservacaoCliente : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.cliente_observacao (
            cliente_id bigint PRIMARY KEY REFERENCES cadastro.cliente (id) ON DELETE CASCADE,
            texto varchar(2000) NOT NULL CHECK (BTRIM(texto) <> ''),
            atualizado_em timestamptz NOT NULL DEFAULT clock_timestamp(),
            atualizado_por_usuario_id bigint NOT NULL
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE crm.cliente_observacao;
        """);
}
