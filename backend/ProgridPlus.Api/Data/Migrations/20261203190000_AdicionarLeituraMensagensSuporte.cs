using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261203190000_AdicionarLeituraMensagensSuporte")]
public sealed class AdicionarLeituraMensagensSuporte : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.suporte_mensagem ADD COLUMN lida_em timestamptz;

        UPDATE crm.suporte_mensagem
        SET lida_em = criado_em
        WHERE autor = 'assistente';

        CREATE INDEX idx_suporte_mensagem_nao_lida
        ON crm.suporte_mensagem (conversa_id, criado_em, id)
        WHERE autor = 'assistente' AND lida_em IS NULL;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP INDEX crm.idx_suporte_mensagem_nao_lida;
        ALTER TABLE crm.suporte_mensagem DROP COLUMN lida_em;
        """);
}
