using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261203180000_RemoverEmailPrincipalPessoa")]
public sealed class RemoverEmailPrincipalPessoa : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE IF EXISTS crm.pessoa_email_principal;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.pessoa_email_principal (
            pessoa_id bigint PRIMARY KEY,
            email varchar(254) CHECK (email <> ''),
            criado_em timestamptz NOT NULL DEFAULT now(),
            atualizado_em timestamptz NOT NULL DEFAULT now(),
            atualizado_por bigint NOT NULL,
            consulta_assertiva_id uuid REFERENCES crm.assertiva_consulta (id) ON DELETE SET NULL
        );
        """);
}
