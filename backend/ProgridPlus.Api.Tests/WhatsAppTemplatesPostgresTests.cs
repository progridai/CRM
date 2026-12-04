using Dapper;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;
using ProgridPlus.Api.Data.Migrations;
using ProgridPlus.Api.WhatsApp;
using Xunit;
using static ProgridPlus.Api.Tests.WhatsAppTemplatesTests;

namespace ProgridPlus.Api.Tests;

public sealed class WhatsAppTemplatesPostgresTests
{
    internal const string VariavelSocket = "CRM_WHATSAPP_TEST_PG_SOCKET";

    [WhatsAppPostgresLocalFact]
    public async Task MigraCatalogoImportaSemDuplicarEIsolaCanais()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.True(Path.IsPathFullyQualified(socket));
        Assert.True(File.Exists(Path.Combine(socket, ".s.PGSQL.55493")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = 55493, Database = "whatsapp_templates_test", Username = Environment.UserName,
        };

        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync("""
            CREATE SCHEMA crm;
            CREATE TABLE crm.integracao (id bigint PRIMARY KEY, codigo text);
            CREATE TABLE crm.integracao_whatsapp_configuracao (
                integracao_id bigint, canal text, template_padrao text, template_language text, mensagem_template text
            );
            INSERT INTO crm.integracao VALUES (1, 'sisnetsul_whatsapp');
            INSERT INTO crm.integracao_whatsapp_configuracao
            VALUES (1, '551100000000', 'inadimplentes_aviso_parcela', 'pt_BR', 'Olá, {{nome}}.');
            """);

        try
        {
            var migration = new CriarCatalogoTemplatesWhatsApp();
            await db.ExecuteAsync(Assert.IsType<SqlOperation>(Assert.Single(migration.UpOperations)).Sql);
            var config = new WhatsAppConfiguracaoInterna(1, Guid.Empty, "Teste", "sisnetsul", "https://example.test",
                "/disparo", Canal, NomePadrao, "pt_BR", "Olá, {{1}}.", "Seguro padrão", false, null, null, 10, default, null);
            var padrao = Assert.Single(await WhatsAppCatalogoTemplates.ListarAsync(db, config, default));
            Assert.True(padrao.Padrao);
            Assert.NotNull(padrao.PublicId);
            Assert.Equal(config.MensagemTemplate, padrao.Corpo);

            var primeiro = await Importar((Canal, ModeloPosicional), (OutroCanal, ModeloPosicional), (Canal, ModeloNomeado));
            Assert.Equal(new WhatsAppImportacaoTemplatesDto(1, 1, 1), primeiro);
            Assert.Equal(0, await db.ExecuteScalarAsync<int>(
                "SELECT count(*) FROM crm.whatsapp_template WHERE canal <> @Canal", new { Canal }));
            var outroId = await db.QuerySingleAsync<Guid>("""
                INSERT INTO crm.whatsapp_template (canal, nome, idioma, status, parameter_format, corpo, origem)
                VALUES (@Canal, @Nome, 'pt_BR', 'APPROVED', 'POSITIONAL', 'Modelo anterior de outro canal', 'csv')
                RETURNING public_id;
                """, new { Canal = OutroCanal, Nome = NomePadrao });
            var atualizadoEm = await db.QuerySingleAsync<DateTime>(
                "SELECT atualizado_em FROM crm.whatsapp_template WHERE public_id = @PublicId", new { padrao.PublicId });
            var repetido = await Importar((Canal, ModeloPosicional), (OutroCanal, ModeloPosicional), (Canal, ModeloNomeado));
            Assert.Equal(new WhatsAppImportacaoTemplatesDto(0, 0, 3), repetido);
            Assert.Equal(atualizadoEm, await db.QuerySingleAsync<DateTime>(
                "SELECT atualizado_em FROM crm.whatsapp_template WHERE public_id = @PublicId", new { padrao.PublicId }));

            var modelos = await WhatsAppCatalogoTemplates.ListarAsync(db, config, default);
            Assert.Equal(2, modelos.Count);
            Assert.All(modelos, item => Assert.Equal(Canal, item.Canal));
            var padraoImportado = await WhatsAppCatalogoTemplates.ResolverAsync(db, config, null, default);
            Assert.Equal(padrao.PublicId, padraoImportado.PublicId);
            Assert.Equal("Aviso de parcela", padraoImportado.Cabecalho);
            var nomeado = Assert.Single(modelos, modelo => !modelo.Padrao);
            Assert.Equal("NAMED", (await WhatsAppCatalogoTemplates.ResolverAsync(db, config, nomeado.PublicId, default)).ParameterFormat);

            Assert.Equal("Modelo anterior de outro canal", await db.QuerySingleAsync<string>(
                "SELECT corpo FROM crm.whatsapp_template WHERE public_id = @PublicId", new { PublicId = outroId }));
            await Assert.ThrowsAsync<ArgumentException>(() => WhatsAppCatalogoTemplates.ResolverAsync(db, config, outroId, default));

            var corpoNovo = ModeloNomeado.Replace("informa", "avisa", StringComparison.Ordinal);
            Assert.Equal(new WhatsAppImportacaoTemplatesDto(0, 1, 0), await Importar((Canal, corpoNovo)));
            Assert.Contains("avisa", (await WhatsAppCatalogoTemplates.ResolverAsync(db, config, nomeado.PublicId, default)).Corpo);
            var desativado = corpoNovo.Replace("APPROVED", "PAUSED", StringComparison.Ordinal);
            Assert.Equal(new WhatsAppImportacaoTemplatesDto(0, 1, 0), await Importar((Canal, desativado)));
            Assert.Single(await WhatsAppCatalogoTemplates.ListarAsync(db, config, default));
            await Assert.ThrowsAsync<ArgumentException>(() =>
                WhatsAppCatalogoTemplates.ResolverAsync(db, config, nomeado.PublicId, default));

            await db.ExecuteAsync(Assert.IsType<SqlOperation>(Assert.Single(migration.DownOperations)).Sql);
            Assert.Null(await db.ExecuteScalarAsync<string>("SELECT to_regclass('crm.whatsapp_template')::text"));
            Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM crm.integracao_whatsapp_configuracao;"));
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm CASCADE;");
        }

        async Task<WhatsAppImportacaoTemplatesDto> Importar(params (string Canal, string Json)[] linhas)
        {
            await using var conexao = new NpgsqlConnection(opcoes.ConnectionString);
            using var arquivo = Csv(linhas);
            return await WhatsAppCatalogoTemplates.ImportarAsync(conexao, arquivo, Canal, default);
        }
    }
}

internal sealed class WhatsAppPostgresLocalFactAttribute : FactAttribute
{
    public WhatsAppPostgresLocalFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(WhatsAppTemplatesPostgresTests.VariavelSocket)))
            Skip = "Requer o socket de um PostgreSQL descartável (porta 55493, banco whatsapp_templates_test vazio).";
    }
}
