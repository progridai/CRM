using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261202120000_CriarSuporte")]
public sealed class CriarSuporte : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE crm.suporte_conversa (
            id uuid PRIMARY KEY,
            usuario_id text NOT NULL,
            usuario_nome text NOT NULL,
            usuario_email text NOT NULL,
            modo text NOT NULL CHECK (modo IN ('duvida', 'relato')),
            status text NOT NULL CHECK (status IN ('aberta', 'fechada')),
            criado_em timestamptz NOT NULL,
            atualizado_em timestamptz NOT NULL
        );

        CREATE TABLE crm.suporte_mensagem (
            id uuid PRIMARY KEY,
            conversa_id uuid NOT NULL CONSTRAINT fk_suporte_mensagem_conversa
                REFERENCES crm.suporte_conversa (id) ON DELETE CASCADE,
            autor text NOT NULL CHECK (autor IN ('usuario', 'assistente')),
            texto text NOT NULL,
            tela text,
            criado_em timestamptz NOT NULL,
            trello_card_url varchar(2048),
            status_envio text CHECK (status_envio IN ('pendente', 'enviado', 'erro')),
            erro_envio text,
            em_resposta_a uuid,
            contexto_envio jsonb
        );

        CREATE TABLE crm.suporte_anexo (
            id uuid PRIMARY KEY,
            mensagem_id uuid NOT NULL CONSTRAINT fk_suporte_anexo_mensagem
                REFERENCES crm.suporte_mensagem (id) ON DELETE CASCADE,
            nome text NOT NULL,
            tipo text NOT NULL,
            tamanho bigint NOT NULL,
            conteudo bytea NOT NULL,
            token_publico text NOT NULL,
            criado_em timestamptz NOT NULL
        );

        CREATE INDEX idx_suporte_conversa_usuario ON crm.suporte_conversa (usuario_id, atualizado_em DESC);
        CREATE INDEX idx_suporte_mensagem_conversa ON crm.suporte_mensagem (conversa_id, criado_em);
        CREATE INDEX idx_suporte_mensagem_pendente ON crm.suporte_mensagem (criado_em) WHERE status_envio = 'pendente';
        CREATE INDEX idx_suporte_anexo_mensagem ON crm.suporte_anexo (mensagem_id);
        CREATE UNIQUE INDEX idx_suporte_anexo_token_publico ON crm.suporte_anexo (token_publico);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE crm.suporte_anexo;
        DROP TABLE crm.suporte_mensagem;
        DROP TABLE crm.suporte_conversa;
        """);
}
