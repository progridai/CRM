using Microsoft.EntityFrameworkCore;
using ProgridPlus.Api.Negocios;
using ProgridPlus.Api.Suporte;
using ProgridPlus.Api.Voip;
using ProgridPlus.Api.WhatsApp;

namespace ProgridPlus.Api.Data;

/// <summary>
/// DbContext responsável exclusivamente pelo schema "crm".
/// Não deve mapear nem alterar objetos do schema "seguranca".
/// A identidade e autorização são lidas pelo AppDbContext (seguranca.usuario)
/// ou diretamente via queries de leitura ao schema seguranca.
/// </summary>
public sealed class CrmDbContext(DbContextOptions<CrmDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Schema padrão para todas as entidades deste contexto.
        // Nenhuma entidade pode ser mapeada para outros schemas (ex: seguranca, public).
        modelBuilder.HasDefaultSchema("crm");
        AtividadeTipo.Configurar(modelBuilder);
        SuporteModelo.Configurar(modelBuilder);
        WhatsAppVariavelMapeamento.Configurar(modelBuilder);

        var webhook = modelBuilder.Entity<SisnetsulWebhookEvento>();
        webhook.ToTable("sisnetsul_webhook_evento");
        webhook.HasKey(x => x.Id);
        webhook.Property(x => x.Id).HasColumnName("id").UseSerialColumn();
        webhook.Property(x => x.RecebidoEm).HasColumnName("recebido_em").HasDefaultValueSql("now()");
        webhook.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb");
        webhook.Property(x => x.Headers).HasColumnName("headers").HasColumnType("jsonb");
        webhook.Property(x => x.IpOrigem).HasColumnName("ip_origem");
        webhook.Property(x => x.Processado).HasColumnName("processado").HasDefaultValue(false);

        var chamada = modelBuilder.Entity<VoipChamada>();
        // O SQL da migration gerencia a tabela e as suas chaves externas.
        chamada.ToTable("voip_chamada", tabela => tabela.ExcludeFromMigrations());
        chamada.HasKey(x => x.Id);
        chamada.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        chamada.Property(x => x.NegocioId).HasColumnName("negocio_id");
        chamada.Property(x => x.ClienteId).HasColumnName("cliente_id");
        chamada.Property(x => x.UsuarioId).HasColumnName("usuario_id");
        chamada.Property(x => x.Ramal).HasColumnName("ramal").HasMaxLength(12);
        chamada.Property(x => x.Destino).HasColumnName("destino").HasMaxLength(15);
        chamada.Property(x => x.Status).HasColumnName("status").HasMaxLength(24);
        chamada.Property(x => x.HttpStatus).HasColumnName("http_status");
        chamada.Property(x => x.CodigoErro).HasColumnName("codigo_erro").HasMaxLength(64);
        chamada.Property(x => x.MensagemErro).HasColumnName("mensagem_erro");
        chamada.Property(x => x.CriadoEm).HasColumnName("criado_em").HasDefaultValueSql("now()");
    }
}
