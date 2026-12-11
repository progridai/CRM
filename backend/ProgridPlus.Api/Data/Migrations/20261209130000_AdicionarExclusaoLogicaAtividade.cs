using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261209130000_AdicionarExclusaoLogicaAtividade")]
public sealed class AdicionarExclusaoLogicaAtividade : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.atividade
            ADD COLUMN deleted_at timestamptz,
            ADD COLUMN excluida_por bigint REFERENCES seguranca.usuario (id),
            ADD COLUMN motivo_exclusao varchar(500),
            ADD CONSTRAINT chk_atividade_exclusao CHECK (
                (deleted_at IS NULL AND excluida_por IS NULL AND motivo_exclusao IS NULL)
                OR (deleted_at IS NOT NULL AND excluida_por IS NOT NULL
                    AND motivo_exclusao IS NOT NULL AND BTRIM(motivo_exclusao) <> '')
            );

        CREATE INDEX idx_atividade_ativa_negocio ON crm.atividade (negocio_id)
            WHERE deleted_at IS NULL;

        ALTER TABLE crm.negocio_historico DROP CONSTRAINT chk_negocio_historico_tipo;
        ALTER TABLE crm.negocio_historico ADD CONSTRAINT chk_negocio_historico_tipo
            CHECK (tipo_evento IN (
                'importado', 'criado', 'etapa_alterada', 'mudanca_etapa',
                'operador_alterado', 'atividade_registrada', 'encerrado', 'valor_alterado',
                'notas_alteradas', 'etiqueta_alterada', 'atividade_excluida'
            ));
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        LOCK TABLE crm.atividade, crm.negocio_historico IN ACCESS EXCLUSIVE MODE;

        DO $$
        BEGIN
            IF EXISTS (SELECT 1 FROM crm.atividade WHERE deleted_at IS NOT NULL)
                OR EXISTS (SELECT 1 FROM crm.negocio_historico WHERE tipo_evento = 'atividade_excluida') THEN
                RAISE EXCEPTION 'A reversão perderia o registro das exclusões de atividades.';
            END IF;
        END $$;

        ALTER TABLE crm.negocio_historico DROP CONSTRAINT chk_negocio_historico_tipo;
        ALTER TABLE crm.negocio_historico ADD CONSTRAINT chk_negocio_historico_tipo
            CHECK (tipo_evento IN (
                'importado', 'criado', 'etapa_alterada', 'mudanca_etapa',
                'operador_alterado', 'atividade_registrada', 'encerrado', 'valor_alterado',
                'notas_alteradas', 'etiqueta_alterada'
            ));

        DROP INDEX crm.idx_atividade_ativa_negocio;
        ALTER TABLE crm.atividade
            DROP CONSTRAINT chk_atividade_exclusao,
            DROP COLUMN motivo_exclusao,
            DROP COLUMN excluida_por,
            DROP COLUMN deleted_at;
        """);
}
