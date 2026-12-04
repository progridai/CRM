using Microsoft.EntityFrameworkCore;

namespace ProgridPlus.Api.Suporte;

internal static class SuporteModelo
{
    public static void Configurar(ModelBuilder modelBuilder)
    {
        var conversa = modelBuilder.Entity<SuporteConversa>();
        conversa.ToTable("suporte_conversa", t =>
        {
            t.HasCheckConstraint("suporte_conversa_modo_check", "modo IN ('duvida', 'relato')");
            t.HasCheckConstraint("suporte_conversa_status_check", "status IN ('aberta', 'fechada')");
        });
        conversa.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        conversa.Property(x => x.UsuarioId).HasColumnName("usuario_id");
        conversa.Property(x => x.UsuarioNome).HasColumnName("usuario_nome");
        conversa.Property(x => x.UsuarioEmail).HasColumnName("usuario_email");
        conversa.Property(x => x.Modo).HasColumnName("modo");
        conversa.Property(x => x.Status).HasColumnName("status");
        conversa.Property(x => x.CriadoEm).HasColumnName("criado_em");
        conversa.Property(x => x.AtualizadoEm).HasColumnName("atualizado_em");
        conversa.HasIndex(x => new { x.UsuarioId, x.AtualizadoEm })
            .IsDescending(false, true).HasDatabaseName("idx_suporte_conversa_usuario");

        var mensagem = modelBuilder.Entity<SuporteMensagem>();
        mensagem.ToTable("suporte_mensagem", t =>
        {
            t.HasCheckConstraint("suporte_mensagem_autor_check", "autor IN ('usuario', 'assistente')");
            t.HasCheckConstraint("suporte_mensagem_status_envio_check", "status_envio IN ('pendente', 'enviado', 'erro')");
        });
        mensagem.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        mensagem.Property(x => x.ConversaId).HasColumnName("conversa_id");
        mensagem.Property(x => x.Autor).HasColumnName("autor");
        mensagem.Property(x => x.Texto).HasColumnName("texto");
        mensagem.Property(x => x.Tela).HasColumnName("tela");
        mensagem.Property(x => x.CriadoEm).HasColumnName("criado_em");
        mensagem.Property(x => x.TrelloCardUrl).HasColumnName("trello_card_url").HasMaxLength(2048);
        mensagem.Property(x => x.StatusEnvio).HasColumnName("status_envio");
        mensagem.Property(x => x.ErroEnvio).HasColumnName("erro_envio");
        mensagem.Property(x => x.EmRespostaA).HasColumnName("em_resposta_a");
        mensagem.Property(x => x.LidaEm).HasColumnName("lida_em");
        mensagem.Property(x => x.ContextoEnvio).HasColumnName("contexto_envio").HasColumnType("jsonb");
        mensagem.HasOne(x => x.Conversa).WithMany(x => x.Mensagens)
            .HasForeignKey(x => x.ConversaId).HasConstraintName("fk_suporte_mensagem_conversa");
        mensagem.HasIndex(x => new { x.ConversaId, x.CriadoEm }).HasDatabaseName("idx_suporte_mensagem_conversa");
        mensagem.HasIndex(x => x.CriadoEm).HasFilter("status_envio = 'pendente'")
            .HasDatabaseName("idx_suporte_mensagem_pendente");
        mensagem.HasIndex(x => new { x.ConversaId, x.CriadoEm, x.Id })
            .HasFilter("autor = 'assistente' AND lida_em IS NULL")
            .HasDatabaseName("idx_suporte_mensagem_nao_lida");

        var anexo = modelBuilder.Entity<SuporteAnexo>();
        anexo.ToTable("suporte_anexo");
        anexo.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        anexo.Property(x => x.MensagemId).HasColumnName("mensagem_id");
        anexo.Property(x => x.Nome).HasColumnName("nome");
        anexo.Property(x => x.Tipo).HasColumnName("tipo");
        anexo.Property(x => x.Tamanho).HasColumnName("tamanho");
        anexo.Property(x => x.Conteudo).HasColumnName("conteudo");
        anexo.Property(x => x.TokenPublico).HasColumnName("token_publico");
        anexo.Property(x => x.CriadoEm).HasColumnName("criado_em");
        anexo.HasOne(x => x.Mensagem).WithMany(x => x.Anexos)
            .HasForeignKey(x => x.MensagemId).HasConstraintName("fk_suporte_anexo_mensagem");
        anexo.HasIndex(x => x.MensagemId).HasDatabaseName("idx_suporte_anexo_mensagem");
        anexo.HasIndex(x => x.TokenPublico).IsUnique().HasDatabaseName("idx_suporte_anexo_token_publico");
    }
}
