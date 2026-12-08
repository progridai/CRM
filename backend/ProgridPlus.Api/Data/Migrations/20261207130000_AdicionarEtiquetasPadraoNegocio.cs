using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProgridPlus.Api.Data.Migrations;

[DbContext(typeof(CrmDbContext))]
[Migration("20261207130000_AdicionarEtiquetasPadraoNegocio")]
public sealed class AdicionarEtiquetasPadraoNegocio : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        INSERT INTO crm.etiqueta_negocio (nome, nome_normalizado, cor)
        SELECT padrao.nome, padrao.nome_normalizado, padrao.cor
        FROM (VALUES
            ('Quer cancelar', 'quer cancelar', 'rosa'),
            ('Falecido', 'falecido', 'cinza')
        ) AS padrao(nome, nome_normalizado, cor)
        WHERE NOT EXISTS (
            SELECT 1 FROM crm.etiqueta_negocio existente
            WHERE lower(existente.nome_normalizado COLLATE "C") = padrao.nome_normalizado
        )
        ON CONFLICT (nome_normalizado) DO NOTHING;
        """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // O catálogo pode conter etiquetas preexistentes, editadas ou já vinculadas a negócios.
    }
}
