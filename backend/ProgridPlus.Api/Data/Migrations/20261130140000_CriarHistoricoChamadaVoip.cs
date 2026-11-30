using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261130140000_CriarHistoricoChamadaVoip")]
public sealed class CriarHistoricoChamadaVoip : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.voip_chamada (
            id uuid PRIMARY KEY,
            negocio_id bigint REFERENCES crm.negocio (id) ON DELETE SET NULL,
            cliente_id bigint REFERENCES cadastro.cliente (id) ON DELETE SET NULL,
            usuario_id bigint NOT NULL,
            ramal varchar(12) NOT NULL,
            destino varchar(15) NOT NULL,
            status varchar(24) NOT NULL CHECK (status IN ('aceito', 'erro', 'resultado_incerto')),
            http_status integer,
            codigo_erro varchar(64),
            mensagem_erro text,
            criado_em timestamptz NOT NULL DEFAULT now()
        );

        CREATE INDEX idx_voip_chamada_cliente ON crm.voip_chamada (cliente_id, criado_em DESC, id DESC);
        CREATE INDEX idx_voip_chamada_negocio ON crm.voip_chamada (negocio_id, criado_em DESC);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE crm.voip_chamada;
        """);
}
