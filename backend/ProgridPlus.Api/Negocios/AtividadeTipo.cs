using Microsoft.EntityFrameworkCore;

namespace ProgridPlus.Api.Negocios;

public sealed class AtividadeTipo
{
    public Guid PublicId { get; init; }
    public string Codigo { get; init; } = "";
    public string Nome { get; set; } = "";
    public string Icone { get; set; } = "";
    public string Cor { get; set; } = "";
    public bool Ativo { get; set; } = true;
    public bool Protegido { get; init; }
    public bool Sistema { get; init; }
    public int Ordem { get; init; } = 100;
    public long? CriadoPor { get; init; }
    public long? AtualizadoPor { get; set; }
    public DateTime CriadoEm { get; init; }
    public DateTime AtualizadoEm { get; set; }

    internal static void Configurar(ModelBuilder modelBuilder)
    {
        var tipo = modelBuilder.Entity<AtividadeTipo>();
        tipo.ToTable("atividade_tipo");
        tipo.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("uq_atividade_tipo_public_id");
        tipo.Property(x => x.PublicId).HasColumnName("public_id").HasDefaultValueSql("gen_random_uuid()");
        tipo.HasKey(x => x.Codigo).HasName("pk_atividade_tipo");
        tipo.Property(x => x.Codigo).HasColumnName("codigo").HasMaxLength(50);
        tipo.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(100);
        tipo.Property(x => x.Icone).HasColumnName("icone").HasMaxLength(20);
        tipo.Property(x => x.Cor).HasColumnName("cor").HasMaxLength(12);
        tipo.Property(x => x.Ativo).HasColumnName("ativo");
        tipo.Property(x => x.Protegido).HasColumnName("protegido");
        tipo.Property(x => x.Sistema).HasColumnName("sistema");
        tipo.Property(x => x.Ordem).HasColumnName("ordem");
        tipo.Property(x => x.CriadoPor).HasColumnName("criado_por");
        tipo.Property(x => x.AtualizadoPor).HasColumnName("atualizado_por");
        tipo.Property(x => x.CriadoEm).HasColumnName("criado_em");
        tipo.Property(x => x.AtualizadoEm).HasColumnName("atualizado_em");
    }
}
