using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261208120000_AddWhatsAppTemplateVariavelMapeamento")]
public sealed class AddWhatsAppTemplateVariavelMapeamento : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.CreateTable(
        name: "whatsapp_template_variavel_mapeamento",
        schema: "crm",
        columns: table => new
        {
                canal = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                nome = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                idioma = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                chave = table.Column<string>(type: "text", nullable: false),
                versao_modelo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                fonte = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                texto_fixo = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                confirmado_por = table.Column<long>(type: "bigint", nullable: false),
                confirmado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
        },
        constraints: table => table.PrimaryKey("PK_whatsapp_template_variavel_mapeamento",
            row => new { row.canal, row.nome, row.idioma, row.chave }));

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("whatsapp_template_variavel_mapeamento", "crm");
}
