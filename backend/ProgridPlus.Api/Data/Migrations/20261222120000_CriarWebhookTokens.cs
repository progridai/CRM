using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261222120000_CriarWebhookTokens")]
public sealed class CriarWebhookTokens : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.webhook_tokens (
            id uuid PRIMARY KEY,
            nome varchar(100) NOT NULL,
            token_hash bytea NOT NULL UNIQUE CHECK (octet_length(token_hash) = 32),
            prefixo varchar(8) NOT NULL,
            escopo varchar(50) NOT NULL,
            ativo boolean NOT NULL,
            criado_em timestamptz NOT NULL,
            criado_por_usuario_id bigint NOT NULL,
            ultimo_uso_em timestamptz,
            revogado_em timestamptz,
            CHECK (ativo = (revogado_em IS NULL))
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE crm.webhook_tokens;");
}
