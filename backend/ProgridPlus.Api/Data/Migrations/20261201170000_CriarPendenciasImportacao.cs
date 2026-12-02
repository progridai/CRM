using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261201170000_CriarPendenciasImportacao")]
public sealed class CriarPendenciasImportacao : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.importacao_pendencia_lote (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            codigo varchar(8) NOT NULL UNIQUE,
            mes_cobranca smallint NOT NULL CHECK (mes_cobranca BETWEEN 1 AND 12),
            ano_cobranca smallint NOT NULL CHECK (ano_cobranca BETWEEN 2000 AND 2100),
            operacao_origem_id bigint NOT NULL UNIQUE REFERENCES crm.importacao_operacao(id) ON DELETE RESTRICT,
            operacao_resolucao_id bigint REFERENCES crm.importacao_operacao(id) ON DELETE RESTRICT,
            lote_anterior_id bigint UNIQUE REFERENCES crm.importacao_pendencia_lote(id) ON DELETE RESTRICT,
            nome_arquivo varchar(255) NOT NULL,
            quantidade_linhas integer NOT NULL CHECK (quantidade_linhas > 0),
            linhas jsonb NOT NULL,
            status varchar(12) NOT NULL DEFAULT 'ABERTO'
                CHECK (status IN ('ABERTO', 'CONCLUIDO', 'DESCARTADO', 'CANCELADO')),
            criado_por_usuario_id bigint REFERENCES seguranca.usuario(id) ON DELETE SET NULL,
            criado_em timestamptz NOT NULL DEFAULT now(),
            encerrado_por_usuario_id bigint REFERENCES seguranca.usuario(id) ON DELETE SET NULL,
            encerrado_em timestamptz
        );

        CREATE INDEX idx_importacao_pendencia_lote_mes_aberto
            ON crm.importacao_pendencia_lote (ano_cobranca, mes_cobranca) WHERE status = 'ABERTO';
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        LOCK TABLE crm.importacao_pendencia_lote IN ACCESS EXCLUSIVE MODE;
        DO $$
        BEGIN
            IF EXISTS (SELECT 1 FROM crm.importacao_pendencia_lote) THEN
                RAISE EXCEPTION 'Existem lotes de pendências. A reversão descartaria o histórico e suas planilhas.';
            END IF;
        END $$;

        DROP TABLE crm.importacao_pendencia_lote;
        """);
}
