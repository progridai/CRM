using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261230123000_VincularCadastrosManuaisLegados")]
public sealed class VincularCadastrosManuaisLegados : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        SELECT pg_advisory_xact_lock(67394821);

        WITH meses_importados AS (
            SELECT DISTINCT o.ano_cobranca, o.mes_cobranca
            FROM crm.importacao_operacao o
            WHERE o.tipo_operacao = 'IMPORTACAO' AND o.resultado = 'SUCESSO'
              AND o.ano_cobranca IS NOT NULL
              AND EXISTS (SELECT 1 FROM crm.importacao_negocio i WHERE i.importacao_operacao_id = o.id)
        ),
        elegiveis AS MATERIALIZED (
            SELECT n.id, n.competencia_ano, n.competencia_mes, n.valor
            FROM crm.negocio n
            JOIN meses_importados m ON m.ano_cobranca = n.competencia_ano AND m.mes_cobranca = n.competencia_mes
            WHERE n.ativo AND n.deleted_at IS NULL AND NOT n.ocultado_manualmente
              AND EXISTS (
                  SELECT 1 FROM crm.negocio_historico h WHERE h.negocio_id = n.id AND h.tipo_evento = 'criado'
              )
              AND NOT EXISTS (
                  SELECT 1 FROM crm.negocio_historico h WHERE h.negocio_id = n.id AND h.tipo_evento = 'importado'
              )
              -- Vínculos encerrados também são evidência de passagem por uma carga.
              AND NOT EXISTS (SELECT 1 FROM crm.importacao_negocio i WHERE i.negocio_id = n.id)
            ORDER BY n.id
            FOR NO KEY UPDATE OF n
        ),
        operacoes AS (
            INSERT INTO crm.importacao_operacao (
                tipo_operacao, mes_cobranca, ano_cobranca, quantidade_registros, quantidade_vinculados,
                valor_total, resultado, mensagem, dados_adicionais
            )
            SELECT 'CADASTRO_MANUAL', competencia_mes, competencia_ano, COUNT(*)::int, COUNT(*)::int,
                   SUM(valor), 'SUCESSO', 'Vínculo de cadastros manuais antigos pelo mês da competência.',
                   '{"origem":"backfill_cobranca_manual_20261230"}'::jsonb
            FROM elegiveis
            GROUP BY competencia_ano, competencia_mes
            RETURNING id, ano_cobranca, mes_cobranca
        )
        INSERT INTO crm.importacao_negocio (importacao_operacao_id, negocio_id, aba, linha)
        SELECT o.id, n.id, 'Cadastro manual', row_number() OVER (PARTITION BY o.id ORDER BY n.id)::int
        FROM elegiveis n
        JOIN operacoes o ON o.ano_cobranca = n.competencia_ano AND o.mes_cobranca = n.competencia_mes;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        SELECT pg_advisory_xact_lock(67394821);

        DELETE FROM crm.importacao_negocio i
        USING crm.importacao_operacao o
        WHERE i.importacao_operacao_id = o.id AND o.tipo_operacao = 'CADASTRO_MANUAL'
          AND o.dados_adicionais ->> 'origem' = 'backfill_cobranca_manual_20261230';

        DELETE FROM crm.importacao_operacao
        WHERE tipo_operacao = 'CADASTRO_MANUAL'
          AND dados_adicionais ->> 'origem' = 'backfill_cobranca_manual_20261230';
        """);
}
