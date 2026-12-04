using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261204120000_PermitirHistoricoNotasAlteradas")]
public sealed class PermitirHistoricoNotasAlteradas : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.negocio_historico DROP CONSTRAINT chk_negocio_historico_tipo;
        ALTER TABLE crm.negocio_historico ADD CONSTRAINT chk_negocio_historico_tipo
            CHECK (tipo_evento IN (
                'importado', 'criado', 'etapa_alterada', 'mudanca_etapa',
                'operador_alterado', 'atividade_registrada', 'encerrado', 'valor_alterado', 'notas_alteradas'
            ));
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.negocio_historico DROP CONSTRAINT chk_negocio_historico_tipo;
        ALTER TABLE crm.negocio_historico ADD CONSTRAINT chk_negocio_historico_tipo
            CHECK (tipo_evento IN (
                'importado', 'criado', 'etapa_alterada', 'mudanca_etapa',
                'operador_alterado', 'atividade_registrada', 'encerrado', 'valor_alterado'
            ));
        """);
}
