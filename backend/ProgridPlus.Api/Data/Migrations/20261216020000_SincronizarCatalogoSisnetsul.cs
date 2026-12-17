using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261216020000_SincronizarCatalogoSisnetsul")]
public sealed class SincronizarCatalogoSisnetsul : Migration
{
    internal const string GarantirEstruturaSql = """
        ALTER TABLE crm.whatsapp_template ADD COLUMN IF NOT EXISTS motivo_rejeicao text,
            ADD COLUMN IF NOT EXISTS qualidade text;

        CREATE TABLE IF NOT EXISTS crm.sisnetsul_fila (
            id_externo bigint PRIMARY KEY,
            nome text NOT NULL,
            canais text[] NOT NULL,
            padrao boolean NOT NULL,
            ativo boolean NOT NULL DEFAULT true
        );

        CREATE TABLE IF NOT EXISTS crm.sisnetsul_agente (
            id_externo bigint PRIMARY KEY,
            nome text NOT NULL,
            filas text[] NOT NULL,
            ativo boolean NOT NULL DEFAULT true
        );

        CREATE TABLE IF NOT EXISTS crm.sisnetsul_operador (
            operador_id bigint PRIMARY KEY,
            agente_id bigint NOT NULL REFERENCES crm.sisnetsul_agente(id_externo),
            agente_nome text NOT NULL,
            fila_id bigint REFERENCES crm.sisnetsul_fila(id_externo)
        );

        ALTER TABLE crm.integracao_whatsapp_configuracao
            ADD COLUMN IF NOT EXISTS fila_padrao_id bigint;

        DO $$
        BEGIN
            IF NOT EXISTS (
                SELECT 1
                FROM pg_catalog.pg_constraint
                WHERE conrelid = 'crm.integracao_whatsapp_configuracao'::regclass
                  AND conname = 'integracao_whatsapp_configuracao_fila_padrao_id_fkey'
            ) THEN
                ALTER TABLE crm.integracao_whatsapp_configuracao
                    ADD CONSTRAINT integracao_whatsapp_configuracao_fila_padrao_id_fkey
                    FOREIGN KEY (fila_padrao_id) REFERENCES crm.sisnetsul_fila(id_externo);
            END IF;
        END $$;

        CREATE TABLE IF NOT EXISTS crm.sisnetsul_sincronizacao (
            canal varchar(30) PRIMARY KEY,
            realizado_em timestamptz NOT NULL,
            contagens jsonb NOT NULL
        );
        """;

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(GarantirEstruturaSql);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE crm.sisnetsul_sincronizacao;
        ALTER TABLE crm.integracao_whatsapp_configuracao DROP COLUMN fila_padrao_id;
        DROP TABLE crm.sisnetsul_operador;
        DROP TABLE crm.sisnetsul_agente;
        DROP TABLE crm.sisnetsul_fila;
        ALTER TABLE crm.whatsapp_template DROP COLUMN qualidade, DROP COLUMN motivo_rejeicao;
        """);
}
