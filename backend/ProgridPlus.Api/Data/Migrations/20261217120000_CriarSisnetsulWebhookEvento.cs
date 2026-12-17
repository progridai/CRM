using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261217120000_CriarSisnetsulWebhookEvento")]
public sealed class CriarSisnetsulWebhookEvento : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.CreateTable(
        name: "sisnetsul_webhook_evento",
        schema: "crm",
        columns: table => new
        {
            id = table.Column<long>(type: "bigint", nullable: false)
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
            recebido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
            payload = table.Column<string>(type: "jsonb", nullable: false),
            headers = table.Column<string>(type: "jsonb", nullable: true),
            ip_origem = table.Column<string>(type: "text", nullable: true),
            processado = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
        },
        constraints: table => table.PrimaryKey("PK_sisnetsul_webhook_evento", row => row.id));

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("sisnetsul_webhook_evento", "crm");
}
