using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261222130000_VincularAtividadesLigacaoVoip")]
public sealed class VincularAtividadesLigacaoVoip : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        -- A atividade continua disponível se a gravação do histórico VoIP falhar.
        ALTER TABLE crm.atividade ADD COLUMN voip_chamada_id uuid;

        UPDATE crm.atividade a SET voip_chamada_id = v.id
        FROM crm.voip_chamada v
        WHERE a.public_id = v.id AND a.tipo = 'ligacao' AND v.status = 'aceito';

        CREATE UNIQUE INDEX uq_atividade_voip_chamada_negocio
            ON crm.atividade (voip_chamada_id, negocio_id) WHERE voip_chamada_id IS NOT NULL;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP INDEX crm.uq_atividade_voip_chamada_negocio;
        ALTER TABLE crm.atividade DROP COLUMN voip_chamada_id;
        """);
}
