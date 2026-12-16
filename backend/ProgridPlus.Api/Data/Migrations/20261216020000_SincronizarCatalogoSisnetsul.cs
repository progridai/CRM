using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261216020000_SincronizarCatalogoSisnetsul")]
public sealed class SincronizarCatalogoSisnetsul : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE crm.whatsapp_template ADD COLUMN motivo_rejeicao text,
            ADD COLUMN qualidade text;

        CREATE TABLE crm.sisnetsul_fila (
            id_externo bigint PRIMARY KEY,
            nome text NOT NULL,
            canais text[] NOT NULL,
            padrao boolean NOT NULL,
            ativo boolean NOT NULL DEFAULT true
        );

        CREATE TABLE crm.sisnetsul_agente (
            id_externo bigint PRIMARY KEY,
            nome text NOT NULL,
            filas text[] NOT NULL,
            ativo boolean NOT NULL DEFAULT true
        );

        CREATE TABLE crm.sisnetsul_operador (
            operador_id bigint PRIMARY KEY,
            agente_id bigint NOT NULL REFERENCES crm.sisnetsul_agente(id_externo),
            agente_nome text NOT NULL,
            fila_id bigint REFERENCES crm.sisnetsul_fila(id_externo)
        );

        ALTER TABLE crm.integracao_whatsapp_configuracao ADD COLUMN
            fila_padrao_id bigint REFERENCES crm.sisnetsul_fila(id_externo);

        CREATE TABLE crm.sisnetsul_sincronizacao (
            canal varchar(30) PRIMARY KEY,
            realizado_em timestamptz NOT NULL,
            contagens jsonb NOT NULL
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE crm.sisnetsul_sincronizacao;
        ALTER TABLE crm.integracao_whatsapp_configuracao DROP COLUMN fila_padrao_id;
        DROP TABLE crm.sisnetsul_operador;
        DROP TABLE crm.sisnetsul_agente;
        DROP TABLE crm.sisnetsul_fila;
        ALTER TABLE crm.whatsapp_template DROP COLUMN qualidade, DROP COLUMN motivo_rejeicao;
        """);
}
