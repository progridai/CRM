using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261217160000_ProcessarWebhookSisnetsul")]
public sealed class ProcessarWebhookSisnetsul : Migration
{
    private const string EventosExistentes = """
        'importado', 'criado', 'etapa_alterada', 'mudanca_etapa', 'operador_alterado',
        'atividade_registrada', 'encerrado', 'valor_alterado', 'notas_alteradas',
        'etiqueta_alterada', 'atividade_excluida'
        """;

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql($"""
        ALTER TABLE crm.sisnetsul_webhook_evento ADD COLUMN chave_evento text;
        CREATE UNIQUE INDEX ux_sisnetsul_webhook_evento_externo
            ON crm.sisnetsul_webhook_evento (chave_evento) WHERE chave_evento IS NOT NULL;
        CREATE INDEX ix_sisnetsul_webhook_pendente
            ON crm.sisnetsul_webhook_evento (id) WHERE NOT processado;

        CREATE TABLE crm.whatsapp_resposta_alerta (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            webhook_evento_id bigint NOT NULL REFERENCES crm.sisnetsul_webhook_evento(id),
            negocio_id bigint NOT NULL REFERENCES crm.negocio(id) ON DELETE CASCADE,
            operador_id bigint,
            ocorrido_em timestamptz NOT NULL,
            numero text NOT NULL,
            canal text NOT NULL,
            agente text,
            fila text,
            protocolo text,
            disparo_em timestamptz,
            visto_em timestamptz,
            visto_por bigint,
            UNIQUE (webhook_evento_id, negocio_id),
            CHECK ((visto_em IS NULL) = (visto_por IS NULL))
        );

        CREATE INDEX ix_whatsapp_resposta_alerta_pendente
            ON crm.whatsapp_resposta_alerta (ocorrido_em DESC, id) WHERE visto_em IS NULL;
        CREATE INDEX ix_whatsapp_resposta_alerta_operador_pendente
            ON crm.whatsapp_resposta_alerta (operador_id, ocorrido_em DESC) WHERE visto_em IS NULL;

        ALTER TABLE crm.negocio_historico DROP CONSTRAINT chk_negocio_historico_tipo;
        ALTER TABLE crm.negocio_historico ADD CONSTRAINT chk_negocio_historico_tipo
            CHECK (tipo_evento IN ({EventosExistentes}, 'whatsapp_resposta', 'whatsapp_encerramento'));
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql($"""
        LOCK TABLE crm.negocio_historico, crm.sisnetsul_webhook_evento, crm.whatsapp_resposta_alerta
            IN ACCESS EXCLUSIVE MODE;
        DO $$
        BEGIN
            IF EXISTS (SELECT 1 FROM crm.negocio_historico
                WHERE tipo_evento IN ('whatsapp_resposta', 'whatsapp_encerramento')) THEN
                RAISE EXCEPTION 'A reversão perderia o histórico do webhook Sisnetsul.';
            END IF;
        END $$;

        ALTER TABLE crm.negocio_historico DROP CONSTRAINT chk_negocio_historico_tipo;
        ALTER TABLE crm.negocio_historico ADD CONSTRAINT chk_negocio_historico_tipo
            CHECK (tipo_evento IN ({EventosExistentes}));
        DROP TABLE crm.whatsapp_resposta_alerta;
        DROP INDEX crm.ix_sisnetsul_webhook_pendente;
        ALTER TABLE crm.sisnetsul_webhook_evento DROP COLUMN chave_evento;
        """);
}
