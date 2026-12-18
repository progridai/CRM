using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261217180000_CriarTiposAtividade")]
public sealed class CriarTiposAtividade : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.atividade_tipo (
            codigo varchar(50) NOT NULL CONSTRAINT pk_atividade_tipo PRIMARY KEY,
            public_id uuid NOT NULL DEFAULT gen_random_uuid(),
            nome varchar(100) NOT NULL,
            icone varchar(20) NOT NULL,
            cor varchar(12) NOT NULL,
            ativo boolean NOT NULL,
            protegido boolean NOT NULL,
            sistema boolean NOT NULL,
            ordem integer NOT NULL,
            criado_por bigint,
            atualizado_por bigint,
            criado_em timestamptz NOT NULL,
            atualizado_em timestamptz NOT NULL,
            CONSTRAINT chk_atividade_tipo_sistema CHECK (NOT sistema OR (ativo AND protegido))
        );

        CREATE UNIQUE INDEX uq_atividade_tipo_public_id ON crm.atividade_tipo (public_id);

        INSERT INTO crm.atividade_tipo (codigo, nome, icone, cor, ativo, protegido, sistema, ordem, criado_em, atualizado_em)
        VALUES
            ('whatsapp', 'WhatsApp', 'mensagem', 'verde', true, true, false, 10, now(), now()),
            ('ligacao', 'Ligação', 'telefone', 'azul', true, true, false, 20, now(), now()),
            ('pagamento', 'Pagamento', 'pagamento', 'cinza', true, true, false, 30, now(), now()),
            ('anotacao', 'Anotação', 'anotacao', 'ambar', true, true, false, 40, now(), now()),
            ('email', 'E-mail', 'email', 'roxo', true, true, false, 50, now(), now()),
            ('sms', 'SMS', 'mensagem', 'turquesa', true, true, false, 60, now(), now()),
            ('sistema', 'Sistema', 'sistema', 'cinza', true, true, true, 70, now(), now());

        LOCK TABLE crm.atividade, crm.atividade_atalho IN ACCESS EXCLUSIVE MODE;

        -- O cadastro antigo de atalhos aceitava texto livre. Preserva inclusive códigos fora do padrão atual.
        INSERT INTO crm.atividade_tipo (codigo, nome, icone, cor, ativo, protegido, sistema, ordem, criado_em, atualizado_em)
        SELECT tipos.tipo, COALESCE(NULLIF(btrim(tipos.tipo), ''), 'Tipo legado'),
            'anotacao', 'cinza', false, false, false, 100, now(), now()
        FROM (SELECT tipo FROM crm.atividade_atalho UNION SELECT tipo FROM crm.atividade) tipos
        ON CONFLICT (codigo) DO NOTHING;

        ALTER TABLE crm.atividade DROP CONSTRAINT chk_atividade_tipo;
        ALTER TABLE crm.atividade ALTER COLUMN tipo TYPE varchar(50);
        ALTER TABLE crm.atividade ADD CONSTRAINT fk_atividade_tipo
            FOREIGN KEY (tipo) REFERENCES crm.atividade_tipo (codigo) ON DELETE RESTRICT;
        ALTER TABLE crm.atividade_atalho ADD CONSTRAINT fk_atividade_atalho_tipo
            FOREIGN KEY (tipo) REFERENCES crm.atividade_tipo (codigo) ON DELETE RESTRICT;
        CREATE INDEX ix_atividade_tipo ON crm.atividade (tipo);
        CREATE INDEX ix_atividade_atalho_tipo ON crm.atividade_atalho (tipo);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        LOCK TABLE crm.atividade, crm.atividade_atalho, crm.atividade_tipo IN ACCESS EXCLUSIVE MODE;
        DO $$
        BEGIN
            IF EXISTS (SELECT 1 FROM crm.atividade WHERE tipo NOT IN ('whatsapp', 'ligacao', 'pagamento', 'anotacao', 'sistema')) THEN
                RAISE EXCEPTION 'A reversão é incompatível com atividades registradas em novos tipos.';
            END IF;
        END $$;

        DROP INDEX crm.ix_atividade_tipo;
        DROP INDEX crm.ix_atividade_atalho_tipo;
        ALTER TABLE crm.atividade DROP CONSTRAINT fk_atividade_tipo;
        ALTER TABLE crm.atividade_atalho DROP CONSTRAINT fk_atividade_atalho_tipo;
        ALTER TABLE crm.atividade ALTER COLUMN tipo TYPE varchar(30);
        ALTER TABLE crm.atividade ADD CONSTRAINT chk_atividade_tipo
            CHECK (tipo IN ('whatsapp', 'ligacao', 'pagamento', 'anotacao', 'sistema'));
        DROP TABLE crm.atividade_tipo;
        """);
}
