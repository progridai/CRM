using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261222140000_RegistrarRespostaWhatsApp")]
public sealed class RegistrarRespostaWhatsApp : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.whatsapp_resposta_alerta ADD COLUMN respondido_em timestamptz;

        CREATE TABLE crm.whatsapp_resposta_envio (
            canal text NOT NULL,
            numero text NOT NULL,
            enviado_em timestamptz NOT NULL,
            PRIMARY KEY (canal, numero)
        );

        CREATE INDEX ix_whatsapp_resposta_alerta_numero_pendente
            ON crm.whatsapp_resposta_alerta (canal, numero, ocorrido_em)
            WHERE visto_em IS NULL AND respondido_em IS NULL;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE crm.whatsapp_resposta_envio;
        DROP INDEX crm.ix_whatsapp_resposta_alerta_numero_pendente;
        ALTER TABLE crm.whatsapp_resposta_alerta DROP COLUMN respondido_em;
        """);
}
