using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261230120000_PermitirVinculoCobrancaManual")]
public sealed class PermitirVinculoCobrancaManual : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.importacao_operacao
            DROP CONSTRAINT chk_importacao_operacao_tipo,
            DROP CONSTRAINT chk_importacao_operacao_periodo,
            ADD CONSTRAINT chk_importacao_operacao_tipo
                CHECK (tipo_operacao IN ('IMPORTACAO', 'EXCLUSAO_COMPETENCIA', 'CADASTRO_MANUAL')),
            ADD CONSTRAINT chk_importacao_operacao_periodo CHECK (
                (tipo_operacao <> 'CADASTRO_MANUAL' AND mes_cobranca IS NULL AND ano_cobranca IS NULL
                    AND competencia_legado_mes IS NOT NULL AND competencia_legado_ano IS NOT NULL)
                OR
                (tipo_operacao IN ('IMPORTACAO', 'CADASTRO_MANUAL')
                    AND mes_cobranca IS NOT NULL AND ano_cobranca IS NOT NULL
                    AND mes_cobranca BETWEEN 1 AND 12 AND ano_cobranca BETWEEN 2000 AND 2100
                    AND competencia_legado_mes IS NULL AND competencia_legado_ano IS NULL)
            );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.importacao_operacao
            DROP CONSTRAINT chk_importacao_operacao_tipo,
            DROP CONSTRAINT chk_importacao_operacao_periodo,
            ADD CONSTRAINT chk_importacao_operacao_tipo
                CHECK (tipo_operacao IN ('IMPORTACAO', 'EXCLUSAO_COMPETENCIA')),
            ADD CONSTRAINT chk_importacao_operacao_periodo CHECK (
                (mes_cobranca IS NULL AND ano_cobranca IS NULL
                    AND competencia_legado_mes IS NOT NULL AND competencia_legado_ano IS NOT NULL)
                OR
                (tipo_operacao = 'IMPORTACAO' AND mes_cobranca IS NOT NULL AND ano_cobranca IS NOT NULL
                    AND mes_cobranca BETWEEN 1 AND 12 AND ano_cobranca BETWEEN 2000 AND 2100
                    AND competencia_legado_mes IS NULL AND competencia_legado_ano IS NULL)
            );
        """);
}
