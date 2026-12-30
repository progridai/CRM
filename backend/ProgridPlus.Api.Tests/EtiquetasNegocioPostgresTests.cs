using ProgridPlus.Api.Contatos;
using ProgridPlus.Api.Comtele;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Data.Migrations;
using ProgridPlus.Api.Negocios;
using ProgridPlus.Api.Importacoes;
using ProgridPlus.Api.Voip;
using ProgridPlus.Api.Seguranca;
using ProgridPlus.Api.WhatsApp;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class EtiquetasNegocioPostgresTests
{
    internal const string VariavelSocket = "CRM_ETIQUETAS_TEST_PG_SOCKET";
    private const int Porta = 55494;
    private const string Catalogo = "/api/etiquetas-negocio";
    private const string HostHomologacao = "bravito-crm-backend-dev.lchoyg.easypanel.host";
    private const string HostProducao = "api-progridmais.bravida.com.br";
    private const string SimulacaoSisnetsul = "/api/integracoes/sisnetsul/webhook/simular";

    [EtiquetasPostgresLocalFact]
    public async Task TiposDeAtividadeAceitamNovosCodigosEPreservamRegistrosExistentes()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);
        try
        {
            await db.ExecuteAsync("""
                ALTER TABLE crm.atividade ADD COLUMN deleted_at timestamptz;
                INSERT INTO crm.atividade (negocio_id, tipo) VALUES (1, 'whatsapp'), (1, 'sistema');
                INSERT INTO crm.atividade_atalho (nome, tipo, titulo_padrao)
                VALUES ('Atalho antigo', 'tipo/legado', 'Título antigo');
                """);
            await ExecutarOperacoesAsync(db, new CriarTiposAtividade().UpOperations);
            await using var app = await IniciarAsync(opcoes.ConnectionString);
            using var usuario = CriarCliente(app, "usuario");
            using var admin = CriarCliente(app, "admin");
            const string atalhos = "/api/atividadesrapidas";
            const string tipos = "/api/atividade-tipos";
            var negocio = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio WHERE id = 1");
            var rotaAtividades = $"/api/negocios/{negocio}/atividades";
            var catalogo = (await admin.GetFromJsonAsync<AtividadeTipoDto[]>(tipos + "/todos"))!;
            Assert.Contains(catalogo, tipo => tipo.Codigo == "tipo/legado" && !tipo.Ativo);
            Assert.Empty((await usuario.GetFromJsonAsync<AtividadeAtalhoDto[]>(atalhos))!);
            Assert.Equal(HttpStatusCode.Forbidden, (await usuario.GetAsync(atalhos + "?somenteAtivos=false")).StatusCode);

            var resposta = await admin.PostAsJsonAsync(tipos, new SalvarAtividadeTipoCommand("Visita externa", "calendario", "turquesa"));
            Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
            var customizado = (await resposta.Content.ReadFromJsonAsync<AtividadeTipoDto>())!;
            foreach (var tipo in new[] { "email", "sms", customizado.Codigo })
            {
                Assert.Equal(HttpStatusCode.Created, (await usuario.PostAsJsonAsync(rotaAtividades,
                    new RegistrarAtividadeCommand(tipo, "Interação de teste", null))).StatusCode);
            }
            foreach (var tipo in new[] { "sistema", "inexistente", "tipo/legado" })
            {
                Assert.Equal(HttpStatusCode.BadRequest, (await usuario.PostAsJsonAsync(rotaAtividades,
                    new RegistrarAtividadeCommand(tipo, "Interação inválida", null))).StatusCode);
            }

            var comando = new SalvarAtividadeAtalhoCommand
            {
                Nome = "Atalho de teste", Tipo = "email", TituloPadrao = "Contato de teste", Ativo = true
            };
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(atalhos, comando with { Tipo = "sistema" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync(atalhos, comando)).StatusCode);
            var criado = Assert.Single((await usuario.GetFromJsonAsync<AtividadeAtalhoDto[]>(atalhos))!);
            Assert.Equal("email", criado.Tipo);
            var rotaAtalho = $"{atalhos}/{criado.PublicId}";
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(rotaAtalho, comando with { Tipo = customizado.Codigo })).StatusCode);

            var rotaTipo = $"{tipos}/{customizado.PublicId}";
            Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync(rotaTipo)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync(rotaTipo + "/status", new { ativo = false })).StatusCode);
            Assert.Empty((await usuario.GetFromJsonAsync<AtividadeAtalhoDto[]>(atalhos))!);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(rotaAtalho)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync(rotaTipo)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await usuario.PostAsJsonAsync(rotaAtividades,
                new RegistrarAtividadeCommand(customizado.Codigo, "Atividade inativa", null))).StatusCode);

            var whatsapp = Assert.Single(catalogo, tipo => tipo.Codigo == "whatsapp");
            Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"{tipos}/{whatsapp.PublicId}/status", new { ativo = false })).StatusCode);
            await db.ExecuteAsync("INSERT INTO crm.atividade (negocio_id, tipo) VALUES (1, 'whatsapp'), (1, 'ligacao');");
            var atividades = (await usuario.GetFromJsonAsync<AtividadeDto[]>($"/api/negocios/atividades?negocioIds={negocio}"))!;
            Assert.Equal(7, atividades.Length);
            Assert.Contains(atividades, atividade => atividade.Tipo == "email" && atividade.TipoNome == "E-mail");
            Assert.Contains(atividades, atividade => atividade.Tipo == "sms" && atividade.TipoNome == "SMS");
            Assert.Contains(atividades, atividade => atividade.Tipo == customizado.Codigo && atividade.TipoIcone == "calendario");
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    [EtiquetasPostgresLocalFact]
    public async Task MigraEExercitaCatalogoVinculosHistoricoEPermissoesPelaApi()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);

        try
        {
            var contextoOpcoes = new DbContextOptionsBuilder<CrmDbContext>()
                .UseNpgsql(opcoes.ConnectionString, pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm"))
                .Options;
            await using var contexto = new CrmDbContext(contextoOpcoes);
            const string migration = "20261207120000_CriarEtiquetasNegocio";
            const string configuracaoIndicadores = "20261207123000_CriarConfiguracaoIndicadores";
            const string novosPadroes = "20261207130000_AdicionarEtiquetasPadraoNegocio";
            Assert.Contains(migration, contexto.Database.GetMigrations());
            var anteriores = contexto.Database.GetMigrations().TakeWhile(id => id != migration).ToArray();
            await db.ExecuteAsync("""
                CREATE TABLE crm.whatsapp_template (id bigint PRIMARY KEY);
                CREATE TABLE crm.integracao_whatsapp_configuracao (integracao_id bigint PRIMARY KEY);
                CREATE TABLE crm.__efmigrationshistory ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
                INSERT INTO crm.__efmigrationshistory
                SELECT id, '10.0.12' FROM unnest(@anteriores::text[]) AS anterior(id);
                """, new { anteriores });
            await contexto.Database.MigrateAsync("20261209130000_AdicionarExclusaoLogicaAtividade");
            var aplicadas = await contexto.Database.GetAppliedMigrationsAsync();
            Assert.Contains(migration, aplicadas);
            Assert.Contains(novosPadroes, aplicadas);
            await ExecutarOperacoesAsync(db, new AdicionarOcultacaoManualNegocio().UpOperations);
            await using var app = await IniciarAsync(opcoes.ConnectionString);
            using var anonimo = app.GetTestClient();
            using var semAcesso = CriarCliente(app, "sem-acesso");
            using var usuario = CriarCliente(app, "usuario");
            using var admin = CriarCliente(app, "admin");
            var negocio = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio WHERE id = 1");
            var outro = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio WHERE id = 2");
            var vinculo = $"/api/negocios/{negocio}/etiqueta";

            Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Catalogo)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await semAcesso.DeleteAsync(vinculo)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await semAcesso.PutAsJsonAsync(vinculo, new AplicarEtiquetaNegocioCommand(Guid.NewGuid()))).StatusCode);
            var padroes = await ListarCatalogo(usuario);
            Assert.Equal(8, padroes.Length);
            var querCancelar = Assert.Single(padroes, etiqueta => etiqueta.Nome == "Quer cancelar");
            Assert.Equal("rosa", querCancelar.Cor);
            var falecido = Assert.Single(padroes, etiqueta => etiqueta.Nome == "Falecido");
            Assert.Equal("cinza", falecido.Cor);

            var resposta = await usuario.PostAsJsonAsync(Catalogo, new SalvarEtiquetaNegocioCommand("  Em cartório  ", "rosa"));
            Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
            var personalizada = Assert.IsType<EtiquetaNegocioDto>(await resposta.Content.ReadFromJsonAsync<EtiquetaNegocioDto>());
            Assert.Equal("Em cartório", personalizada.Nome);
            var item = $"{Catalogo}/{personalizada.PublicId}";
            Assert.Equal(HttpStatusCode.Conflict, (await usuario.PostAsJsonAsync(Catalogo, new SalvarEtiquetaNegocioCommand("EM CARTORIO", "rosa"))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await usuario.PostAsJsonAsync(Catalogo, new SalvarEtiquetaNegocioCommand("Outra", "invalida"))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await usuario.PutAsJsonAsync(item, new SalvarEtiquetaNegocioCommand("Outra", "rosa"))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await usuario.DeleteAsync(item)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(item, new SalvarEtiquetaNegocioCommand(padroes[0].Nome.ToUpperInvariant(), "rosa"))).StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, await Aplicar(personalizada.PublicId));
            Assert.Equal(HttpStatusCode.NoContent, await Aplicar(personalizada.PublicId));
            var negocios = await ListarNegocios(usuario);
            Assert.Equal(personalizada.PublicId, negocios.Single(n => n.PublicId == negocio).Etiqueta?.PublicId);
            Assert.Null(negocios.Single(n => n.PublicId == outro).Etiqueta);

            var retorno = padroes.Single(e => e.Nome == "Retorno agendado");
            Assert.Equal(HttpStatusCode.NoContent, await Aplicar(retorno.PublicId));
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Catalogo}/{retorno.PublicId}", new SalvarEtiquetaNegocioCommand("Novo retorno", "verde"))).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Catalogo}/{retorno.PublicId}")).StatusCode);
            Assert.DoesNotContain(await ListarCatalogo(usuario), e => e.PublicId == retorno.PublicId);
            var etiquetaMantida = (await ListarNegocios(usuario)).Single(n => n.PublicId == negocio).Etiqueta;
            Assert.Equal("Novo retorno", etiquetaMantida?.Nome);
            Assert.Equal("verde", etiquetaMantida?.Cor);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, await Aplicar(retorno.PublicId));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, await Aplicar(Guid.NewGuid()));
            Assert.Equal(HttpStatusCode.NotFound, (await usuario.DeleteAsync($"/api/negocios/{Guid.NewGuid()}/etiqueta")).StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, (await usuario.DeleteAsync(vinculo)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await usuario.DeleteAsync(vinculo)).StatusCode);
            Assert.Null((await ListarNegocios(usuario)).Single(n => n.PublicId == negocio).Etiqueta);
            var historico = await db.QueryAsync<string>("""
                SELECT descricao FROM crm.negocio_historico
                WHERE negocio_id = 1 AND usuario_id = 1 AND tipo_evento = 'etiqueta_alterada'
                ORDER BY id;
                """);
            Assert.Equal(new[]
            {
                "Etiqueta \"Em cartório\" aplicada.",
                "Etiqueta alterada de \"Em cartório\" para \"Retorno agendado\".",
                "Etiqueta \"Novo retorno\" removida."
            }, historico);
            Assert.Equal(3, await db.ExecuteScalarAsync<int>("SELECT count(*) FROM crm.negocio_historico;"));

            await ExecutarOperacoesAsync(db, new AdicionarOcultacaoManualNegocio().DownOperations);
            await contexto.Database.MigrateAsync(configuracaoIndicadores);
            Assert.DoesNotContain(novosPadroes, await contexto.Database.GetAppliedMigrationsAsync());
            await db.ExecuteAsync("""
                UPDATE crm.etiqueta_negocio
                SET nome = 'Quér cancelar', nome_normalizado = 'QUER CANCELAR', cor = 'verde'
                WHERE public_id = @PublicId
                """, new { querCancelar.PublicId });
            await contexto.Database.MigrateAsync("20261209130000_AdicionarExclusaoLogicaAtividade");
            Assert.Contains(novosPadroes, await contexto.Database.GetAppliedMigrationsAsync());
            var reprocessadas = await ListarCatalogo(usuario);
            Assert.Equal(8, reprocessadas.Length);
            var variante = Assert.Single(reprocessadas, etiqueta => etiqueta.Nome == "Quér cancelar");
            Assert.Equal(querCancelar.PublicId, variante.PublicId);
            Assert.Equal("verde", variante.Cor);
            Assert.DoesNotContain(reprocessadas, etiqueta => etiqueta.Nome == "Quer cancelar");
            Assert.Equal(falecido.PublicId, Assert.Single(reprocessadas, etiqueta => etiqueta.Nome == "Falecido").PublicId);
            await db.ExecuteAsync("DELETE FROM crm.negocio_historico WHERE tipo_evento = 'etiqueta_alterada';");
            await contexto.Database.MigrateAsync(anteriores[^1]);
            Assert.Null(await db.ExecuteScalarAsync<string?>("SELECT to_regclass('crm.etiqueta_negocio')::text"));
            return;

            async Task<HttpStatusCode> Aplicar(Guid etiqueta)
            {
                using var resultado = await usuario.PutAsJsonAsync(vinculo, new AplicarEtiquetaNegocioCommand(etiqueta));
                return resultado.StatusCode;
            }
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    [EtiquetasPostgresLocalFact]
    public async Task EncerramentoDeCargasOcultaSoSemOutroMesERevinculoPreservaFicha()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);
        try
        {
            await ExecutarOperacoesAsync(db, new CriarObservacaoCliente().UpOperations);
            const string anterior = "20261217160000_ProcessarWebhookSisnetsul";
            const string ocultacaoManual = "20261217170000_AdicionarOcultacaoManualNegocio";
            var contextoOpcoes = new DbContextOptionsBuilder<CrmDbContext>()
                .UseNpgsql(opcoes.ConnectionString, pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm")).Options;
            await using var contexto = new CrmDbContext(contextoOpcoes);
            var anteriores = contexto.Database.GetMigrations().TakeWhile(id => id != ocultacaoManual).ToArray();
            Assert.Equal(anterior, anteriores[^1]);
            await db.ExecuteAsync("""
                CREATE TABLE crm.__efmigrationshistory ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
                INSERT INTO crm.__efmigrationshistory
                SELECT id, '10.0.12' FROM unnest(@anteriores::text[]) AS anterior(id);
                """, new { anteriores });

            var migrador = contexto.GetService<IMigrator>();
            await migrador.MigrateAsync(ocultacaoManual);
            Assert.Contains(ocultacaoManual, await contexto.Database.GetAppliedMigrationsAsync());
            await migrador.MigrateAsync(anterior);
            Assert.DoesNotContain(ocultacaoManual, await contexto.Database.GetAppliedMigrationsAsync());
            Assert.False(await db.ExecuteScalarAsync<bool>("""
                SELECT EXISTS (SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'crm' AND table_name = 'negocio' AND column_name = 'ocultado_manualmente');
                """));
            await migrador.MigrateAsync(ocultacaoManual);
            await db.ExecuteAsync("""
                ALTER TABLE crm.atividade ADD COLUMN deleted_at timestamptz;
                CREATE TABLE crm.etiqueta_negocio (id bigint, public_id uuid, nome text, cor text);
                ALTER TABLE crm.negocio ADD COLUMN etiqueta_id bigint;
                ALTER TABLE crm.negocio_etapa ADD COLUMN nome text;
                UPDATE crm.negocio_etapa SET nome = 'Nova Posição';
                INSERT INTO crm.negocio_etapa VALUES (2, 'aberta', 'contato_em_andamento', 'Contatado');
                ALTER TABLE crm.negocio_historico ADD COLUMN etapa_anterior_id bigint;
                UPDATE crm.negocio SET referencia = 'manual' WHERE id = 1;
                UPDATE crm.negocio SET referencia = 'legado', origem = 'Importação antiga' WHERE id = 2;
                INSERT INTO crm.negocio (id, referencia, valor) VALUES
                    (3, 'retirado', 500), (4, 'outro-mes', 600), (5, 'mantido', 700),
                    (6, 'falha', 800), (7, 'inativo', 1000), (8, 'excluido', 1100),
                    (9, 'sem-periodo', 300), (10, 'retirado-no-limpar', 900), (11, 'limpar-com-outro-mes', 650);
                UPDATE crm.negocio SET ativo = false WHERE id = 7;
                UPDATE crm.negocio SET deleted_at = now() WHERE id = 8;
                UPDATE crm.negocio SET created_at = '2026-10-01T00:00:00Z'::timestamptz + id * interval '1 minute';
                UPDATE crm.negocio SET etapa_id = 2 WHERE id = 3;
                INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em, etapa_nova_id)
                    VALUES (3, 1, 'mudanca_etapa', 'Contato fictício', now(), 2);
                INSERT INTO crm.atividade (negocio_id, ocorrido_em, descricao) VALUES
                    (3, '2026-12-07 18:37:11Z', 'Repetida'), (3, '2026-12-07 18:37:02Z', 'Repetida'),
                    (4, '2026-12-07 18:37:20Z', 'Repetida'), (4, '2026-12-07 18:38:00Z', 'Repetida');
                INSERT INTO core.pessoa_contato VALUES (1,1,'CELULAR',true,true,'51990000001');
                ALTER TABLE seguranca.usuario ADD COLUMN username text;
                CREATE TABLE crm.comtele_configuracao (
                    id bigint, base_url text, sender text, incluir_prefixo_55 bool, chave_protegida text
                );
                CREATE TABLE crm.sms_disparo (id uuid, conteudo text, criado_em timestamptz, usuario_id bigint, origem text);
                CREATE TABLE crm.sms_destinatario (disparo_id uuid, status text);
                CREATE TABLE crm.integracao (
                    id bigint, public_id uuid, nome text, fornecedor text, base_url text, endpoint_disparo text,
                    atualizado_em timestamptz, atualizado_por bigint, codigo text, ativo bool
                );
                INSERT INTO crm.integracao VALUES (1,gen_random_uuid(),'Teste','Teste','https://example.test','enviar',
                    now(),1,'sisnetsul_whatsapp',true);
                CREATE TABLE crm.integracao_whatsapp_configuracao (
                    integracao_id bigint, canal text, template_padrao text, template_language text,
                    mensagem_template text, seguro_padrao text, abrir_atendimento bool, fila_disparo text,
                    agente_disparo text, timeout_segundos int, fila_padrao_id bigint
                );
                INSERT INTO crm.integracao_whatsapp_configuracao VALUES
                    (1,'canal-teste','modelo-teste','pt_BR','Parcela {{2}} do teste.','Seguro fictício',false,NULL,NULL,5,NULL);
                CREATE TABLE crm.sisnetsul_sincronizacao (canal text);
                CREATE TABLE crm.whatsapp_template (
                    public_id uuid, nome text, canal text, idioma text, categoria text, status text, parameter_format text,
                    cabecalho text, corpo text, rodape text, variaveis jsonb, ativo bool, origem text
                );
                CREATE TABLE crm.whatsapp_template_variavel_mapeamento (
                    canal text, nome text, idioma text, chave text, versao_modelo text, fonte text, texto_fixo text,
                    confirmado_por bigint, confirmado_em timestamptz, criado_em timestamptz, atualizado_em timestamptz
                );
                INSERT INTO crm.importacao_operacao VALUES
                    (1, 2026, 12, 'SUCESSO'), (2, 2026, 11, 'SUCESSO'), (3, 2026, 10, 'ERRO'),
                    (4, NULL, NULL, 'SUCESSO'), (5, 2026, 12, 'SUCESSO'), (6, 2026, 12, 'SUCESSO'),
                    (7, 2027, 1, 'SUCESSO');
                INSERT INTO crm.importacao_negocio VALUES
                    (3,1,NULL), (4,1,NULL), (4,2,NULL), (5,1,NULL), (6,3,5), (7,1,5),
                    (8,1,NULL), (9,4,5), (10,1,NULL), (11,1,NULL), (11,2,NULL);
                """);
            await ExecutarOperacoesAsync(db, new CriarTiposAtividade().UpOperations);
            await ExecutarOperacoesAsync(db, new CriarFechamentoMesCobranca().UpOperations);
            await using var app = await IniciarAsync(opcoes.ConnectionString);
            using var usuario = CriarCliente(app, "usuario");

            const string rota = "/api/negocios";
            Task<NegocioListaDto[]?> Buscar(string filtro = "") =>
                usuario.GetFromJsonAsync<NegocioListaDto[]>(rota + filtro);
            var antes = (await Buscar("?recorte=todos"))!;
            Assert.Equal(9, antes.Length);
            var atividadeA = Assert.Single(antes, n => n.Referencia == "retirado");
            var atividadeB = Assert.Single(antes, n => n.Referencia == "outro-mes");
            Assert.Equal(2, atividadeA.AtividadesCount);
            Assert.Equal(2, atividadeB.AtividadesCount);
            var atividades = await usuario.GetFromJsonAsync<AtividadeDto[]>(
                rota + $"/atividades?negocioIds={atividadeA.PublicId},{atividadeB.PublicId}");
            Assert.NotNull(atividades);
            Assert.Equal(4, atividades.Length);
            Assert.All(atividades, atividade => Assert.Equal("1", atividade.UsuarioId));
            var idsSms = antes.Where(n => n.Referencia is "manual" or "retirado").Select(n => n.PublicId).ToArray();
            const string previaSms = "/api/sms/disparos/preview";
            const string envioSms = "/api/sms/disparos";
            const string previaWhatsApp = "/api/whatsapp/disparos/preview";
            const string envioWhatsApp = "/api/whatsapp/disparos";
            using var previaAnteriorResponse = await usuario.PostAsJsonAsync(previaSms, new SmsSelecaoRequest(idsSms));
            previaAnteriorResponse.EnsureSuccessStatusCode();
            var previaAnterior = (await previaAnteriorResponse.Content.ReadFromJsonAsync<SmsPreviaDto>())!;
            Assert.Equal(1, previaAnterior.TotalValidos);

            async Task ConferirRecusa(HttpResponseMessage resposta, string motivo)
            {
                using (resposta)
                {
                    Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
                    var erro = await resposta.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
                    Assert.Equal(motivo, erro.GetProperty("message").GetString());
                }
            }

            // Substituir encerra apenas os ausentes do mês e liga as linhas presentes à nova operação.
            await db.ExecuteAsync("""
                BEGIN;
                UPDATE crm.importacao_negocio SET encerrado_por_operacao_id = 5
                    WHERE importacao_operacao_id = 1 AND negocio_id IN (3,4);
                INSERT INTO crm.importacao_negocio VALUES (5,5,NULL);
                COMMIT;
                """);
            var visiveis = (await Buscar("?recorte=todos"))!;
            Assert.Equal(new[] { "falha", "legado", "limpar-com-outro-mes", "mantido", "manual", "outro-mes", "retirado-no-limpar", "sem-periodo" },
                visiveis.Select(n => n.Referencia).Order(StringComparer.Ordinal));
            Assert.Equal(new[] { "2026-11" }, Assert.Single(visiveis, n => n.Referencia == "outro-mes").MesesCobranca);
            Assert.Equal(3, (await Buscar("?mesCobranca=2026-12"))!.Length);
            var oculto = Assert.Single((await Buscar("?incluirOcultos=true"))!, n => n.Oculto);
            Assert.Equal("retirado", oculto.Referencia);
            Assert.Equal("contato_em_andamento", oculto.EtapaCodigo);
            Assert.Equal(2, oculto.AtividadesCount);
            Assert.DoesNotContain((await Buscar("?mesCobranca=2026-11"))!, n => n.PublicId == oculto.PublicId);
            Assert.DoesNotContain((await Buscar("?mesCobranca=2026-12"))!, n => n.PublicId == oculto.PublicId);

            var todosComOcultos = (await Buscar("?incluirOcultos=true"))!;
            static string Json(IEnumerable<NegocioListaDto> itens) =>
                System.Text.Json.JsonSerializer.Serialize(itens.ToArray());

            Assert.Equal(Json(todosComOcultos.Where(n => !n.Oculto)), Json(visiveis));
            Assert.Equal(todosComOcultos.Where(n => n.MesesCobranca.Contains("2026-12")).Select(n => n.PublicId),
                (await Buscar("?mesCobranca=2026-12&incluirOcultos=true"))!.Select(n => n.PublicId));
            Assert.Equal(Json(todosComOcultos.Where(n => n.Oculto)),
                Json((await Buscar("?recorte=ocultos&incluirOcultos=true"))!));
            Assert.Equal(Json(visiveis.Where(n => n.MesesCobranca.Length == 0)),
                Json((await Buscar("?recorte=sem-mes"))!));
            var fichaCliente = await usuario.GetFromJsonAsync<NegocioListaDto[]>(rota + $"/{oculto.PublicId}/carteira-cliente");
            Assert.Equal(Json(todosComOcultos.Where(n => n.ClientePublicId == oculto.ClientePublicId &&
                (n.PublicId == oculto.PublicId || n.MesesCobranca.Contains("2026-12")))), Json(fichaCliente!));
            using var fichaInexistente = await usuario.GetAsync(rota + $"/{Guid.NewGuid()}/carteira-cliente");
            Assert.Equal(HttpStatusCode.NotFound, fichaInexistente.StatusCode);
            using var recorteInvalido = await usuario.GetAsync(rota + "?mesCobranca=2026-12&recorte=ocultos");
            Assert.Equal(HttpStatusCode.BadRequest, recorteInvalido.StatusCode);

            var pedidoMassa = new CriarDisparoWhatsAppRequest("Campanha de teste", idsSms, "massa");
            var pedidoIndividual = pedidoMassa with { Tipo = "individual", NegocioIds = [oculto.PublicId] };
            foreach (var endpoint in new[] { previaWhatsApp, envioWhatsApp })
            {
                await ConferirRecusa(await usuario.PostAsJsonAsync(endpoint, pedidoMassa), NegociosConsulta.MotivoSelecaoComOcultos);
                await ConferirRecusa(await usuario.PostAsJsonAsync(endpoint, pedidoIndividual), NegociosConsulta.MotivoNegocioOculto);
                await ConferirRecusa(await usuario.PostAsJsonAsync(endpoint, pedidoMassa with { NegocioIds = [oculto.PublicId] }),
                    NegociosConsulta.MotivoSelecaoComOcultos);
            }
            await ConferirRecusa(await usuario.PostAsJsonAsync(previaSms, new SmsSelecaoRequest(idsSms)),
                NegociosConsulta.MotivoSelecaoComOcultos);
            await ConferirRecusa(await usuario.PostAsJsonAsync(envioSms,
                new SmsMassaRequest(Guid.NewGuid(), idsSms, "Mensagem de teste", previaAnterior.Revisao)),
                NegociosConsulta.MotivoSelecaoComOcultos);
            var fichaSms = $"/api/sms/negocios/{oculto.PublicId}";
            await ConferirRecusa(await usuario.GetAsync(fichaSms + "/telefones"), NegociosConsulta.MotivoNegocioOculto);
            await ConferirRecusa(await usuario.PostAsJsonAsync(fichaSms + "/enviar",
                new SmsFichaRequest(Guid.NewGuid(), "5551990000001", "Mensagem de teste")), NegociosConsulta.MotivoNegocioOculto);

            var soVisivel = Assert.Single(visiveis, n => n.Referencia == "mantido");
            using var previaUm = await usuario.PostAsJsonAsync(previaWhatsApp, pedidoMassa with { NegocioIds = [soVisivel.PublicId] });
            previaUm.EnsureSuccessStatusCode();
            Assert.Equal(1, (await previaUm.Content.ReadFromJsonAsync<WhatsAppPreviewDto>())!.Aptos);
            using var previaFichaVisivel = await usuario.PostAsJsonAsync(previaWhatsApp,
                pedidoIndividual with { NegocioIds = [soVisivel.PublicId] });
            previaFichaVisivel.EnsureSuccessStatusCode();
            Assert.Equal(1, (await previaFichaVisivel.Content.ReadFromJsonAsync<WhatsAppPreviewDto>())!.Aptos);
            var antigo = Assert.Single(visiveis, n => n.Referencia == "outro-mes");
            using var previaAntiga = await usuario.PostAsJsonAsync(previaWhatsApp,
                pedidoIndividual with { NegocioIds = [antigo.PublicId] });
            previaAntiga.EnsureSuccessStatusCode();
            Assert.Equal(1, (await previaAntiga.Content.ReadFromJsonAsync<WhatsAppPreviewDto>())!.Aptos);
            using var massaAntiga = await usuario.PostAsJsonAsync(previaWhatsApp,
                pedidoMassa with { NegocioIds = [antigo.PublicId] });
            massaAntiga.EnsureSuccessStatusCode();
            Assert.Equal(0, (await massaAntiga.Content.ReadFromJsonAsync<WhatsAppPreviewDto>())!.Aptos);
            var historico = await usuario.GetFromJsonAsync<HistoricoDto[]>(rota + $"/{oculto.PublicId}/historico");
            Assert.Equal("Contato fictício", Assert.Single(historico!).Descricao);

            // Limpar substitui todos os vínculos do mês, inclusive os que retornam na própria carga.
            await db.ExecuteAsync("""
                BEGIN;
                UPDATE crm.importacao_negocio SET encerrado_por_operacao_id = 6
                    WHERE importacao_operacao_id IN (1,5) AND encerrado_por_operacao_id IS NULL;
                INSERT INTO crm.importacao_negocio VALUES (5,6,NULL);
                COMMIT;
                """);
            Assert.Equal("mantido", Assert.Single((await Buscar("?mesCobranca=2026-12"))!).Referencia);
            Assert.Contains((await Buscar("?mesCobranca=2026-11"))!, n => n.Referencia == "limpar-com-outro-mes");
            Assert.Equal(new[] { "retirado", "retirado-no-limpar" }, (await Buscar("?incluirOcultos=true"))!
                .Where(n => n.Oculto).Select(n => n.Referencia).Order(StringComparer.Ordinal));

            await db.ExecuteAsync("INSERT INTO crm.importacao_negocio VALUES (3,7,NULL)");
            var retorno = Assert.Single((await Buscar("?mesCobranca=2027-01"))!);
            Assert.Equal(oculto.PublicId, retorno.PublicId);
            Assert.Equal(oculto.EtapaCodigo, retorno.EtapaCodigo);
            Assert.Equal(oculto.AtividadesCount, retorno.AtividadesCount);
            Assert.False(retorno.Oculto);
            Assert.Single((await usuario.GetFromJsonAsync<SmsFichaDto>(fichaSms + "/telefones"))!.Telefones);
            using var smsRetorno = await usuario.PostAsJsonAsync(previaSms, new SmsSelecaoRequest([retorno.PublicId]));
            smsRetorno.EnsureSuccessStatusCode();
            Assert.Equal(1, (await smsRetorno.Content.ReadFromJsonAsync<SmsPreviaDto>())!.TotalValidos);
            using var whatsAppRetorno = await usuario.PostAsJsonAsync(previaWhatsApp, pedidoIndividual);
            whatsAppRetorno.EnsureSuccessStatusCode();
            Assert.Equal(1, (await whatsAppRetorno.Content.ReadFromJsonAsync<WhatsAppPreviewDto>())!.Aptos);
            var depois = await usuario.GetFromJsonAsync<HistoricoDto[]>(rota + $"/{oculto.PublicId}/historico");
            Assert.Equal(Assert.Single(historico!).Id, Assert.Single(depois!).Id);
            var catalogo = await usuario.GetFromJsonAsync<System.Text.Json.JsonElement>(rota + "/meses-cobranca");
            Assert.Equal(new[] { "2027-01", "2026-12", "2026-11" },
                catalogo.GetProperty("meses").EnumerateArray().Select(m => m.GetString()));
            Assert.Equal("2027-01", catalogo.GetProperty("maisRecente").GetString());

            using var admin = CriarCliente(app, "admin");
            var rotaRetorno = $"{rota}/{retorno.PublicId}";
            await db.ExecuteAsync("""
                INSERT INTO core.pessoa (id, nome) VALUES (2, 'Outro cliente fictício');
                INSERT INTO cadastro.cliente VALUES (2, gen_random_uuid(), 2);
                INSERT INTO crm.negocio (id, cliente_id, referencia) VALUES (12, 2, 'outro-cliente');
                """);

            async Task Ocultar(string rotaNegocio, bool todos = false, string? motivo = null)
            {
                using var resposta = await admin.PatchAsJsonAsync(rotaNegocio + "/ocultar", new OcultarNegocioCommand(todos, motivo));
                Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
            }

            async Task Reexibir(string rotaNegocio)
            {
                using var resposta = await admin.PatchAsync(rotaNegocio + "/reexibir", null);
                Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
            }

            await Ocultar(rotaRetorno, motivo: "  Revisão administrativa  ");
            var ocultado = Assert.Single((await Buscar("?recorte=ocultos"))!, n => n.OcultadoManualmente);
            Assert.Equal(retorno.PublicId, ocultado.PublicId);
            Assert.Equal("Revisão administrativa", ocultado.MotivoOcultacao);
            Assert.Equal(2L, ocultado.OcultadoPor);
            Assert.Equal("Admin Teste", ocultado.NomeOcultadoPor);
            Assert.NotNull(ocultado.OcultadoEm);
            Assert.Equal(retorno.MesesCobranca, ocultado.MesesCobranca);
            Assert.DoesNotContain((await Buscar())!, n => n.PublicId == retorno.PublicId);
            Assert.Contains((await Buscar("?incluirOcultos=true"))!, n => n.PublicId == retorno.PublicId && n.Oculto);
            Assert.Empty((await Buscar("?mesCobranca=2027-01"))!);
            Assert.True(Assert.Single((await Buscar("?mesCobranca=2027-01&incluirOcultos=true"))!).Oculto);
            var carteiraOcultada = (await usuario.GetFromJsonAsync<NegocioListaDto[]>(rotaRetorno + "/carteira-cliente"))!;
            Assert.Single(carteiraOcultada);
            Assert.Contains(carteiraOcultada, n => n.PublicId == retorno.PublicId && n.Oculto);

            await ConferirRecusa(await usuario.PostAsJsonAsync(previaWhatsApp, pedidoIndividual), NegociosConsulta.MotivoNegocioOculto);
            await ConferirRecusa(await usuario.PostAsJsonAsync(envioWhatsApp, pedidoIndividual), NegociosConsulta.MotivoNegocioOculto);
            await ConferirRecusa(await usuario.PostAsJsonAsync(previaWhatsApp, pedidoMassa), NegociosConsulta.MotivoSelecaoComOcultos);
            await ConferirRecusa(await usuario.PostAsJsonAsync(envioWhatsApp, pedidoMassa), NegociosConsulta.MotivoSelecaoComOcultos);
            await ConferirRecusa(await usuario.GetAsync(fichaSms + "/telefones"), NegociosConsulta.MotivoNegocioOculto);
            await ConferirRecusa(await usuario.PostAsJsonAsync(fichaSms + "/enviar",
                new SmsFichaRequest(Guid.NewGuid(), "5551990000001", "Mensagem de teste")), NegociosConsulta.MotivoNegocioOculto);
            await ConferirRecusa(await usuario.PostAsJsonAsync(previaSms, new SmsSelecaoRequest([retorno.PublicId])),
                NegociosConsulta.MotivoSelecaoComOcultos);
            await ConferirRecusa(await usuario.PostAsJsonAsync(envioSms,
                new SmsMassaRequest(Guid.NewGuid(), [retorno.PublicId], "Mensagem de teste", previaAnterior.Revisao)), NegociosConsulta.MotivoSelecaoComOcultos);

            // A reimportação encerra o vínculo anterior, atualiza a posição e cria um novo vínculo no mesmo negócio.
            await db.ExecuteAsync("""
                INSERT INTO crm.importacao_operacao VALUES (8,2027,2,'SUCESSO');
                UPDATE crm.importacao_negocio SET encerrado_por_operacao_id = 8 WHERE negocio_id = 3 AND importacao_operacao_id = 7;
                UPDATE crm.negocio SET data_fim_cobranca = '2027-02-28', updated_at = now()
                WHERE id = 3 AND data_fim_cobranca IS DISTINCT FROM DATE '2027-02-28';
                INSERT INTO crm.importacao_negocio VALUES (3,8,NULL);
                """);
            Assert.Empty((await Buscar("?mesCobranca=2027-02"))!);
            Assert.True(Assert.Single((await Buscar("?recorte=ocultos"))!, n => n.PublicId == retorno.PublicId).OcultadoManualmente);

            await Ocultar(rotaRetorno, todos: true);
            var ocultadosDoCliente = (await Buscar("?recorte=ocultos"))!.Where(n => n.OcultadoManualmente).ToArray();
            Assert.Equal(9, ocultadosDoCliente.Length);
            Assert.All(ocultadosDoCliente, n => Assert.Equal(retorno.ClientePublicId, n.ClientePublicId));
            Assert.DoesNotContain((await Buscar("?recorte=sem-mes"))!, n => n.ClientePublicId == retorno.ClientePublicId);
            Assert.Equal("outro-cliente", Assert.Single((await Buscar("?recorte=todos"))!).Referencia);
            Assert.Equal(0L, await db.ExecuteScalarAsync<long>("SELECT count(*) FROM crm.negocio WHERE id IN (7,8,12) AND ocultado_manualmente"));

            await Reexibir(rotaRetorno);
            await Reexibir(rotaRetorno);
            var reexibido = Assert.Single((await Buscar("?mesCobranca=2027-02"))!);
            Assert.Equal(retorno.PublicId, reexibido.PublicId);
            Assert.Equal(retorno.Valor, reexibido.Valor);
            Assert.Equal(new DateOnly(2027, 2, 28), reexibido.DataFimCobranca);
            Assert.False(reexibido.Oculto);
            Assert.False(reexibido.OcultadoManualmente);
            Assert.Null(reexibido.OcultadoEm);
            Assert.Null(reexibido.OcultadoPor);
            Assert.Null(reexibido.MotivoOcultacao);
            Assert.Equal(8, (await Buscar("?recorte=ocultos"))!.Count(n => n.OcultadoManualmente));

            var semCarga = Assert.Single(ocultadosDoCliente, n => n.Referencia == "retirado-no-limpar");
            await Reexibir($"{rota}/{semCarga.PublicId}");
            Assert.False(Assert.Single((await Buscar("?recorte=ocultos"))!, n => n.PublicId == semCarga.PublicId).OcultadoManualmente);

            var eventos = (await usuario.GetFromJsonAsync<HistoricoDto[]>(rotaRetorno + "/historico"))!;
            var eventoOcultado = Assert.Single(eventos, evento => evento.TipoEvento == "negocio_ocultado");
            Assert.Equal(ocultado.OcultadoEm, eventoOcultado.OcorridoEm);
            Assert.Equal("Admin Teste", eventoOcultado.NomeUsuario);
            Assert.Contains("Revisão administrativa", eventoOcultado.Descricao);
            var eventoReexibido = Assert.Single(eventos, evento => evento.TipoEvento == "negocio_reexibido");
            Assert.Equal("Admin Teste", eventoReexibido.NomeUsuario);
            Assert.True(eventoReexibido.OcorridoEm >= eventoOcultado.OcorridoEm);

            var erroRollback = await Assert.ThrowsAsync<PostgresException>(() => migrador.MigrateAsync(anterior));
            Assert.Contains("A reversão perderia o registro de ocultações manuais", erroRollback.MessageText);
            Assert.Contains(ocultacaoManual, await contexto.Database.GetAppliedMigrationsAsync());
            Assert.Contains((await Buscar("?recorte=ocultos"))!, n => n.OcultadoManualmente);
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    [EtiquetasPostgresLocalFact]
    public async Task ExcluirAtividadePreservaRegistroGrupoEHistoricoComPermissaoEMotivo()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);
        try
        {
            var contextoOpcoes = new DbContextOptionsBuilder<CrmDbContext>()
                .UseNpgsql(opcoes.ConnectionString, pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm")).Options;
            await using var contexto = new CrmDbContext(contextoOpcoes);
            const string migration = "20261209130000_AdicionarExclusaoLogicaAtividade";
            const string anterior = "20261209120000_AdicionarIndicesListagemNegocios";
            var anteriores = contexto.Database.GetMigrations().TakeWhile(id => id != migration).ToArray();
            await db.ExecuteAsync("""
                ALTER TABLE crm.negocio ADD COLUMN etiqueta_id bigint;
                ALTER TABLE crm.negocio_etapa ADD COLUMN nome text;
                ALTER TABLE crm.negocio_historico ADD COLUMN etapa_anterior_id bigint;
                CREATE TABLE crm.etiqueta_negocio (id bigint, public_id uuid, nome text, cor text);
                CREATE TABLE crm.__efmigrationshistory ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
                INSERT INTO crm.__efmigrationshistory
                SELECT id, '10.0.12' FROM unnest(@anteriores::text[]) AS anterior(id);
                """, new { anteriores });

            var migrador = contexto.GetService<IMigrator>();
            await migrador.MigrateAsync(migration);
            await migrador.MigrateAsync(anterior);
            await migrador.MigrateAsync(migration);
            await db.ExecuteAsync("""
                ALTER TABLE crm.negocio ADD COLUMN ocultado_manualmente boolean NOT NULL DEFAULT false,
                    ADD COLUMN ocultado_em timestamptz, ADD COLUMN ocultado_por bigint,
                    ADD COLUMN motivo_ocultacao varchar(500);
                """);

            await ExecutarOperacoesAsync(db, new CriarTiposAtividade().UpOperations);
            await using var app = await IniciarAsync(opcoes.ConnectionString);
            using var criador = CriarCliente(app, "usuario");
            using var outro = CriarCliente(app, "outro-usuario");
            using var admin = CriarCliente(app, "admin");
            var negocios = (await db.QueryAsync<Guid>("SELECT public_id FROM crm.negocio ORDER BY id;")).ToArray();
            const string baseNegocios = "/api/negocios";
            const string titulo = "Contato de teste";
            const string descricao = "Descrição original fictícia.";
            using var registro = await criador.PostAsJsonAsync(baseNegocios + "/atividades",
                new RegistrarAtividadeLoteCommand(negocios, "ligacao", titulo, descricao));
            Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
            var grupo = (await registro.Content.ReadFromJsonAsync<AtividadeDto[]>())!;
            var primeira = Assert.Single(grupo, a => a.NegocioPublicId == negocios[0]);
            var segunda = Assert.Single(grupo, a => a.NegocioPublicId == negocios[1]);
            var lista = baseNegocios + $"/atividades?negocioIds={string.Join(',', negocios)}";

            Assert.All((await outro.GetFromJsonAsync<AtividadeDto[]>(lista))!, a => Assert.False(a.PodeExcluir));
            Assert.All((await criador.GetFromJsonAsync<AtividadeDto[]>(lista))!, a => Assert.True(a.PodeExcluir));
            Assert.All((await admin.GetFromJsonAsync<AtividadeDto[]>(lista))!, a => Assert.True(a.PodeExcluir));

            static Task<HttpResponseMessage> Excluir(HttpClient cliente, Guid negocio, Guid atividade, string? motivo) =>
                cliente.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/negocios/{negocio}/atividades/{atividade}")
                {
                    Content = JsonContent.Create(new ExcluirAtividadeCommand(motivo))
                });

            using var recusa = await Excluir(outro, negocios[0], primeira.PublicId, "Motivo fictício");
            Assert.Equal(HttpStatusCode.Forbidden, recusa.StatusCode);
            using var negocioErrado = await Excluir(admin, negocios[1], primeira.PublicId, "Motivo fictício");
            Assert.Equal(HttpStatusCode.NotFound, negocioErrado.StatusCode);
            foreach (var invalido in new string?[] { null, "", " \t ", new string('x', 501) })
            {
                using var semMotivo = await Excluir(criador, negocios[0], primeira.PublicId, invalido);
                Assert.Equal(HttpStatusCode.BadRequest, semMotivo.StatusCode);
            }
            Assert.Equal(2, (await admin.GetFromJsonAsync<AtividadeDto[]>(lista))!.Length);

            using var excluida = await Excluir(criador, negocios[0], primeira.PublicId, "  Lançamento duplicado.  ");
            Assert.Equal(HttpStatusCode.NoContent, excluida.StatusCode);
            using var repetida = await Excluir(admin, negocios[0], primeira.PublicId, "Motivo que não deve substituir o original");
            Assert.Equal(HttpStatusCode.NoContent, repetida.StatusCode);
            Assert.Equal(segunda.PublicId, Assert.Single((await admin.GetFromJsonAsync<AtividadeDto[]>(lista))!).PublicId);
            var carteira = (await admin.GetFromJsonAsync<NegocioListaDto[]>(baseNegocios))!;
            Assert.Equal(0, Assert.Single(carteira, n => n.PublicId == negocios[0]).AtividadesCount);
            Assert.Equal(1, Assert.Single(carteira, n => n.PublicId == negocios[1]).AtividadesCount);
            Assert.Equal(2L, await db.QuerySingleAsync<long>("SELECT count(*) FROM crm.atividade;"));

            var dados = await db.QuerySingleAsync<(DateTime Data, long Autor, string Motivo, string Titulo, string Descricao)>(
                "SELECT deleted_at, excluida_por, motivo_exclusao, titulo, descricao FROM crm.atividade WHERE public_id = @id;",
                new { id = primeira.PublicId });
            Assert.Equal((1L, "Lançamento duplicado.", titulo, descricao), (dados.Autor, dados.Motivo, dados.Titulo, dados.Descricao));
            var historico = Assert.Single((await admin.GetFromJsonAsync<HistoricoDto[]>($"{baseNegocios}/{negocios[0]}/historico"))!);
            Assert.Equal("atividade_excluida", historico.TipoEvento);
            Assert.Equal("Operadora Teste", historico.NomeUsuario);
            Assert.Equal(dados.Data, historico.OcorridoEm);
            Assert.Contains(titulo, historico.Descricao);
            Assert.Contains(descricao, historico.Descricao);
            Assert.Contains(dados.Motivo, historico.Descricao);

            using var excluidaPeloAdmin = await Excluir(admin, negocios[1], segunda.PublicId, "Revisão administrativa");
            Assert.Equal(HttpStatusCode.NoContent, excluidaPeloAdmin.StatusCode);
            Assert.Empty((await admin.GetFromJsonAsync<AtividadeDto[]>(lista))!);
            var historiaAdmin = Assert.Single((await admin.GetFromJsonAsync<HistoricoDto[]>($"{baseNegocios}/{negocios[1]}/historico"))!);
            Assert.Equal("Admin Teste", historiaAdmin.NomeUsuario);
            Assert.Equal(2L, await db.QuerySingleAsync<long>("SELECT count(*) FROM crm.atividade WHERE deleted_at IS NOT NULL;"));

            var erroRollback = await Assert.ThrowsAsync<PostgresException>(() => migrador.MigrateAsync(anterior));
            Assert.Contains("reversão perderia o registro", erroRollback.MessageText);
            Assert.Equal(2L, await db.QuerySingleAsync<long>("SELECT count(*) FROM crm.atividade WHERE deleted_at IS NOT NULL;"));
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    [EtiquetasPostgresLocalFact]
    public async Task AdministradorPodeCorrigirOrigemComAuditoriaECatalogoAtualizado()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);
        try
        {
            await ExecutarOperacoesAsync(db, new CriarObservacaoCliente().UpOperations);
            await ExecutarOperacoesAsync(db, new AdicionarOcultacaoManualNegocio().UpOperations);
            await db.ExecuteAsync("""
                ALTER TABLE crm.atividade ADD COLUMN deleted_at timestamptz;
                ALTER TABLE crm.negocio ADD COLUMN etiqueta_id bigint;
                ALTER TABLE crm.negocio ALTER COLUMN origem TYPE varchar(150);
                ALTER TABLE crm.negocio_etapa ADD COLUMN nome text;
                ALTER TABLE crm.negocio_historico ADD COLUMN etapa_anterior_id bigint;
                CREATE TABLE crm.etiqueta_negocio (id bigint, public_id uuid, nome text, cor text);
                UPDATE crm.negocio SET origem = ' 82001064 ', updated_at = '2026-12-01T12:00:00Z' WHERE id = 1;
                UPDATE crm.negocio SET origem = '82001064' WHERE id = 2;
                INSERT INTO crm.negocio (id, origem, ativo, deleted_at) VALUES
                    (3, 'Aurora  Saúde', true, NULL), (4, '  aurora saúde  ', true, NULL),
                    (5, 'Origem de negócio oculto', true, NULL), (6, 'Inativa', false, NULL),
                    (7, 'Excluída', true, now()), (8, '   ', true, NULL);
                INSERT INTO crm.importacao_operacao VALUES (1, 2026, 12, 'SUCESSO');
                INSERT INTO crm.importacao_negocio VALUES (5, 1, 2);
                """);
            var primeiro = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio WHERE id = 1;");
            var segundo = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio WHERE id = 2;");
            var rota = $"/api/negocios/{primeiro}/origem";
            const string catalogo = "/api/negocios/origens";
            await ExecutarOperacoesAsync(db, new CriarTiposAtividade().UpOperations);
            await using var app = await IniciarAsync(opcoes.ConnectionString);
            using var usuario = CriarCliente(app, "usuario");
            using var admin = CriarCliente(app, "admin");

            using var proibido = await usuario.PatchAsJsonAsync(rota, new AlterarOrigemCommand("Incorreta"));
            Assert.Equal(HttpStatusCode.Forbidden, proibido.StatusCode);
            using var catalogoProibido = await usuario.GetAsync(catalogo);
            Assert.Equal(HttpStatusCode.Forbidden, catalogoProibido.StatusCode);
            using var inexistente = await admin.PatchAsJsonAsync($"/api/negocios/{Guid.NewGuid()}/origem", new AlterarOrigemCommand("Aurora Saúde"));
            Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
            foreach (var invalida in new string?[] { null, "", " \t\n ", new string('x', 151), "Origem\0inválida" })
            {
                using var rejeitada = await admin.PatchAsJsonAsync(rota, new AlterarOrigemCommand(invalida));
                Assert.Equal(HttpStatusCode.BadRequest, rejeitada.StatusCode);
            }

            Assert.Equal(new[] { "82001064", "Aurora Saúde", "Origem de negócio oculto" },
                await admin.GetFromJsonAsync<string[]>(catalogo));
            using var semMudanca = await admin.PatchAsJsonAsync(rota, new AlterarOrigemCommand("  82001064 "));
            Assert.Equal(HttpStatusCode.NoContent, semMudanca.StatusCode);
            Assert.Equal(" 82001064 ", await db.QuerySingleAsync<string>("SELECT origem FROM crm.negocio WHERE id = 1;"));
            Assert.True(await db.QuerySingleAsync<bool>("SELECT updated_at = '2026-12-01T12:00:00Z' FROM crm.negocio WHERE id = 1;"));
            Assert.Equal(0L, await db.QuerySingleAsync<long>("SELECT count(*) FROM crm.negocio_historico;"));
            Assert.Equal(0L, await db.QuerySingleAsync<long>("SELECT count(*) FROM crm.atividade;"));

            using var corrigida = await admin.PatchAsJsonAsync(rota, new AlterarOrigemCommand("  Aurora Saúde  "));
            Assert.Equal(HttpStatusCode.NoContent, corrigida.StatusCode);
            Assert.Equal("Aurora Saúde", await db.QuerySingleAsync<string>("SELECT origem FROM crm.negocio WHERE id = 1;"));
            Assert.Equal("82001064", await db.QuerySingleAsync<string>("SELECT origem FROM crm.negocio WHERE id = 2;"));
            Assert.Contains("82001064", (await admin.GetFromJsonAsync<string[]>(catalogo))!);
            using var segundaCorrigida = await admin.PatchAsJsonAsync($"/api/negocios/{segundo}/origem",
                new AlterarOrigemCommand("  Cooperativa Horizonte  "));
            Assert.Equal(HttpStatusCode.NoContent, segundaCorrigida.StatusCode);
            Assert.Equal(new[] { "Aurora Saúde", "Cooperativa Horizonte", "Origem de negócio oculto" },
                await admin.GetFromJsonAsync<string[]>(catalogo));

            var item = Assert.Single(await admin.GetFromJsonAsync<HistoricoDto[]>($"/api/negocios/{primeiro}/historico") ?? []);
            Assert.Equal("atividade_registrada", item.TipoEvento);
            Assert.Equal("Admin Teste", item.NomeUsuario);
            Assert.Equal("Estipulante alterado de “82001064” para “Aurora Saúde”.", item.Descricao);
            var atividades = await admin.GetFromJsonAsync<AtividadeDto[]>($"/api/negocios/atividades?negocioIds={primeiro},{segundo}");
            Assert.NotNull(atividades);
            Assert.Empty(atividades);
            Assert.Equal(0L, await db.QuerySingleAsync<long>("SELECT count(*) FROM crm.atividade;"));
            var carteira = await admin.GetFromJsonAsync<NegocioListaDto[]>($"/api/negocios/{primeiro}/carteira-cliente");
            Assert.Equal(0, Assert.Single(carteira!, n => n.PublicId == primeiro).AtividadesCount);
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    [EtiquetasPostgresLocalFact]
    public async Task CarteiraContatosEHistoricoUsamOCicloDeCobranca()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);
        try
        {
            await ExecutarOperacoesAsync(db, new CriarObservacaoCliente().UpOperations);
            await db.ExecuteAsync("""
                ALTER TABLE core.pessoa ADD COLUMN deleted_at timestamptz, ADD COLUMN tipo_pessoa int DEFAULT 1,
                    ADD COLUMN nome_normalizado text, ADD COLUMN documento_principal_limpo text;
                ALTER TABLE core.pessoa_contato ADD COLUMN observacao text, ADD COLUMN valor_normalizado text;
                ALTER TABLE crm.negocio_etapa ADD COLUMN nome text, ADD COLUMN cor_hex text;
                ALTER TABLE crm.atividade ADD COLUMN deleted_at timestamptz;
                CREATE TABLE crm.atividade_tipo (codigo text, nome text, icone text, cor text);
                CREATE TABLE crm.etiqueta_negocio (id bigint, public_id uuid, nome text, cor text);
                ALTER TABLE crm.negocio ADD COLUMN etiqueta_id bigint,
                    ADD COLUMN ocultado_manualmente boolean NOT NULL DEFAULT false,
                    ADD COLUMN ocultado_em timestamptz, ADD COLUMN ocultado_por bigint,
                    ADD COLUMN motivo_ocultacao varchar(500);
                UPDATE crm.negocio SET valor = 80, operador_id = 2 WHERE id = 1;
                INSERT INTO crm.negocio (id, valor) VALUES (3, 70);
                INSERT INTO core.pessoa (id, nome) VALUES (2, 'Outro cliente');
                INSERT INTO cadastro.cliente VALUES (2, gen_random_uuid(), 2);
                INSERT INTO crm.negocio (id, cliente_id, valor) VALUES (4, 2, 900);
                INSERT INTO crm.importacao_operacao VALUES (1, 2026, 11, 'SUCESSO'), (2, 2026, 12, 'SUCESSO');
                INSERT INTO crm.importacao_negocio VALUES (1, 1, NULL), (2, 2, NULL), (3, 2, NULL), (4, 1, NULL), (1, 1, NULL);
                INSERT INTO crm.atividade (negocio_id, titulo, descricao, ocorrido_em, usuario_id) VALUES
                    (1, 'Atividade anterior', 'Descrição completa', '2026-12-03 18:00Z', 1),
                    (2, 'Atividade do ciclo atual', null, '2026-12-04 18:00Z', 1),
                    (4, 'Outro cliente', null, '2026-12-03 18:00Z', 1);
                INSERT INTO crm.atividade (negocio_id, titulo, deleted_at) VALUES (1, 'Excluída', now());
                """);

            await ExecutarOperacoesAsync(db, new CriarFechamentoMesCobranca().UpOperations);
            await using var app = await IniciarAsync(opcoes.ConnectionString);
            using var usuario = CriarCliente(app, "usuario");
            const string rota = "/api/negocios";
            var catalogo = await usuario.GetFromJsonAsync<System.Text.Json.JsonElement>(rota + "/meses-cobranca");
            Assert.Equal("2026-12", catalogo.GetProperty("maisRecente").GetString());
            var atuais = (await usuario.GetFromJsonAsync<NegocioListaDto[]>(rota))!;
            Assert.Equal(2, atuais.Length);
            Assert.Equal(1, atuais.Sum(item => item.AtividadesCount));
            Assert.All(atuais, item => Assert.Equal(1, item.AtividadesMesesAnterioresCount));
            var anteriores = (await usuario.GetFromJsonAsync<NegocioListaDto[]>(rota + "?mesCobranca=2026-11"))!;
            Assert.Equal(2, anteriores.Length);
            Assert.All(anteriores, item => Assert.Equal(0, item.AtividadesMesesAnterioresCount));

            var negocio = atuais[0];
            var historico = (await usuario.GetFromJsonAsync<AtividadeCicloDto[]>(
                $"{rota}/{negocio.PublicId}/atividades-anteriores?mesCobranca=2026-12"))!;
            var anterior = Assert.Single(historico);
            Assert.Equal("2026-11", anterior.MesCobranca);
            Assert.Equal("Admin Teste", anterior.Responsavel);
            Assert.Equal("Operadora Teste", anterior.NomeUsuario);
            Assert.Equal("Descrição completa", anterior.Descricao);
            var ids = string.Join(",", atuais.Select(item => item.PublicId));
            var atividades = (await usuario.GetFromJsonAsync<AtividadeDto[]>(
                $"{rota}/atividades?negocioIds={ids}&mesCobranca=2026-12"))!;
            Assert.Equal("Atividade do ciclo atual", Assert.Single(atividades).Titulo);
            var ficha = (await usuario.GetFromJsonAsync<NegocioListaDto[]>(
                $"{rota}/{negocio.PublicId}/carteira-cliente?mesCobranca=2026-12"))!;
            Assert.Equal(1, ficha.Sum(item => item.AtividadesCount));

            var contatos = (await usuario.GetFromJsonAsync<ContatosPaginadosDto>("/api/contatos"))!;
            var contato = Assert.Single(contatos.Itens, item => item.ClientePublicId == negocio.ClientePublicId);
            Assert.Equal(300m, contato.TotalEmDebito);
            Assert.Equal(3, contato.NegociosEmAberto);
            var detalheCompleto = await usuario.GetFromJsonAsync<ContatoDto>(
                $"/api/contatos/por-cliente/{contato.ClientePublicId}");
            Assert.Equal(300m, detalheCompleto!.ParcelasAbertas!.Sum(parcela => parcela.Valor));
            var listaAnterior = (await usuario.GetFromJsonAsync<ContatosPaginadosDto>("/api/contatos?mesCobranca=2026-11"))!;
            Assert.Equal(80m, Assert.Single(listaAnterior.Itens, item => item.ClientePublicId == contato.ClientePublicId).TotalEmDebito);
            var detalhe = (await usuario.GetFromJsonAsync<ContatoDto>(
                $"/api/contatos/por-cliente/{contato.ClientePublicId}?mesCobranca=2026-11"))!;
            Assert.Equal(80m, detalhe.TotalEmDebito);
            Assert.Equal(1, detalhe.NegociosEmAberto);
            Assert.Equal(80m, Assert.Single(detalhe.ParcelasAbertas!).Valor);

            // Um ID legado compartilhado mantém uma única ficha e suas atividades no vínculo mais recente.
            await db.ExecuteAsync("INSERT INTO crm.importacao_negocio VALUES (1, 2, NULL);");
            var todos = (await usuario.GetFromJsonAsync<NegocioListaDto[]>(rota + "?recorte=todos"))!;
            var compartilhado = Assert.Single(todos, item => item.MesesCobranca.Length == 2);
            Assert.Equal(4, todos.Length);
            Assert.Equal(1, compartilhado.AtividadesCount);
            var carteiraAtual = (await usuario.GetFromJsonAsync<NegocioListaDto[]>(rota + "?mesCobranca=2026-12"))!;
            Assert.Equal(1, Assert.Single(carteiraAtual, item => item.PublicId == compartilhado.PublicId).AtividadesCount);
            Assert.All(carteiraAtual.Where(item => item.ClientePublicId == compartilhado.ClientePublicId),
                item => Assert.Equal(0, item.AtividadesMesesAnterioresCount));
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    [Fact]
    public async Task ObservacaoClienteUsaAcessoCrmEValidaTextoSemExigirAdmin()
    {
        await using var app = await IniciarAsync("Host=localhost;Database=crm_teste");
        using var anonimo = app.GetTestClient();
        using var semAcesso = CriarCliente(app, "sem-acesso");
        using var usuario = CriarCliente(app, "usuario");
        var rota = $"/api/contatos/{Guid.NewGuid()}/observacao";
        var longa = new AtualizarObservacaoClienteRequest(new string('a', 2001));
        using var naoAutenticado = await anonimo.PutAsJsonAsync(rota, longa);
        Assert.Equal(HttpStatusCode.Unauthorized, naoAutenticado.StatusCode);
        using var proibido = await semAcesso.PutAsJsonAsync(rota, longa);
        Assert.Equal(HttpStatusCode.Forbidden, proibido.StatusCode);
        using var invalida = await usuario.PutAsJsonAsync(rota, longa);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalida.StatusCode);
    }

    [EtiquetasPostgresLocalFact]
    public async Task ObservacaoClienteECompartilhadaPorCompetenciasAtuaisEFuturasESemReplicarNotas()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);
        try
        {
            const string migration = "20261223120000_CriarObservacaoCliente";
            var contextoOpcoes = new DbContextOptionsBuilder<CrmDbContext>()
                .UseNpgsql(opcoes.ConnectionString, pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm")).Options;
            await using var contexto = new CrmDbContext(contextoOpcoes);
            Assert.Contains(migration, contexto.Database.GetMigrations());
            var anteriores = contexto.Database.GetMigrations().TakeWhile(id => id != migration).ToArray();
            await db.ExecuteAsync("""
                CREATE TABLE crm.__efmigrationshistory ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
                INSERT INTO crm.__efmigrationshistory
                SELECT id, '10.0.12' FROM unnest(@anteriores::text[]) AS anterior(id);
                """, new { anteriores });
            await contexto.Database.MigrateAsync(migration);
            Assert.Contains(migration, await contexto.Database.GetAppliedMigrationsAsync());

            await db.ExecuteAsync("""
                ALTER TABLE core.pessoa ADD COLUMN deleted_at timestamptz, ADD COLUMN tipo_pessoa int DEFAULT 1,
                    ADD COLUMN nome_normalizado text, ADD COLUMN documento_principal_limpo text;
                ALTER TABLE core.pessoa_contato ADD COLUMN observacao text, ADD COLUMN valor_normalizado text;
                ALTER TABLE crm.negocio_etapa ADD COLUMN nome text, ADD COLUMN cor_hex text;
                ALTER TABLE crm.atividade ADD COLUMN deleted_at timestamptz;
                CREATE TABLE crm.etiqueta_negocio (id bigint, public_id uuid, nome text, cor text);
                ALTER TABLE crm.negocio ADD COLUMN etiqueta_id bigint,
                    ADD COLUMN ocultado_manualmente boolean NOT NULL DEFAULT false,
                    ADD COLUMN ocultado_em timestamptz, ADD COLUMN ocultado_por bigint,
                    ADD COLUMN motivo_ocultacao varchar(500);
                UPDATE crm.negocio SET notas = 'Nota da primeira parcela' WHERE id = 1;
                UPDATE crm.negocio SET notas = 'Nota da segunda parcela' WHERE id = 2;
                INSERT INTO core.pessoa (id, nome) VALUES (2, 'Outro cliente fictício');
                INSERT INTO cadastro.cliente VALUES (2, gen_random_uuid(), 2);
                """);

            await using var app = await IniciarAsync(opcoes.ConnectionString);
            using var usuario = CriarCliente(app, "usuario");
            using var admin = CriarCliente(app, "admin");
            var cliente = await db.QuerySingleAsync<Guid>("SELECT public_id FROM cadastro.cliente WHERE id = 1;");
            var negocioIds = (await db.QueryAsync<Guid>("SELECT public_id FROM crm.negocio ORDER BY id;")).ToArray();
            var rota = $"/api/contatos/{cliente}/observacao";
            using var inexistente = await usuario.PutAsJsonAsync($"/api/contatos/{Guid.NewGuid()}/observacao",
                new AtualizarObservacaoClienteRequest("Texto fictício"));
            Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);

            const string texto = "Só atende após 18h.\nLigar na sexta-feira.";
            using var criada = await usuario.PutAsJsonAsync(rota, new AtualizarObservacaoClienteRequest($"  {texto}  "));
            criada.EnsureSuccessStatusCode();
            var detalhe = (await usuario.GetFromJsonAsync<ContatoDto>($"/api/contatos/por-cliente/{cliente}"))!;
            Assert.Equal(texto, detalhe.ObservacaoCliente?.Texto);
            Assert.Equal("Operadora Teste", detalhe.ObservacaoCliente?.AtualizadoPor);
            Assert.NotEqual(default, detalhe.ObservacaoCliente!.AtualizadoEm);
            var lista = (await usuario.GetFromJsonAsync<ContatosPaginadosDto>("/api/contatos"))!;
            Assert.Equal(texto, Assert.Single(lista.Itens, item => item.ClientePublicId == cliente).ObservacaoCliente?.Texto);
            Assert.Null(Assert.Single(lista.Itens, item => item.ClientePublicId != cliente).ObservacaoCliente);

            async Task<NegocioListaDto> Abrir(Guid id)
            {
                var carteira = (await usuario.GetFromJsonAsync<NegocioListaDto[]>($"/api/negocios/{id}/carteira-cliente"))!;
                Assert.All(carteira.Where(item => item.PublicId != id), item => Assert.Null(item.ObservacaoCliente));
                return Assert.Single(carteira, item => item.PublicId == id);
            }

            Assert.Equal(texto, (await Abrir(negocioIds[0])).ObservacaoCliente?.Texto);
            Assert.Equal(texto, (await Abrir(negocioIds[1])).ObservacaoCliente?.Texto);
            var futuro = await db.QuerySingleAsync<Guid>("""
                INSERT INTO crm.negocio (id, competencia_mes, competencia_ano) VALUES (3, 1, 2027) RETURNING public_id;
                """);
            Assert.Equal(texto, (await Abrir(futuro)).ObservacaoCliente?.Texto);

            using var atualizada = await admin.PutAsJsonAsync(rota, new AtualizarObservacaoClienteRequest("Preferir mensagem."));
            atualizada.EnsureSuccessStatusCode();
            var novaObservacao = (await Abrir(negocioIds[1])).ObservacaoCliente!;
            Assert.Equal("Preferir mensagem.", novaObservacao.Texto);
            Assert.Equal("Admin Teste", novaObservacao.AtualizadoPor);
            Assert.True(novaObservacao.AtualizadoEm >= detalhe.ObservacaoCliente.AtualizadoEm);
            Assert.Equal(1L, await db.ExecuteScalarAsync<long>("SELECT count(*) FROM crm.cliente_observacao;"));

            using var limpa = await usuario.PutAsJsonAsync(rota, new AtualizarObservacaoClienteRequest(" \t "));
            limpa.EnsureSuccessStatusCode();
            var listaAposLimpeza = (await usuario.GetFromJsonAsync<ContatosPaginadosDto>("/api/contatos"))!;
            Assert.Null(Assert.Single(listaAposLimpeza.Itens, item => item.ClientePublicId == cliente).ObservacaoCliente);
            Assert.Null((await usuario.GetFromJsonAsync<ContatoDto>($"/api/contatos/por-cliente/{cliente}"))!.ObservacaoCliente);
            Assert.Null((await Abrir(futuro)).ObservacaoCliente);
            Assert.Null((await Abrir(futuro)).Notas);
            Assert.Equal("Nota da primeira parcela", (await Abrir(negocioIds[0])).Notas);
            Assert.Equal("Nota da segunda parcela", (await Abrir(negocioIds[1])).Notas);
            Assert.Equal(0L, await db.ExecuteScalarAsync<long>("SELECT count(*) FROM crm.cliente_observacao;"));
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    [Theory]
    [InlineData("ocultar")]
    [InlineData("reexibir")]
    public async Task OcultacaoManualExigeAdministrador(string acao)
    {
        await using var app = await IniciarAsync("Host=localhost;Database=crm_teste");
        using var usuario = CriarCliente(app, "usuario");
        var rota = $"/api/negocios/{Guid.NewGuid()}/{acao}";
        using var resposta = await usuario.PatchAsJsonAsync(rota, new OcultarNegocioCommand());
        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Theory]
    [InlineData(501)]
    [InlineData(0)]
    public async Task OcultacaoManualRejeitaMotivoInvalido(int tamanho)
    {
        await using var app = await IniciarAsync("Host=localhost;Database=crm_teste");
        using var admin = CriarCliente(app, "admin");
        var motivo = tamanho == 0 ? "Motivo\0inválido" : new string('x', tamanho);
        using var resposta = await admin.PatchAsJsonAsync($"/api/negocios/{Guid.NewGuid()}/ocultar",
            new OcultarNegocioCommand(Motivo: motivo));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }

    [Theory]
    [InlineData(HostHomologacao, "admin", HttpStatusCode.BadRequest)]
    [InlineData(HostProducao, "admin", HttpStatusCode.NotFound)]
    [InlineData("outro.example.test", "admin", HttpStatusCode.NotFound)]
    [InlineData(HostHomologacao, "usuario", HttpStatusCode.Forbidden)]
    [InlineData(HostHomologacao, null, HttpStatusCode.Unauthorized)]
    public async Task SimulacaoSisnetsulExigeHostDeHomologacaoEAdministradorEmProduction(
        string host, string? perfil, HttpStatusCode esperado)
    {
        await using var app = await IniciarAsync("Host=localhost;Database=crm_teste");
        using var client = perfil is null ? app.GetTestClient() : CriarCliente(app, perfil);
        client.DefaultRequestHeaders.Host = host;
        client.DefaultRequestHeaders.Add("X-Forwarded-Host", HostHomologacao);
        // O tipo de evento inválido prova que host e autorização passaram sem acessar um banco.
        using var resposta = await client.PostAsJsonAsync(SimulacaoSisnetsul,
            new SimularEventoSisnetsul("invalido", "51984740807", "551140002908", "Agente Teste", "Cobrança", "teste-1"));
        Assert.Equal(esperado, resposta.StatusCode);
        if (esperado == HttpStatusCode.BadRequest)
            Assert.Contains("Dados inválidos para simular um evento da Sisnetsul.", await resposta.Content.ReadAsStringAsync());
    }

    [EtiquetasPostgresLocalFact]
    public async Task WebhookSisnetsulProcessaCadaEntregaUmaVezEControlaAlertasPorOperador()
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);
        try
        {
            await db.ExecuteAsync("""
                ALTER TABLE core.pessoa_contato ADD COLUMN valor_normalizado text;
                INSERT INTO core.pessoa_contato VALUES (1, 1, 'CELULAR', true, true, '(51) 8474-0807', '5184740807');
                CREATE TABLE crm.sisnetsul_operador (operador_id bigint, agente_nome text);
                INSERT INTO crm.sisnetsul_operador VALUES (1, 'Agente Teste');
                CREATE TABLE crm.whatsapp_disparo (id bigint, criado_em timestamptz);
                CREATE TABLE crm.whatsapp_disparo_destinatario (disparo_id bigint, numero text, status text);
                INSERT INTO crm.whatsapp_disparo VALUES (1, '2026-12-17 17:00+00'), (2, '2026-12-17 17:10+00');
                INSERT INTO crm.whatsapp_disparo_destinatario VALUES
                    (1, '555184740807', 'aceito_fornecedor'), (2, '5551984740807', 'rejeitado');
                """);

            var contextoOpcoes = new DbContextOptionsBuilder<CrmDbContext>()
                .UseNpgsql(opcoes.ConnectionString, pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm")).Options;
            await using var contexto = new CrmDbContext(contextoOpcoes);
            const string anterior = "20261217090000_RepararEstruturaSisnetsul";
            var sql = contexto.GetService<IMigrator>().GenerateScript(anterior, "20261217160000_ProcessarWebhookSisnetsul");
            await db.ExecuteAsync("""
                CREATE TABLE crm.__efmigrationshistory ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
                """);
            await db.ExecuteAsync(sql);
            await ExecutarOperacoesAsync(db, new AdicionarOcultacaoManualNegocio().UpOperations);
            await db.ExecuteAsync(contexto.GetService<IMigrator>().GenerateScript(
                "20261222130000_VincularAtividadesLigacaoVoip", "20261222140000_RegistrarRespostaWhatsApp"));

            var config = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = opcoes.ConnectionString }).Build();
            var processador = new SisnetsulProcessadorWebhook(config, NullLogger<SisnetsulProcessadorWebhook>.Instance);
            var alertas = new SisnetsulAlertas(config);
            var ct = CancellationToken.None;
            const string eventoAtendimento = """
                {"id":"atendimento-1","data":"2026-12-17T17:40:26Z","evento":"atendimento","dados":
                    {"fila":"Cobrança","canal":"551140002908","agente":"agente TESTE","numero":"5551984740807","protocolo":"73535"}}
                """;
            var original = await Gravar(eventoAtendimento);
            var repetido = await Gravar(eventoAtendimento);
            var teste = await Gravar("""{"teste":true}""");
            var externo = await Gravar(eventoAtendimento.Replace("atendimento-1", "externo").Replace("5551984740807", "5511984740807"));
            var encerramento = await Gravar(eventoAtendimento.Replace("\"evento\":\"atendimento\"", "\"evento\":\"encerramento\""));
            Assert.Equal(5, (await processador.ListarPendentesAsync(0, ct)).Length);
            await Task.WhenAll(processador.ProcessarAsync(original, ct), processador.ProcessarAsync(repetido, ct));
            foreach (var id in new[] { original, teste, externo, encerramento })
                await processador.ProcessarAsync(id, ct);
            Assert.Empty(await processador.ListarPendentesAsync(0, ct));
            Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT count(*)::int FROM crm.negocio_historico WHERE tipo_evento = 'whatsapp_resposta';"));
            Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT count(*)::int FROM crm.negocio_historico WHERE tipo_evento = 'whatsapp_encerramento';"));
            var descricao = await db.QueryFirstAsync<string>("SELECT descricao FROM crm.negocio_historico WHERE tipo_evento = 'whatsapp_resposta';");
            Assert.Contains("Protocolo: 73535", descricao);
            Assert.Contains("resposta ao disparo de 17/12 14:00", descricao);
            var item = Assert.Single(await alertas.ListarAsync(1, false, false, ct));
            Assert.Empty(await alertas.ListarAsync(3, false, false, ct));
            Assert.Single(await alertas.ListarAsync(2, true, false, ct));
            Assert.Equal(2, (await alertas.ListarAsync(3, false, true, ct)).Count);

            await alertas.MarcarVistoAsync(item.Id, 3, ct);
            await alertas.MarcarVistoAsync(item.Id, 2, ct);
            Assert.Empty(await alertas.ListarAsync(2, true, false, ct));
            Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT count(*)::int FROM crm.whatsapp_resposta_alerta WHERE visto_em IS NOT NULL AND visto_por = 3;"));
            await processador.ProcessarAsync(await Gravar(eventoAtendimento.Replace("atendimento-1", "atendimento-2")), ct);
            Assert.Single(await alertas.ListarAsync(1, false, false, ct));

            const string canal = "551140002908";
            var horaEnvio = new DateTime(2026, 12, 17, 17, 45, 0, DateTimeKind.Utc);
            await using (var transacao = await db.BeginTransactionAsync(ct))
            {
                await SisnetsulAlertas.RegistrarEnviosAsync(db, transacao, canal, ["5184740807"], horaEnvio, ct);
                await transacao.CommitAsync(ct);
            }
            Assert.Empty(await alertas.ListarAsync(1, false, false, ct));
            Assert.Empty(await alertas.ListarAsync(1, false, true, ct));

            await processador.ProcessarAsync(await Gravar(eventoAtendimento.Replace("atendimento-1", "atrasado")), ct);
            Assert.Empty(await alertas.ListarAsync(1, false, true, ct));

            await ProcessarAtendimento("atendimento-3", "17:50:26");
            await ProcessarMensagem("entrada", "17:51:00", "false", canal);
            await ProcessarMensagem("canal-diferente", "17:51:00", "true", "551140002909");
            await ProcessarMensagem("saida-antiga", "17:49:00", "true", canal);
            await ProcessarMensagem("saida-futura", "17:59:00", "true", canal, recebidoEm: "17:51:00");
            Assert.Single(await alertas.ListarAsync(1, false, false, ct));
            Assert.Equal(2, (await alertas.ListarAsync(1, false, true, ct)).Count);

            await ProcessarMensagem("saida", "17:52:00", "true", canal);
            Assert.Empty(await alertas.ListarAsync(1, false, false, ct));
            Assert.Empty(await alertas.ListarAsync(1, false, true, ct));
            await ProcessarAtendimento("atendimento-4", "17:53:00");
            await ProcessarMensagem("saida", "17:52:00", "true", canal);
            Assert.Single(await alertas.ListarAsync(1, false, false, ct));
            Assert.Equal(2, (await alertas.ListarAsync(1, false, true, ct)).Count);

            await using var app = await IniciarAsync(opcoes.ConnectionString);
            using var admin = CriarCliente(app, "admin");
            admin.DefaultRequestHeaders.Host = HostHomologacao;
            using var simulada = await admin.PostAsJsonAsync(SimulacaoSisnetsul,
                new SimularEventoSisnetsul("atendimento", "51984740807", "551140002908", "Agente Teste", "Cobrança", "teste-1"));
            Assert.Equal(HttpStatusCode.OK, simulada.StatusCode);
            Assert.Equal(2, (await alertas.ListarAsync(1, false, false, ct)).Count);

            await db.ExecuteAsync("""
                INSERT INTO crm.importacao_operacao VALUES (1, 2026, 12, 'SUCESSO'), (2, 2027, 1, 'SUCESSO');
                INSERT INTO crm.importacao_negocio VALUES (1, 1, NULL), (2, 2, NULL);
                """);
            const string alertasAnteriores = """
                SELECT count(*) FROM crm.whatsapp_resposta_alerta
                WHERE negocio_id = 1 AND visto_em IS NULL AND respondido_em IS NULL;
                """;
            var pendentesAnteriores = await db.QuerySingleAsync<long>(alertasAnteriores);
            Assert.True(pendentesAnteriores > 0);
            var historicoAnterior = await db.QuerySingleAsync<long>(
                "SELECT count(*) FROM crm.negocio_historico WHERE negocio_id = 1;");
            await ProcessarAtendimento("atendimento-janeiro", "17:55:26");

            var negocioJaneiro = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio WHERE id = 2;");
            var alertasAtuais = await alertas.ListarAsync(1, false, true, ct);
            Assert.NotEmpty(alertasAtuais);
            Assert.All(alertasAtuais, alerta => Assert.Equal(negocioJaneiro, alerta.NegocioId));
            var horaAtendimentoAtual = new DateTime(2026, 12, 17, 17, 55, 26, DateTimeKind.Utc);
            foreach (var alerta in alertasAtuais.Where(alerta => alerta.OcorridoEm != horaAtendimentoAtual))
                await alertas.MarcarVistoAsync(alerta.Id, 1, ct);
            Assert.Single(await alertas.ListarAsync(1, false, true, ct));
            await ProcessarMensagem("saida-janeiro", "17:57:00", "true", canal);
            Assert.Empty(await alertas.ListarAsync(1, false, true, ct));
            Assert.Equal(pendentesAnteriores, await db.QuerySingleAsync<long>(alertasAnteriores));
            Assert.Equal(historicoAnterior, await db.QuerySingleAsync<long>(
                "SELECT count(*) FROM crm.negocio_historico WHERE negocio_id = 1;"));

            async Task ProcessarAtendimento(string id, string hora) =>
                await processador.ProcessarAsync(await Gravar(eventoAtendimento.Replace("atendimento-1", id)
                    .Replace("17:40:26", hora)), ct);

            async Task ProcessarMensagem(string id, string hora, string fromMe, string canalMensagem, string recebidoEm = "18:00:00") =>
                await processador.ProcessarAsync(await Gravar($$"""
                    {"id":"{{id}}","data":"2026-12-17T{{hora}}Z","evento":"mensagem","dados":
                      {"numero":"555184740807","canal":"{{canalMensagem}}","fromMe":{{fromMe}}} }
                    """, recebidoEm), ct);

            Task<long> Gravar(string payload, string recebidoEm = "18:00:00") => db.QuerySingleAsync<long>("""
                INSERT INTO crm.sisnetsul_webhook_evento (payload, recebido_em)
                VALUES (CAST(@payload AS jsonb), CAST(@recebidoEm AS timestamptz)) RETURNING id;
                """, new { payload, recebidoEm = $"2026-12-17T{recebidoEm}Z" });
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    private static async Task ComBancoImportacaoAsync(Func<NpgsqlConnection, IConfiguration, Task> executar)
    {
        var socket = Environment.GetEnvironmentVariable(VariavelSocket)!;
        Assert.StartsWith("/tmp/crm-etiquetas-pg.", socket);
        Assert.True(File.Exists(Path.Combine(socket, $".s.PGSQL.{Porta}")));
        var opcoes = new NpgsqlConnectionStringBuilder
        {
            Host = socket, Port = Porta, Database = "etiquetas_negocio_test", Username = Environment.UserName,
        };
        await using var db = new NpgsqlConnection(opcoes.ConnectionString);
        await db.OpenAsync();
        await db.ExecuteAsync(SchemaInicialSql);
        try
        {
            await ExecutarOperacoesAsync(db, new CriarObservacaoCliente().UpOperations);
            await ExecutarOperacoesAsync(db, new AdicionarOcultacaoManualNegocio().UpOperations);
            await db.ExecuteAsync("""
                DELETE FROM crm.negocio;
                ALTER TABLE crm.negocio ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY;
                ALTER TABLE crm.negocio ADD COLUMN competencia_int integer, ADD COLUMN etiqueta_id bigint;
                CREATE TABLE crm.etiqueta_negocio (id bigint, public_id uuid, nome text, cor text);
                ALTER TABLE crm.negocio_etapa ADD COLUMN ativo boolean NOT NULL DEFAULT true,
                    ADD COLUMN nome text DEFAULT 'Nova Posição', ADD COLUMN public_id uuid DEFAULT gen_random_uuid();
                INSERT INTO crm.negocio_etapa (id, classificacao, codigo, nome)
                    VALUES (2, 'fechada_positiva', 'pago', 'Pago');
                ALTER TABLE crm.negocio_historico ADD COLUMN etapa_anterior_id bigint;
                ALTER TABLE seguranca.usuario ADD COLUMN username text, ADD COLUMN ativo boolean NOT NULL DEFAULT true;
                ALTER TABLE core.pessoa ADD COLUMN documento_principal_limpo text, ADD COLUMN deleted_at timestamptz;
                UPDATE core.pessoa SET documento_principal = '52998224725' WHERE id = 1;
                ALTER TABLE crm.atividade ADD COLUMN deleted_at timestamptz, ADD COLUMN voip_chamada_id uuid;
                CREATE UNIQUE INDEX ON crm.atividade (voip_chamada_id, negocio_id) WHERE voip_chamada_id IS NOT NULL;
                ALTER TABLE crm.importacao_negocio ADD COLUMN aba text NOT NULL, ADD COLUMN linha int NOT NULL,
                    ADD PRIMARY KEY (importacao_operacao_id, negocio_id);
                DROP TABLE crm.importacao_operacao;
                CREATE TABLE crm.importacao_operacao (
                    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, tipo_operacao text NOT NULL DEFAULT 'IMPORTACAO',
                    ano_cobranca int, mes_cobranca int, competencia_legado_mes int, competencia_legado_ano int,
                    resultado text, nome_arquivo text, usuario_id bigint, usuario_nome text, quantidade_registros int,
                    quantidade_inseridos int, quantidade_vinculados int, quantidade_excluidos int, valor_total numeric,
                    mensagem text, dados_adicionais jsonb,
                    CONSTRAINT chk_importacao_operacao_tipo CHECK (tipo_operacao IN ('IMPORTACAO', 'EXCLUSAO_COMPETENCIA')),
                    CONSTRAINT chk_importacao_operacao_periodo CHECK (tipo_operacao = 'IMPORTACAO')
                );
                CREATE TABLE crm.importacao_pendencia_lote (
                    ano_cobranca int, mes_cobranca int, status text, operacao_resolucao_id bigint,
                    encerrado_por_usuario_id bigint, encerrado_em timestamptz
                );
                """);
            const string migrationFechamento = "20261229160000_CriarFechamentoMesCobranca";
            var contextoOpcoes = new DbContextOptionsBuilder<CrmDbContext>()
                .UseNpgsql(opcoes.ConnectionString, pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm"))
                .Options;
            await using var contexto = new CrmDbContext(contextoOpcoes);
            var migrationsAnteriores = contexto.Database.GetMigrations().TakeWhile(id => id != migrationFechamento).ToArray();
            await db.ExecuteAsync("""
                CREATE TABLE crm.__efmigrationshistory ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
                INSERT INTO crm.__efmigrationshistory
                SELECT id, '10.0.12' FROM unnest(@migrationsAnteriores::text[]) AS anterior(id);
                """, new { migrationsAnteriores });
            Assert.Contains(migrationFechamento, await contexto.Database.GetPendingMigrationsAsync());
            await contexto.Database.MigrateAsync(migrationFechamento);
            Assert.Contains(migrationFechamento, await contexto.Database.GetAppliedMigrationsAsync());
            const string migrationManual = "20261230120000_PermitirVinculoCobrancaManual";
            await contexto.Database.MigrateAsync(migrationManual);
            Assert.Contains(migrationManual, await contexto.Database.GetAppliedMigrationsAsync());
            var config = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = opcoes.ConnectionString }).Build();
            await executar(db, config);
        }
        finally
        {
            await db.ExecuteAsync("DROP SCHEMA crm, core, cadastro, seguranca CASCADE;");
        }
    }

    [EtiquetasPostgresLocalFact]
    public Task CadastroManualVinculaAoMesImportadoEPreservaVinculoNaLimpeza() =>
        ComBancoImportacaoAsync(async (db, config) =>
        {
            var comando = new NegocioComando(config, NullLogger<NegocioComando>.Instance);
            var consulta = new NegociosConsulta(config);
            var operacoes = new ImportacaoOperacoesServico(config);
            var importacoes = new ImportacaoNegociosServico(config);
            var cliente = await db.QuerySingleAsync<Guid>("SELECT public_id FROM cadastro.cliente WHERE id = 1");
            var etapa = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio_etapa WHERE id = 1");
            var pedido = new CriarNegocioCommand(cliente, 80m, "REF-01", new DateTime(2026, 12, 20),
                12, 2026, "Carteira", etapa, null, null);

            var semMes = await comando.CriarAsync(pedido, 1);
            Assert.Empty(Assert.Single(await consulta.ListarNegociosAsync(), n => n.PublicId == semMes.PublicId).MesesCobranca);

            await db.ExecuteAsync("""
                INSERT INTO crm.negocio (cliente_id, origem, valor, competencia_mes, competencia_ano)
                VALUES (1, 'Carteira', 150, 12, 2026), (1, 'Carteira', 30, 11, 2026);
                INSERT INTO crm.importacao_operacao (ano_cobranca, mes_cobranca, resultado)
                VALUES (2026, 12, 'SUCESSO'), (2026, 11, 'SUCESSO');
                INSERT INTO crm.importacao_negocio (importacao_operacao_id, negocio_id, aba, linha)
                SELECT 1, id, 'Planilha', 1 FROM crm.negocio WHERE valor = 150
                UNION ALL
                SELECT 2, id, 'Planilha', 1 FROM crm.negocio WHERE valor = 30;
                INSERT INTO crm.fechamento_mes_cobranca (periodo, fechado_por_usuario_id, fechado_por_nome, importacao_operacao_id)
                VALUES (202611, 1, 'Teste', 1);
                """);
            await Assert.ThrowsAsync<ArgumentException>(() => comando.CriarAsync(pedido with { MesCobranca = "2027-01" }, 1));
            var novo = await comando.CriarAsync(pedido with { MesCobranca = "2026-12", CompetenciaMes = 10 }, 1);
            Assert.Equal(12, novo.CompetenciaMes);
            var anterior = await comando.CriarAsync(pedido with { MesCobranca = "2026-11" }, 1);
            Assert.Equal(11, anterior.CompetenciaMes);
            Assert.Contains(await consulta.ListarNegociosAsync(new DateOnly(2026, 11, 1)), n => n.PublicId == anterior.PublicId);
            var lista = await consulta.ListarNegociosAsync(new DateOnly(2026, 12, 1));
            Assert.Equal(new[] { "2026-12" }, Assert.Single(lista, n => n.PublicId == novo.PublicId).MesesCobranca);
            Assert.Equal(230m, (await operacoes.ConsultarMesCobrancaAsync(2026, 12)).ValorTotal);

            var linha = new ImportacaoLinhaOriginal("Carteira", "REF-02", "Cliente fictício", "52998224725",
                "12/2026", "", "", "50", "", "");
            var bytes = PlanilhaPendenciasXlsx.Gerar([new ImportacaoPendenciaLinha(linha, "")]);
            using var arquivoAnalise = new MemoryStream(bytes);
            const string clientes = """["1"]""";
            var analise = await importacoes.AnalisarAsync(arquivoAnalise, "carteira.xlsx", 12, 2026, "limpar", [1],
                clientes, null, null, null, true, default);
            Assert.Equal(1, analise.VinculosEncerrados);
            Assert.Equal(150m, analise.AlertaLimpeza!.ValorTotal);
            using var arquivoImportacao = new MemoryStream(bytes);
            await importacoes.ImportarAsync(arquivoImportacao, "carteira.xlsx", 12, 2026, "limpar", [1], clientes, analise.Revisao,
                """{"CARTEIRA":"2026-12-31"}""", null, null, null, true, 1, "Teste", default, revisaoLimpezaAceita: analise.Revisao);

            lista = await consulta.ListarNegociosAsync(new DateOnly(2026, 12, 1));
            Assert.Contains(lista, n => n.PublicId == novo.PublicId && !n.Oculto);
            Assert.Equal(130m, (await operacoes.ConsultarMesCobrancaAsync(2026, 12)).ValorTotal);
            Assert.Equal(1L, await db.QuerySingleAsync<long>("""
                SELECT COUNT(*) FROM crm.importacao_operacao o
                JOIN crm.importacao_negocio i ON i.importacao_operacao_id = o.id
                JOIN crm.negocio n ON n.id = i.negocio_id
                WHERE n.public_id = @PublicId AND o.tipo_operacao = 'CADASTRO_MANUAL' AND i.encerrado_por_operacao_id IS NULL;
                """, new { novo.PublicId }));

            // Mesmo uma operação manual fora do catálogo não pode avançar o ciclo da importação.
            await db.ExecuteAsync("UPDATE crm.importacao_operacao SET ano_cobranca = 2028 WHERE tipo_operacao = 'CADASTRO_MANUAL';");
            Assert.Equal(new[] { "2026-12", "2026-11" }, await consulta.ListarMesesCobrancaAsync());
            using var arquivoVirada = new MemoryStream(bytes);
            var virada = await importacoes.AnalisarAsync(arquivoVirada, "carteira.xlsx", 1, 2027, "adicionar", [1],
                clientes, null, null, null, true, default);
            Assert.Equal("2026-12", virada.MesAFechar);
        });

    [EtiquetasPostgresLocalFact]
    public Task BackfillVinculaSomenteCadastrosManuaisVisiveisAoMesDaCompetencia() =>
        ComBancoImportacaoAsync(async (db, config) =>
        {
            await db.ExecuteAsync("""
                INSERT INTO crm.importacao_operacao (ano_cobranca, mes_cobranca, resultado)
                VALUES (2026, 12, 'SUCESSO'), (2027, 1, 'SUCESSO');

                INSERT INTO crm.negocio (referencia, origem, valor, competencia_mes, competencia_ano)
                VALUES ('manual-dezembro', 'Origem personalizada', 120, 12, 2026),
                       ('manual-janeiro', 'Manual', 60, 1, 2027),
                       ('manual-sem-mes-importado', 'Manual', 70, 11, 2026),
                       ('oculto-manual', 'Manual', 80, 12, 2026),
                       ('excluido', 'Manual', 90, 12, 2026),
                       ('inativo', 'Manual', 100, 12, 2026),
                       ('vinculo-encerrado', 'Manual', 110, 12, 2026),
                       ('com-importacao-no-historico', 'Manual', 130, 12, 2026),
                       ('sem-historico-de-criacao', 'Manual', 140, 12, 2026),
                       ('importado-dezembro', 'Carteira', 150, 12, 2026),
                       ('importado-janeiro', 'Carteira', 200, 1, 2027);
                UPDATE crm.negocio SET ocultado_manualmente = true, ocultado_em = now(), ocultado_por = 1
                WHERE referencia = 'oculto-manual';
                UPDATE crm.negocio SET deleted_at = now() WHERE referencia = 'excluido';
                UPDATE crm.negocio SET ativo = false WHERE referencia = 'inativo';

                INSERT INTO crm.negocio_historico (negocio_id, tipo_evento)
                SELECT id, CASE WHEN referencia LIKE 'importado-%' THEN 'importado' ELSE 'criado' END
                FROM crm.negocio
                WHERE referencia <> 'sem-historico-de-criacao';
                INSERT INTO crm.negocio_historico (negocio_id, tipo_evento)
                SELECT id, 'importado' FROM crm.negocio WHERE referencia = 'com-importacao-no-historico';

                INSERT INTO crm.importacao_negocio (importacao_operacao_id, negocio_id, aba, linha, encerrado_por_operacao_id)
                SELECT CASE WHEN referencia = 'importado-janeiro' THEN 2 ELSE 1 END, id, 'Planilha', 1,
                       CASE WHEN referencia = 'vinculo-encerrado' THEN 2 END
                FROM crm.negocio WHERE referencia IN ('importado-dezembro', 'importado-janeiro', 'vinculo-encerrado');
                """);

            var consulta = new NegociosConsulta(config);
            var dezembro = new DateOnly(2026, 12, 1);
            Assert.Equal("importado-dezembro", Assert.Single(await consulta.ListarNegociosAsync(dezembro)).Referencia);

            var contextoOpcoes = new DbContextOptionsBuilder<CrmDbContext>()
                .UseNpgsql(db.ConnectionString, pg => pg.MigrationsHistoryTable("__efmigrationshistory", "crm"))
                .Options;
            await using var contexto = new CrmDbContext(contextoOpcoes);
            const string migration = "20261230123000_VincularCadastrosManuaisLegados";
            await contexto.Database.MigrateAsync(migration);
            Assert.Contains(migration, await contexto.Database.GetAppliedMigrationsAsync());
            await ExecutarOperacoesAsync(db, new VincularCadastrosManuaisLegados().UpOperations);

            var carteiraDezembro = await consulta.ListarNegociosAsync(dezembro);
            Assert.Equal(new[] { "importado-dezembro", "manual-dezembro" }, carteiraDezembro.Select(n => n.Referencia).Order());
            Assert.Equal(270m, carteiraDezembro.Sum(n => n.Valor));
            var carteiraAtual = await consulta.ListarNegociosAsync();
            Assert.Equal(new[] { "importado-janeiro", "manual-janeiro" }, carteiraAtual.Select(n => n.Referencia).Order());
            Assert.Equal(2L, await db.QuerySingleAsync<long>("SELECT COUNT(*) FROM crm.importacao_operacao WHERE tipo_operacao = 'CADASTRO_MANUAL';"));
            Assert.Equal(5L, await db.QuerySingleAsync<long>("SELECT COUNT(*) FROM crm.importacao_negocio;"));
            Assert.Equal(new[] { "oculto-manual", "vinculo-encerrado" },
                (await consulta.ListarNegociosAsync(recorte: "ocultos")).Select(n => n.Referencia).Order());
            Assert.Contains(await consulta.ListarNegociosAsync(recorte: "sem-mes"), n => n.Referencia == "manual-sem-mes-importado");

            await contexto.Database.MigrateAsync("20261230120000_PermitirVinculoCobrancaManual");
            Assert.Equal(3L, await db.QuerySingleAsync<long>("SELECT COUNT(*) FROM crm.importacao_negocio;"));
        });

    [EtiquetasPostgresLocalFact]
    public Task DesempenhoPorUsuarioEResumoUsamOMesDeCobranca() =>
        ComBancoImportacaoAsync(async (db, config) =>
        {
            await db.ExecuteAsync("""
                INSERT INTO crm.negocio (valor, operador_id, etapa_id, updated_at)
                VALUES (100, 1, 1, NULL), (80, 1, 2, '2027-01-01'),
                       (200, 2, 1, NULL), (150, 2, 2, '2026-11-01'),
                       (900, 1, 2, NULL), (700, 1, 1, NULL);
                UPDATE crm.negocio SET ocultado_manualmente = true, ocultado_em = now(), ocultado_por = 2
                WHERE id = 5;
                INSERT INTO crm.importacao_operacao (ano_cobranca, mes_cobranca, resultado)
                VALUES (2026, 11, 'SUCESSO'), (2026, 12, 'SUCESSO'), (2026, 12, 'SUCESSO');
                INSERT INTO crm.importacao_negocio (negocio_id, importacao_operacao_id, encerrado_por_operacao_id, aba, linha)
                VALUES (1,1,NULL,'A',1), (2,1,NULL,'A',2), (3,2,NULL,'A',3), (4,2,NULL,'A',4),
                       (4,3,NULL,'A',4), (5,2,NULL,'A',5), (6,2,3,'A',6);
                """);
            await using var app = await IniciarAsync(db.ConnectionString);
            using var usuario = CriarCliente(app, "usuario");
            const string rota = "/api/users";
            var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            async Task Verificar(string filtro, long responsavel, decimal valor)
            {
                var resposta = await usuario.GetFromJsonAsync<System.Text.Json.JsonElement>(rota + filtro);
                var itens = resposta.GetProperty("itens").Deserialize<UsuarioListaDto[]>(json)!;
                var item = Assert.Single(itens, u => u.UsuarioId == responsavel);
                Assert.Equal(1, item.PosicoesEmAberto);
                Assert.Equal(1, item.PosicoesRecuperadas);
                Assert.Equal(valor, item.RecuperadoNoMes);
                var resumo = resposta.GetProperty("resumo").Deserialize<UsuarioResumoDto>(json);
                Assert.Equal(new UsuarioResumoDto(1, 1, valor), resumo);
                Assert.All(itens.Where(u => u.UsuarioId != responsavel), u =>
                {
                    Assert.Equal(0, u.PosicoesEmAberto);
                    Assert.Equal(0, u.PosicoesRecuperadas);
                    Assert.Equal(0, u.RecuperadoNoMes);
                });
            }
            await Verificar("", 2, 150m);
            await Verificar("?mesCobranca=2026-12", 2, 150m);
            await Verificar("?mesCobranca=2026-11", 1, 80m);
            using var invalido = await usuario.GetAsync(rota + "?mesCobranca=2026-13");
            Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        });

    [EtiquetasPostgresLocalFact]
    public Task ImportacaoEAtividadesSeparamDezembroDeJaneiro() =>
        ComBancoImportacaoAsync(async (db, config) =>
        {
            var importacao = new ImportacaoNegociosServico(config);
            var consulta = new NegociosConsulta(config);
            const string cpf = "52998224725";
            const string arquivo = "carteira.xlsx";
            const string selecao = """["1"]""";
            const string datas = """{"CARTEIRA":"2027-12-31"}""";
            var ct = CancellationToken.None;

            ImportacaoLinhaOriginal Linha(string referencia, string premio) =>
                new("Carteira", referencia, "Cliente fictício", cpf, "12/2026", "", "", premio, "", "");

            MemoryStream Planilha(params ImportacaoLinhaOriginal[] linhas) => new(PlanilhaPendenciasXlsx.Gerar(
                linhas.Select(linha => new ImportacaoPendenciaLinha(linha, "")).ToArray()));

            async Task<ImportacaoPlanilhaAnaliseDto> Analisar(int ano, int mes, long operadora, string modo,
                params ImportacaoLinhaOriginal[] linhas)
            {
                using var stream = Planilha(linhas);
                return await importacao.AnalisarAsync(stream, arquivo, mes, ano, modo, [operadora], selecao,
                    null, null, null, false, ct);
            }

            async Task Confirmar(int ano, int mes, long operadora, string modo, string revisao,
                string? mesAceito, params ImportacaoLinhaOriginal[] linhas)
            {
                using var stream = Planilha(linhas);
                await importacao.ImportarAsync(stream, arquivo, mes, ano, modo, [operadora], selecao, revisao,
                    datas, null, null, null, false, 1, "Operadora Teste", ct, mesAceito);
            }

            var dezembro = Linha("01", "466,34");
            var previaDezembro = await Analisar(2026, 12, 1, "adicionar", dezembro);
            Assert.Equal(1, previaDezembro.Novos);
            Assert.Null(previaDezembro.MesAFechar);
            await Confirmar(2026, 12, 1, "adicionar", previaDezembro.Revisao, null, dezembro);
            var negocioDezembro = Assert.Single(await consulta.ListarNegociosAsync());
            await db.ExecuteAsync("UPDATE crm.negocio SET etapa_id = 2 WHERE public_id = @id",
                new { id = negocioDezembro.PublicId });

            var janeiro = Linha("01", "1000,00");
            var outraParcela = Linha("02", "250,00");
            var previaJaneiro = await Analisar(2027, 1, 2, "substituir", janeiro, outraParcela);
            Assert.Equal(2, previaJaneiro.Novos);
            Assert.Equal(0, previaJaneiro.Rejeitados);
            Assert.Equal(0, previaJaneiro.VinculosEncerrados);
            var distribuicao = Assert.Single(previaJaneiro.Distribuicao);
            Assert.Equal(2L, distribuicao.CobradoraId);
            Assert.Equal(2, distribuicao.Distribuidos);
            Assert.Equal("2026-12", previaJaneiro.MesAFechar);
            var semAceite = await Assert.ThrowsAsync<ArgumentException>(
                () => Confirmar(2027, 1, 2, "substituir", previaJaneiro.Revisao, null, janeiro, outraParcela));
            Assert.Contains("Entendi", semAceite.Message);
            await Assert.ThrowsAsync<ArgumentException>(
                () => Confirmar(2027, 1, 2, "substituir", previaJaneiro.Revisao, "2026-11", janeiro, outraParcela));
            Assert.Empty(await consulta.ListarFechamentosAsync(ct));

            // Uma falha de banco ao registrar o fechamento também desfaz a nova carga.
            await db.ExecuteAsync("ALTER TABLE crm.fechamento_mes_cobranca ADD CONSTRAINT teste_impede_fechamento CHECK (false);");
            await Assert.ThrowsAsync<PostgresException>(
                () => Confirmar(2027, 1, 2, "substituir", previaJaneiro.Revisao, "2026-12", janeiro, outraParcela));
            Assert.Equal("2026-12", Assert.Single(await consulta.ListarMesesCobrancaAsync()));
            Assert.Empty(await consulta.ListarFechamentosAsync(ct));
            await db.ExecuteAsync("ALTER TABLE crm.fechamento_mes_cobranca DROP CONSTRAINT teste_impede_fechamento;");

            Task<Exception?> ConfirmarJaneiro() => Record.ExceptionAsync(
                () => Confirmar(2027, 1, 2, "substituir", previaJaneiro.Revisao, "2026-12", janeiro, outraParcela));
            var concorrentes = await Task.WhenAll(ConfirmarJaneiro(), ConfirmarJaneiro());
            Assert.Single(concorrentes, erro => erro is null);
            Assert.Contains("A análise mudou", Assert.IsType<InvalidOperationException>(Assert.Single(concorrentes, erro => erro is not null)).Message);

            var fechamento = Assert.Single(await consulta.ListarFechamentosAsync(ct));
            Assert.Equal("2026-12", fechamento.Mes);
            Assert.Equal("Operadora Teste", fechamento.FechadoPor);
            Assert.NotEqual(default, fechamento.FechadoEm);

            var kanban = await consulta.ListarNegociosAsync();
            Assert.Equal(2, kanban.Count);
            Assert.All(kanban, negocio => Assert.Equal(new[] { "2027-01" }, negocio.MesesCobranca));
            var principal = Assert.Single(kanban, negocio => negocio.Referencia == "01");
            Assert.NotEqual(negocioDezembro.PublicId, principal.PublicId);
            Assert.Equal(1000m, principal.Valor);
            Assert.Equal(2L, principal.OperadorId);
            var carteira = await consulta.ListarCarteiraClienteAsync(principal.PublicId, ct);
            Assert.Equal(1250m, carteira.Where(negocio => negocio.EtapaCodigo == "nova_posicao").Sum(negocio => negocio.Valor));
            Assert.Equal(new[] { "2027-01", "2026-12" }, await consulta.ListarMesesCobrancaAsync());
            Assert.Equal("pago", Assert.Single(await consulta.ListarNegociosAsync(new DateOnly(2026, 12, 1))).EtapaCodigo);

            var reimportacao = await Analisar(2027, 1, 1, "adicionar", janeiro, outraParcela);
            Assert.Null(reimportacao.MesAFechar);
            Assert.Equal(2, reimportacao.Existentes);
            Assert.Equal(0, reimportacao.Novos);
            await Confirmar(2027, 1, 1, "adicionar", reimportacao.Revisao, null, janeiro, outraParcela);
            using var planilhaDivergente = Planilha(Linha("01", "999,00"));
            var divergente = await importacao.AnalisarAsync(planilhaDivergente, arquivo, 1, 2027, "adicionar", [1],
                null, null, null, null, false, ct);
            Assert.Contains("diferente do valor cadastrado", Assert.Single(divergente.Logs).Mensagem);
            Assert.Equal(1, divergente.Rejeitados);
            Assert.Equal(3L, await db.ExecuteScalarAsync<long>("SELECT count(*) FROM crm.negocio_historico WHERE tipo_evento = 'importado'"));
            Assert.All(await consulta.ListarNegociosAsync(), negocio => Assert.Equal(2L, negocio.OperadorId));
            Assert.Equal(1250m, (await consulta.ListarNegociosAsync()).Sum(negocio => negocio.Valor));
            var mesFechado = await Assert.ThrowsAsync<ArgumentException>(() => Analisar(2026, 12, 1, "adicionar", dezembro));
            Assert.Contains("fechado para importação em", mesFechado.Message);
            Assert.Contains("por Operadora Teste", mesFechado.Message);
            await Assert.ThrowsAsync<ArgumentException>(() =>
                Confirmar(2026, 12, 1, "adicionar", previaDezembro.Revisao, null, dezembro));
            var mesLegado = await Assert.ThrowsAsync<ArgumentException>(() => Analisar(2026, 11, 1, "adicionar", dezembro));
            Assert.Contains("Não há registro", mesLegado.Message);
            await Assert.ThrowsAsync<ArgumentException>(() =>
                Confirmar(2026, 11, 1, "adicionar", previaDezembro.Revisao, null, dezembro));

            // O contato individual deve atingir apenas as parcelas do mês de origem.
            await db.ExecuteAsync("UPDATE crm.negocio SET etapa_id = 1 WHERE public_id = @id",
                new { id = negocioDezembro.PublicId });
            var idPrincipal = await db.QuerySingleAsync<long>("SELECT id FROM crm.negocio WHERE public_id = @id", new { id = principal.PublicId });
            var idDezembro = await db.QuerySingleAsync<long>("SELECT id FROM crm.negocio WHERE public_id = @id", new { id = negocioDezembro.PublicId });
            var chamada = new VoipServico.AtividadeLigacao(Guid.NewGuid(), idPrincipal, 1, 1, "Ligação", "Teste", DateTime.UtcNow);
            Assert.Equal(2, await VoipServico.InserirAtividadesAsync(db, chamada, ct));
            Assert.Equal(1, await VoipServico.InserirAtividadesAsync(db, chamada with { ChamadaId = Guid.NewGuid(), NegocioId = idDezembro }, ct));
            Assert.Equal(2, await db.ExecuteAsync(WhatsAppServico.InserirAtividadesSql,
                new { NegocioIds = new[] { idPrincipal, idDezembro }, UsuarioId = 1, Titulo = "WhatsApp", Descricao = "Teste" }));
            Assert.Equal(1, await db.ExecuteAsync(WhatsAppServico.InserirAtividadesIndividuaisSql,
                new { NegocioIds = new[] { idDezembro }, UsuarioId = 1, Titulo = "WhatsApp", Descricao = "Teste" }));
            Assert.Equal(2L, await db.QuerySingleAsync<long>("SELECT count(*) FROM crm.atividade WHERE negocio_id = @id", new { id = idDezembro }));
            Assert.Equal(4L, await db.QuerySingleAsync<long>("SELECT count(*) FROM crm.atividade WHERE negocio_id <> @id", new { id = idDezembro }));
            Assert.Equal(1L, await db.QuerySingleAsync<long>("""
                SELECT count(*) FROM crm.importacao_negocio WHERE negocio_id = @id AND encerrado_por_operacao_id IS NULL
                """, new { id = idDezembro }));
            var comando = new NegocioComando(config, NullLogger<NegocioComando>.Instance);
            var etapaPaga = await db.QuerySingleAsync<Guid>("SELECT public_id FROM crm.negocio_etapa WHERE id = 2;");
            await db.ExecuteAsync("""
                CREATE TABLE crm.atividade_tipo (codigo text, ativo bool, sistema bool, nome text, icone text, cor text);
                INSERT INTO crm.atividade_tipo VALUES ('anotacao', true, false), ('pagamento', true, false);
                """);
            var idAnterior = negocioDezembro.PublicId;
            Assert.True(await comando.AlterarNotasAsync(idAnterior, "Retornar em janeiro", 1, ct));
            Assert.True(await comando.AlterarOperadorAsync(idAnterior, 2, 1, ct));
            await comando.RegistrarAtividadeAsync(idAnterior, new("anotacao", "Retorno", null), 1, ct);
            await comando.RegistrarAtividadeAsync(idAnterior, new("pagamento", "Baixa", null), 1, ct);
            await comando.MoverEtapaAsync(idAnterior, etapaPaga, 1, ct);
            var anterior = Assert.Single(await consulta.ListarNegociosAsync(new DateOnly(2026, 12, 1)));
            Assert.Equal("pago", anterior.EtapaCodigo);
            Assert.Equal("Retornar em janeiro", anterior.Notas);
            Assert.Equal(2L, anterior.OperadorId);
            Assert.Equal(4, anterior.AtividadesCount);
            var atividades = await consulta.ListarAtividadesAsync([idAnterior], 1, false, ct, new DateOnly(2026, 12, 1));
            Assert.Equal(new[] { "Baixa", "Ligação", "Retorno", "WhatsApp" }, atividades.Select(a => a.Titulo).Order(StringComparer.Ordinal));
            var historicoAnterior = await consulta.ListarAtividadesAnterioresAsync(principal.PublicId, new DateOnly(2027, 1, 1), ct);
            Assert.Equal(4, historicoAnterior.Count);
            Assert.All(historicoAnterior, atividade => Assert.Equal("2026-12", atividade.MesCobranca));
            Assert.All(await consulta.ListarNegociosAsync(), negocio =>
            {
                Assert.Equal("nova_posicao", negocio.EtapaCodigo);
                Assert.Equal(2, negocio.AtividadesCount);
                Assert.Equal(4, negocio.AtividadesMesesAnterioresCount);
            });
            await comando.MoverEtapaAsync(principal.PublicId, etapaPaga, 1, ct);
            Assert.Equal("pago", (await consulta.ListarNegociosAsync()).Single(negocio => negocio.PublicId == principal.PublicId).EtapaCodigo);
            Assert.Equal("pago", Assert.Single(await consulta.ListarNegociosAsync(new DateOnly(2026, 12, 1))).EtapaCodigo);
            Assert.Equal(3, (await consulta.ListarNegociosAsync(recorte: "todos")).Count);
        });

    [EtiquetasPostgresLocalFact]
    public Task LimpezaConfirmaValoresDaCarteiraEEncerraSomenteOsVinculosDoEscopo() =>
        ComBancoImportacaoAsync(async (db, config) =>
        {
            var servico = new ImportacaoNegociosServico(config);
            const string escopo = """{"tipo":"estipulantes","estipulantes":[" carteira "]}""";
            const string arquivo = "carteira.xlsx";
            const string selecao = """["1"]""";
            const string datas = """{"CARTEIRA":"2027-12-31"}""";
            var linha = new ImportacaoLinhaOriginal("Carteira", "01", "Cliente fictício", "52998224725",
                "12/2026", "", "", "100,00", "", "");
            var planilha = PlanilhaPendenciasXlsx.Gerar([new ImportacaoPendenciaLinha(linha, "")]);

            Task<ImportacaoPlanilhaAnaliseDto> Analisar(string? filtro) =>
                servico.AnalisarAsync(new MemoryStream(planilha), arquivo, 12, 2026, "limpar", [1], selecao,
                    null, null, filtro, true, default);

            Task Confirmar(string revisao, string? aceite, string? filtro) =>
                servico.ImportarAsync(new MemoryStream(planilha), arquivo, 12, 2026, "limpar", [1], selecao,
                    revisao, datas, null, null, filtro, true, 1, "Operadora Teste", default, revisaoLimpezaAceita: aceite);

            await db.ExecuteAsync("""
                INSERT INTO crm.negocio (referencia, origem, valor, etapa_id) VALUES
                    ('01', 'Carteira', 100, 1), ('02', 'CARTEIRA', 20.15, 2),
                    ('03', 'Outra', 350, 1), ('04', 'Carteira', 900, 1), ('05', 'Carteira', 800, 1);
                INSERT INTO crm.importacao_operacao (ano_cobranca, mes_cobranca, resultado) VALUES
                    (2026, 12, 'SUCESSO'), (2026, 12, 'SUCESSO'), (2026, 11, 'SUCESSO'), (2026, 12, 'ERRO');
                INSERT INTO crm.importacao_negocio (negocio_id, importacao_operacao_id, encerrado_por_operacao_id, aba, linha)
                VALUES (1,1,NULL,'A',1), (1,2,NULL,'A',1), (2,1,NULL,'A',2), (3,1,NULL,'A',3),
                    (4,3,NULL,'A',4), (5,1,2,'A',5), (5,4,NULL,'A',5);
                """);

            var total = await Analisar(null);
            Assert.Equal(new AlertaLimpezaDto(3, 470.15m, 450m), total.AlertaLimpeza);
            var previa = await Analisar(escopo);
            Assert.Equal(3, previa.VinculosEncerrados);
            Assert.Equal(new AlertaLimpezaDto(2, 120.15m, 100m), previa.AlertaLimpeza);
            await using var app = await IniciarAsync(db.ConnectionString);
            using var admin = CriarCliente(app, "admin");
            using var formulario = new MultipartFormDataContent
            {
                { new ByteArrayContent(planilha), "arquivo", arquivo },
                { new StringContent("12"), "mesCobranca" },
                { new StringContent("2026"), "anoCobranca" },
                { new StringContent("limpar"), "modo" },
                { new StringContent("1"), "participantes" },
                { new StringContent(selecao), "clientesSelecionados" },
                { new StringContent(datas), "datasFimCobranca" },
                { new StringContent(escopo), "escopoSubstituicao" },
                { new StringContent(previa.Revisao), "revisao" }
            };
            using var semAceite = await admin.PostAsync("/api/importacoes/negocios", formulario);
            Assert.Equal(HttpStatusCode.BadRequest, semAceite.StatusCode);
            Assert.Contains("Confirme a exclusão", await semAceite.Content.ReadAsStringAsync());
            await Assert.ThrowsAsync<ArgumentException>(() => Confirmar(previa.Revisao, total.Revisao, escopo));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Confirmar(previa.Revisao, previa.Revisao, null));

            await db.ExecuteAsync("UPDATE crm.negocio SET etapa_id = 1 WHERE id = 2;");
            await Assert.ThrowsAsync<InvalidOperationException>(() => Confirmar(previa.Revisao, previa.Revisao, escopo));
            var atual = await Analisar(escopo);
            Assert.Equal(new AlertaLimpezaDto(2, 120.15m, 120.15m), atual.AlertaLimpeza);
            await db.ExecuteAsync("UPDATE crm.negocio SET valor = 21.25 WHERE id = 2;");
            await Assert.ThrowsAsync<InvalidOperationException>(() => Confirmar(atual.Revisao, atual.Revisao, escopo));
            Assert.Equal(4L, await db.ExecuteScalarAsync<long>("SELECT count(*) FROM crm.importacao_operacao;"));

            atual = await Analisar(escopo);
            await Confirmar(atual.Revisao, atual.Revisao, escopo);
            var encerrados = await db.QueryAsync<long>("""
                SELECT negocio_id FROM crm.importacao_negocio WHERE encerrado_por_operacao_id = 5 ORDER BY negocio_id;
                """);
            Assert.Equal(new long[] { 1, 1, 2 }, encerrados);
            var efetivo = await db.QuerySingleAsync<AlertaLimpezaDto>("""
                SELECT count(*)::int AS Negocios, sum(n.valor) AS ValorTotal,
                    sum(n.valor) FILTER (WHERE e.classificacao = 'aberta') AS ValorEmAberto
                FROM crm.negocio n JOIN crm.negocio_etapa e ON e.id = n.etapa_id
                WHERE n.id IN (SELECT negocio_id FROM crm.importacao_negocio WHERE encerrado_por_operacao_id = 5);
                """);
            Assert.Equal(atual.AlertaLimpeza, efetivo);
            Assert.Equal(new long[] { 1, 3 }, await db.QueryAsync<long>("""
                SELECT negocio_id FROM crm.importacao_negocio i JOIN crm.importacao_operacao o ON o.id = i.importacao_operacao_id
                WHERE o.mes_cobranca = 12 AND o.resultado = 'SUCESSO' AND i.encerrado_por_operacao_id IS NULL
                ORDER BY negocio_id;
                """));

            var inteira = await Analisar(null);
            Assert.Equal(new AlertaLimpezaDto(2, 450m, 450m), inteira.AlertaLimpeza);
            await Confirmar(inteira.Revisao, inteira.Revisao, null);
            Assert.Equal(new long[] { 1, 3 }, await db.QueryAsync<long>("""
                SELECT negocio_id FROM crm.importacao_negocio WHERE encerrado_por_operacao_id = 6 ORDER BY negocio_id;
                """));
        });

    [EtiquetasPostgresLocalFact]
    public Task LimpezaNaViradaExigeAceitesIndependentesMesmoSemVinculos() =>
        ComBancoImportacaoAsync(async (db, config) =>
        {
            var servico = new ImportacaoNegociosServico(config);
            await db.ExecuteAsync("""
                INSERT INTO crm.negocio (origem, valor) VALUES ('Carteira', 100);
                INSERT INTO crm.importacao_operacao (ano_cobranca, mes_cobranca, resultado) VALUES (2026, 12, 'SUCESSO');
                INSERT INTO crm.importacao_negocio VALUES (1, 1, NULL, 'A', 1);
                """);
            var linha = new ImportacaoLinhaOriginal("Carteira", "01", "Cliente fictício", "52998224725",
                "12/2026", "", "", "100,00", "", "");
            var planilha = PlanilhaPendenciasXlsx.Gerar([new ImportacaoPendenciaLinha(linha, "")]);
            const string selecao = """["1"]""";
            const string arquivo = "carteira.xlsx";
            var previa = await servico.AnalisarAsync(new MemoryStream(planilha), arquivo, 1, 2027, "limpar",
                [1], selecao, null, null, null, true, default);
            Assert.Equal(new AlertaLimpezaDto(0, 0, 0), previa.AlertaLimpeza);
            Assert.Equal("2026-12", previa.MesAFechar);

            Task Confirmar(string? fechamento, string? limpeza) =>
                servico.ImportarAsync(new MemoryStream(planilha), arquivo, 1, 2027, "limpar", [1], selecao,
                    previa.Revisao, """{"CARTEIRA":"2027-12-31"}""", null, null, null, true, 1, "Operadora Teste",
                    default, fechamento, limpeza);

            await Assert.ThrowsAsync<ArgumentException>(() => Confirmar(previa.MesAFechar, null));
            await Assert.ThrowsAsync<ArgumentException>(() => Confirmar(null, previa.Revisao));
            Assert.Equal(1L, await db.ExecuteScalarAsync<long>("SELECT count(*) FROM crm.importacao_operacao;"));
            await Confirmar(previa.MesAFechar, previa.Revisao);
            Assert.Equal(1L, await db.ExecuteScalarAsync<long>("SELECT count(*) FROM crm.fechamento_mes_cobranca;"));
            Assert.Equal(0L, await db.ExecuteScalarAsync<long>("SELECT count(*) FROM crm.importacao_negocio WHERE encerrado_por_operacao_id IS NOT NULL;"));
        });

    [EtiquetasPostgresLocalFact]
    public Task DisparoMistoGravaExcluidoSemFkEEnviaSomenteOApto() =>
        ComBancoImportacaoAsync(async (db, _) =>
        {
            var options = new DbContextOptionsBuilder<CrmDbContext>().UseNpgsql(db.ConnectionString).Options;
            await using var contexto = new CrmDbContext(options);
            var gerador = contexto.GetService<IMigrationsSqlGenerator>();
            foreach (var migration in new Migration[]
            {
                new CriarIntegracaoWhatsApp(), new AdicionarDiagnosticoDisparoWhatsApp(),
                new AjustarVariaveisTemplateWhatsApp(), new CriarCatalogoTemplatesWhatsApp(),
                new AddWhatsAppTemplateVariavelMapeamento(), new SincronizarCatalogoSisnetsul(),
                new CriarSisnetsulWebhookEvento(), new ProcessarWebhookSisnetsul(), new RegistrarRespostaWhatsApp()
            })
            {
                await using var tx = await db.BeginTransactionAsync();
                foreach (var comando in gerador.Generate(migration.UpOperations))
                    await db.ExecuteAsync(comando.CommandText, transaction: tx);
                await tx.CommitAsync();
            }

            await db.ExecuteAsync("""
                INSERT INTO crm.negocio_etapa(id, classificacao, codigo) VALUES (3, 'aberta', 'contato_em_andamento');
                INSERT INTO core.pessoa_contato VALUES (1, 1, 'CELULAR', true, true, '51900000001');
                INSERT INTO crm.sisnetsul_fila VALUES (1, 'Cobrança', '{}', false, true);
                INSERT INTO crm.sisnetsul_agente VALUES (1, 'Agente Teste', ARRAY['Cobrança'], true);
                INSERT INTO crm.sisnetsul_operador VALUES (1, 1, 'Agente Teste', 1);
                INSERT INTO crm.negocio (origem) VALUES ('Carteira'), ('Carteira');
                INSERT INTO crm.importacao_operacao (ano_cobranca, mes_cobranca, resultado) VALUES
                    (2026, 12, 'SUCESSO'), (2027, 1, 'SUCESSO');
                INSERT INTO crm.importacao_negocio VALUES (1,2,NULL,'A',1), (2,1,NULL,'A',2), (2,2,NULL,'A',2);
                UPDATE crm.whatsapp_template SET origem = 'csv', corpo = 'Aviso de teste.', variaveis = '[]';
                UPDATE crm.integracao SET base_url = 'https://sisnetsul.example.invalid';
                """);
            var ids = (await db.QueryAsync<Guid>("SELECT public_id FROM crm.negocio ORDER BY id")).ToArray();
            var mock = new SisnetsulSimulada();
            await using var app = await IniciarAsync(db.ConnectionString, mock);
            using var client = CriarCliente(app, "operadora");
            var carteira = await client.GetFromJsonAsync<NegocioListaDto[]>("/api/negocios?mesCobranca=2027-01");
            Assert.Equal(2, carteira!.Length);
            foreach (var filtro in new[] { "", "&estipulantes=Carteira" })
            {
                var disponiveis = await client.GetFromJsonAsync<NegocioListaDto[]>("/api/negocios?recorte=whatsapp" + filtro);
                Assert.Equal(ids[0], Assert.Single(disponiveis!).PublicId);
            }

            const string url = "/api/whatsapp/disparos";
            var misto = new CriarDisparoWhatsAppRequest("Seleção fictícia", ids, "massa", Estipulantes: []);
            using var previa = await client.PostAsJsonAsync(url + "/preview", misto);
            previa.EnsureSuccessStatusCode();
            var dados = Assert.IsType<WhatsAppPreviewDto>(await previa.Content.ReadFromJsonAsync<WhatsAppPreviewDto>());
            Assert.Equal((2, 1, 1), (dados.Selecionados, dados.Aptos, dados.Excluidos));
            Assert.Equal(ids[1], Assert.Single(dados.ItensExcluidos).NegocioPublicId);
            using var semAptos = await client.PostAsJsonAsync(url, misto with { NegocioIds = [ids[1]] });
            Assert.Equal(HttpStatusCode.BadRequest, semAptos.StatusCode);
            Assert.Equal(0, mock.Chamadas);

            using var envio = await client.PostAsJsonAsync(url, misto);
            Assert.Equal(HttpStatusCode.Created, envio.StatusCode);
            Assert.Equal(1, mock.Chamadas);
            Assert.Equal(1, await db.ExecuteScalarAsync<int>("""
                SELECT count(*)::int FROM crm.whatsapp_disparo_destinatario
                WHERE status = 'ignorado' AND negocio_id IS NULL;
                """));
            Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT count(*)::int FROM crm.whatsapp_disparo_destinatario"));
            Assert.Equal(1L, await db.QuerySingleAsync<long>("SELECT negocio_id FROM crm.atividade"));
            Assert.Equal(3L, await db.QuerySingleAsync<long>("SELECT etapa_id FROM crm.negocio WHERE id = 1"));
            Assert.Equal(1L, await db.QuerySingleAsync<long>("SELECT etapa_id FROM crm.negocio WHERE id = 2"));
        });

    private sealed class SisnetsulSimulada : HttpMessageHandler
    {
        public int Chamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
        {
            Chamadas++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"success":true,"campanhaId":123}"""),
            });
        }
    }

    private sealed class BloquearRede : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("O teste não deve chamar o fornecedor.");
    }

    private static async Task<EtiquetaNegocioDto[]> ListarCatalogo(HttpClient client) =>
        (await client.GetFromJsonAsync<EtiquetaNegocioDto[]>(Catalogo))!;

    private static async Task ExecutarOperacoesAsync(NpgsqlConnection db, IReadOnlyList<MigrationOperation> operacoes)
    {
        // SQL executado diretamente pela fixture precisa da mesma transação que o migrador EF fornece.
        await using var transacao = await db.BeginTransactionAsync();
        foreach (var operacao in operacoes)
            await db.ExecuteAsync(Assert.IsType<SqlOperation>(operacao).Sql, transaction: transacao);
        await transacao.CommitAsync();
    }

    private static async Task<NegocioListaDto[]> ListarNegocios(HttpClient client) =>
        (await client.GetFromJsonAsync<NegocioListaDto[]>("/api/negocios"))!;

    private static HttpClient CriarCliente(WebApplication app, string perfil)
    {
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Test-Access", perfil);
        return client;
    }

    private static async Task<WebApplication> IniciarAsync(string conexao, HttpMessageHandler? sisnetsul = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Configuration["ConnectionStrings:DefaultConnection"] = conexao;
        if (sisnetsul is not null) builder.Configuration["Integracoes:Sisnetsul:ApiKey"] = "simulacao";
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<EtiquetasNegocioServico>();
        builder.Services.AddScoped<ContatosConsulta>();
        builder.Services.AddScoped<ContatoTelefoneComando>();
        builder.Services.AddScoped<ContatoEmailComando>();
        builder.Services.AddScoped<CadastroClienteComando>();
        builder.Services.AddScoped<ClienteObservacaoComando>();
        builder.Services.AddScoped<NegociosConsulta>();
        builder.Services.AddScoped<NegocioComando>();
        builder.Services.AddScoped<SegurancaConsulta>();
        builder.Services.AddScoped<ImportacaoNegociosServico>();
        builder.Services.AddScoped<ImportacaoOperacoesServico>();
        builder.Services.AddScoped<AtividadeTipoServico>();
        builder.Services.AddScoped<AtividadeAtalhosConsulta>();
        builder.Services.AddScoped<AtividadeAtalhoComando>();
        builder.Services.AddScoped<ComteleServico>();
        builder.Services.AddScoped<ComteleSegredo>();
        builder.Services.AddScoped<WhatsAppServico>();
        builder.Services.AddSingleton<SisnetsulAlertas>();
        builder.Services.AddSingleton<SisnetsulProcessadorWebhook>();
        builder.Services.AddDbContext<CrmDbContext>(opcoes => opcoes.UseNpgsql(conexao));
        builder.Services.AddHttpClient<ComteleClient>().ConfigurePrimaryHttpMessageHandler(() => new BloquearRede());
        builder.Services.AddHttpClient<SisnetsulWhatsAppClient>().ConfigurePrimaryHttpMessageHandler(() => sisnetsul ?? new BloquearRede());
        builder.Services.AddControllers().AddApplicationPart(typeof(EtiquetasNegocioController).Assembly);
        builder.Services.AddAuthentication("teste")
            .AddScheme<AuthenticationSchemeOptions, AuthTeste>("teste", _ => { });
        builder.Services.AddAuthorization(options =>
        {
            options.DefaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().RequireClaim("crm").Build();
            options.AddPolicy("CrmAcesso", policy => policy.RequireClaim("crm"));
            options.AddPolicy("Comtele", policy => policy.RequireClaim("crm"));
            options.AddPolicy("Administrador", policy => policy.RequireClaim("crm").RequireRole("admin"));
        });
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private sealed class AuthTeste(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var perfil = Request.Headers["X-Test-Access"].ToString();
            if (perfil.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
            var identidade = new ClaimsIdentity("teste");
            if (perfil != "sem-acesso")
            {
                identidade.AddClaim(new Claim("crm", "1"));
                var usuarioId = perfil == "admin" ? 2L : perfil == "outro-usuario" ? 3L : 1L;
                Context.Items["UsuarioId"] = usuarioId;
                Context.Items["UsuarioAcesso"] = new UsuarioAcesso(usuarioId, "", "", "",
                    true, perfil == "admin", true, false, false, false, false, false, false);
            }
            identidade.AddClaim(new Claim(ClaimTypes.Role, perfil));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidade), Scheme.Name)));
        }
    }

    private const string SchemaInicialSql = """
        CREATE SCHEMA seguranca;
        CREATE SCHEMA core;
        CREATE SCHEMA cadastro;
        CREATE SCHEMA crm;
        CREATE TABLE seguranca.usuario (id bigint PRIMARY KEY, nome text, public_id uuid DEFAULT gen_random_uuid(), email text);
        INSERT INTO seguranca.usuario VALUES (1, 'Operadora Teste'), (2, 'Admin Teste');
        CREATE TABLE core.pessoa (id bigint PRIMARY KEY, nome text, data_nascimento date, documento_principal text);
        INSERT INTO core.pessoa VALUES (1, 'Cliente fictício', NULL, NULL);
        CREATE TABLE core.pessoa_contato (id bigint, pessoa_id bigint, tipo_contato text, ativo bool, principal bool, valor text);
        CREATE TABLE cadastro.cliente (id bigint PRIMARY KEY, public_id uuid, pessoa_id bigint);
        INSERT INTO cadastro.cliente VALUES (1, gen_random_uuid(), 1);
        CREATE TABLE crm.negocio_etapa (id bigint PRIMARY KEY, classificacao text, codigo text);
        INSERT INTO crm.negocio_etapa VALUES (1, 'aberta', 'nova_posicao');
        CREATE TABLE crm.negocio (
            id bigint PRIMARY KEY, public_id uuid DEFAULT gen_random_uuid(), etapa_id bigint DEFAULT 1,
            cliente_id bigint DEFAULT 1, valor numeric(14,2) DEFAULT 150, referencia text,
            competencia_mes int DEFAULT 12, competencia_ano int DEFAULT 2026, origem text, notas text,
            data_vencimento date, data_fim_cobranca date, operador_id bigint DEFAULT 1,
            ativo bool DEFAULT true, deleted_at timestamptz, updated_at timestamptz, created_at timestamptz DEFAULT now()
        );
        INSERT INTO crm.negocio (id) VALUES (1), (2);
        CREATE TABLE crm.importacao_operacao (
            id bigint PRIMARY KEY, ano_cobranca int, mes_cobranca int, resultado text, tipo_operacao text DEFAULT 'IMPORTACAO'
        );
        CREATE TABLE crm.importacao_negocio (negocio_id bigint, importacao_operacao_id bigint, encerrado_por_operacao_id bigint);
        CREATE TABLE crm.atividade (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, public_id uuid DEFAULT gen_random_uuid(),
            negocio_id bigint NOT NULL, usuario_id bigint DEFAULT 1, tipo varchar(30) NOT NULL DEFAULT 'anotacao',
            titulo text DEFAULT 'Atividade de teste', descricao text, ocorrido_em timestamptz DEFAULT now(),
            CONSTRAINT chk_atividade_tipo CHECK (tipo IN ('whatsapp', 'ligacao', 'pagamento', 'anotacao', 'sistema'))
        );
        CREATE TABLE crm.atividade_atalho (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, public_id uuid DEFAULT gen_random_uuid(),
            nome varchar(100) NOT NULL, tipo varchar(50) NOT NULL, titulo_padrao varchar(150) NOT NULL,
            descricao_padrao text, ordem int NOT NULL DEFAULT 0, ativo bool NOT NULL DEFAULT true,
            updated_at timestamptz DEFAULT now()
        );
        CREATE TABLE crm.negocio_historico (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, negocio_id bigint, usuario_id bigint,
            tipo_evento text, descricao text, ocorrido_em timestamptz, etapa_nova_id bigint,
            CONSTRAINT chk_negocio_historico_tipo CHECK (tipo_evento IN (
                'importado', 'criado', 'etapa_alterada', 'mudanca_etapa',
                'operador_alterado', 'atividade_registrada', 'encerrado', 'valor_alterado', 'notas_alteradas'
            ))
        );
        """;
}

internal sealed class EtiquetasPostgresLocalFactAttribute : FactAttribute
{
    public EtiquetasPostgresLocalFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EtiquetasNegocioPostgresTests.VariavelSocket)))
            Skip = "Requer socket do PostgreSQL local descartável para etiquetas.";
    }
}
