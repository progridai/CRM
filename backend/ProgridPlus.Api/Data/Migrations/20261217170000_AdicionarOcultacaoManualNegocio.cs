using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261217170000_AdicionarOcultacaoManualNegocio")]
public sealed class AdicionarOcultacaoManualNegocio : Migration
{
    private const string EventosExistentes = """
        'importado', 'criado', 'etapa_alterada', 'mudanca_etapa', 'operador_alterado',
        'atividade_registrada', 'encerrado', 'valor_alterado', 'notas_alteradas',
        'etiqueta_alterada', 'atividade_excluida', 'whatsapp_resposta', 'whatsapp_encerramento'
        """;

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql($"""
        ALTER TABLE crm.negocio
            ADD COLUMN ocultado_manualmente boolean NOT NULL DEFAULT false,
            ADD COLUMN ocultado_em timestamptz,
            ADD COLUMN ocultado_por bigint,
            ADD COLUMN motivo_ocultacao varchar(500),
            ADD CONSTRAINT chk_negocio_ocultacao_manual CHECK (
                (ocultado_manualmente AND ocultado_em IS NOT NULL AND ocultado_por IS NOT NULL)
                OR (NOT ocultado_manualmente AND ocultado_em IS NULL
                    AND ocultado_por IS NULL AND motivo_ocultacao IS NULL)
            );

        ALTER TABLE crm.negocio_historico DROP CONSTRAINT chk_negocio_historico_tipo;
        ALTER TABLE crm.negocio_historico ADD CONSTRAINT chk_negocio_historico_tipo
            CHECK (tipo_evento IN ({EventosExistentes}, 'negocio_ocultado', 'negocio_reexibido'));
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql($"""
        LOCK TABLE crm.negocio, crm.negocio_historico IN ACCESS EXCLUSIVE MODE;
        DO $$
        BEGIN
            IF EXISTS (SELECT 1 FROM crm.negocio WHERE ocultado_manualmente)
                OR EXISTS (SELECT 1 FROM crm.negocio_historico
                           WHERE tipo_evento IN ('negocio_ocultado', 'negocio_reexibido')) THEN
                RAISE EXCEPTION 'A reversão perderia o registro de ocultações manuais de negócios.';
            END IF;
        END $$;

        ALTER TABLE crm.negocio_historico DROP CONSTRAINT chk_negocio_historico_tipo;
        ALTER TABLE crm.negocio_historico ADD CONSTRAINT chk_negocio_historico_tipo
            CHECK (tipo_evento IN ({EventosExistentes}));
        ALTER TABLE crm.negocio
            DROP CONSTRAINT chk_negocio_ocultacao_manual,
            DROP COLUMN motivo_ocultacao,
            DROP COLUMN ocultado_por,
            DROP COLUMN ocultado_em,
            DROP COLUMN ocultado_manualmente;
        """);
}
