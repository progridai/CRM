using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
using ProgridPlus.Api.Contatos;
using ProgridPlus.Api.Infraestrutura;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.WhatsApp;

public sealed partial class WhatsAppServico
{
    private const string CodigoIntegracao = "sisnetsul_whatsapp";
    private readonly string _connectionString;
    private readonly IConfiguration _configuration;
    private readonly SisnetsulWhatsAppClient _client;
    private readonly ILogger<WhatsAppServico> _logger;

    public WhatsAppServico(
        IConfiguration configuration,
        SisnetsulWhatsAppClient client,
        ILogger<WhatsAppServico> logger)
    {
        _configuration = configuration;
        _client = client;
        _logger = logger;
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing DefaultConnection string");
    }

    public async Task<WhatsAppConfiguracaoDto> ObterConfiguracaoAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        var configuracao = await CarregarConfiguracaoAsync(connection, ct);
        return ParaDto(configuracao);
    }

    public async Task<WhatsAppAtalhoConfiguracaoDto> ObterAtalhoConfiguracaoAsync(
        CancellationToken ct = default)
    {
        const string query = """
            SELECT
                i.ativo AS Ativo,
                w.canal AS Canal
            FROM crm.integracao i
            INNER JOIN crm.integracao_whatsapp_configuracao w ON w.integracao_id = i.id
            WHERE i.codigo = 'sisnetsul_whatsapp'
            LIMIT 1;
            """;

        await using var connection = new NpgsqlConnection(_connectionString);
        var configuracao = await connection.QuerySingleOrDefaultAsync<WhatsAppAtalhoConfiguracaoDto>(
            new CommandDefinition(query, cancellationToken: ct));

        // Mantém o novo atendimento como padrão enquanto não houver configuração persistida.
        return configuracao ?? new WhatsAppAtalhoConfiguracaoDto(true, "551140002908");
    }

    public async Task<WhatsAppConfiguracaoDto> AtualizarConfiguracaoAsync(
        AtualizarWhatsAppConfiguracaoRequest request,
        long usuarioId,
        CancellationToken ct = default)
    {
        ValidarConfiguracao(request);

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            var anterior = await CarregarConfiguracaoAsync(connection, transaction, ct);
            if (request.FilaPadraoId is { } filaPadraoId &&
                !await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                    "SELECT EXISTS (SELECT 1 FROM crm.sisnetsul_fila WHERE id_externo = @filaPadraoId AND ativo)",
                    new { filaPadraoId }, transaction, cancellationToken: ct)))
                throw new ArgumentException("Selecione uma fila padrão ativa da Sisnetsul.");

            const string atualizarIntegracao = """
                UPDATE crm.integracao
                SET base_url = @BaseUrl,
                    endpoint_disparo = @EndpointDisparo,
                    atualizado_por = @UsuarioId,
                    atualizado_em = now()
                WHERE id = @IntegracaoId;
                """;

            const string atualizarWhatsApp = """
                UPDATE crm.integracao_whatsapp_configuracao
                SET canal = @Canal,
                    template_padrao = @TemplatePadrao,
                    template_language = @TemplateLanguage,
                    mensagem_template = @MensagemTemplate,
                    seguro_padrao = @SeguroPadrao,
                    abrir_atendimento = @AbrirAtendimento,
                    fila_disparo = @FilaDisparo,
                    fila_padrao_id = @FilaPadraoId,
                    agente_disparo = @AgenteDisparo,
                    timeout_segundos = @TimeoutSegundos
                WHERE integracao_id = @IntegracaoId;
                """;

            var parametros = new
            {
                IntegracaoId = anterior.IntegracaoId,
                UsuarioId = usuarioId,
                BaseUrl = request.BaseUrl.Trim().TrimEnd('/'),
                EndpointDisparo = NormalizarEndpoint(request.EndpointDisparo),
                Canal = SomenteDigitos(request.Canal),
                TemplatePadrao = request.TemplatePadrao.Trim(),
                TemplateLanguage = request.TemplateLanguage.Trim(),
                MensagemTemplate = request.MensagemTemplate.Trim(),
                SeguroPadrao = request.SeguroPadrao.Trim(),
                request.AbrirAtendimento,
                FilaDisparo = TextoOpcional(request.FilaDisparo),
                request.FilaPadraoId,
                AgenteDisparo = TextoOpcional(request.AgenteDisparo),
                request.TimeoutSegundos,
            };

            await connection.ExecuteAsync(new CommandDefinition(
                atualizarIntegracao, parametros, transaction, cancellationToken: ct));
            await connection.ExecuteAsync(new CommandDefinition(
                atualizarWhatsApp, parametros, transaction, cancellationToken: ct));

            var novoSnapshot = JsonSerializer.Serialize(new
            {
                parametros.BaseUrl,
                parametros.EndpointDisparo,
                parametros.Canal,
                parametros.TemplatePadrao,
                parametros.TemplateLanguage,
                parametros.MensagemTemplate,
                parametros.SeguroPadrao,
                parametros.AbrirAtendimento,
                parametros.FilaDisparo,
                parametros.FilaPadraoId,
                parametros.AgenteDisparo,
                parametros.TimeoutSegundos,
            });
            var snapshotAnterior = JsonSerializer.Serialize(new
            {
                anterior.BaseUrl,
                anterior.EndpointDisparo,
                anterior.Canal,
                anterior.TemplatePadrao,
                anterior.TemplateLanguage,
                anterior.MensagemTemplate,
                anterior.SeguroPadrao,
                anterior.AbrirAtendimento,
                anterior.FilaDisparo,
                anterior.FilaPadraoId,
                anterior.AgenteDisparo,
                anterior.TimeoutSegundos,
            });

            const string inserirHistorico = """
                INSERT INTO crm.integracao_configuracao_historico
                    (integracao_id, usuario_id, configuracao_anterior, configuracao_nova)
                VALUES
                    (@IntegracaoId, @UsuarioId, CAST(@Anterior AS jsonb), CAST(@Nova AS jsonb));
                """;
            await connection.ExecuteAsync(new CommandDefinition(
                inserirHistorico,
                new { anterior.IntegracaoId, UsuarioId = usuarioId, Anterior = snapshotAnterior, Nova = novoSnapshot },
                transaction,
                cancellationToken: ct));

            await transaction.CommitAsync(ct);
            return await ObterConfiguracaoAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<IReadOnlyList<WhatsAppTemplateDto>> ListarTemplatesAsync(CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        var configuracao = await CarregarConfiguracaoAsync(connection, ct);
        var catalogo = await WhatsAppCatalogoTemplates.ListarAsync(connection, configuracao, ct);
        var dePara = await WhatsAppMapeamentosStore.DescreverAsync(connection, configuracao.Canal, catalogo, ct);
        return dePara.Select(WhatsAppDePara.Aplicar).ToArray();
    }

    public async Task<IReadOnlyList<WhatsAppTemplateDeParaDto>> ListarDeParaAsync(CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        var config = await CarregarConfiguracaoAsync(connection, ct);
        var modelos = await WhatsAppCatalogoTemplates.ListarParaDeParaAsync(connection, config, ct);
        return await WhatsAppMapeamentosStore.DescreverAsync(connection, config.Canal, modelos, ct);
    }

    public async Task<WhatsAppTemplateDeParaDto?> SalvarDeParaAsync(
        Guid? templateId, WhatsAppSalvarDeParaRequest request, long usuarioId, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        var config = await CarregarConfiguracaoAsync(connection, ct);
        var modelos = await WhatsAppCatalogoTemplates.ListarParaDeParaAsync(connection, config, ct);
        var template = modelos.FirstOrDefault(item => item.PublicId == templateId);
        if (template is null) return null;
        var dePara = await WhatsAppMapeamentosStore.DescreverAsync(connection, template, ct);
        await WhatsAppMapeamentosStore.SalvarAsync(connection, dePara, request, usuarioId, ct);
        return await WhatsAppMapeamentosStore.DescreverAsync(connection, template, ct);
    }

    public async Task<WhatsAppImportacaoTemplatesDto> ImportarTemplatesAsync(Stream arquivo, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        var configuracao = await CarregarConfiguracaoAsync(connection, ct);
        return await WhatsAppCatalogoTemplates.ImportarAsync(connection, arquivo, configuracao.Canal, ct);
    }

    public async Task<WhatsAppPreviewDto> PrepararPreviewAsync(
        CriarDisparoWhatsAppRequest request,
        string usuarioNome,
        CancellationToken ct = default)
    {
        var ids = ValidarNegocios(request.NegocioIds);
        ValidarSelecaoTelefones(request, ids, paraEnvio: false);
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await ValidarNegociosVisiveisAsync(connection, ids, request, ct);
        var configuracao = await CarregarConfiguracaoAsync(connection, ct);
        var (template, preparacao) = await PrepararDisparoAsync(
            connection, configuracao, ids, request, usuarioNome, paraEnvio: false, ct);
        return ParaPreview(preparacao, template);
    }

    public async Task<WhatsAppDisparoResumoDto> CriarDisparoAsync(
        CriarDisparoWhatsAppRequest request,
        long usuarioId,
        string usuarioNome,
        CancellationToken ct = default)
    {
        var titulo = request.Titulo?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(titulo))
            throw new ArgumentException("Informe o título da campanha.");
        if (titulo.Length > 200)
            throw new ArgumentException("O título da campanha deve ter no máximo 200 caracteres.");
        var idsSolicitados = ValidarNegocios(request.NegocioIds);
        ValidarSelecaoTelefones(request, idsSolicitados, paraEnvio: true);
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await ValidarNegociosVisiveisAsync(connection, idsSolicitados, request, ct);
        var configuracao = await CarregarConfiguracaoAsync(connection, ct);
        configuracao = await AplicarRoteamentoSisnetsulAsync(connection, configuracao, usuarioId, ct);
        var (template, preparacao) = await PrepararDisparoAsync(
            connection, configuracao, idsSolicitados, request, usuarioNome, paraEnvio: true, ct);
        if (preparacao.Destinatarios.Count == 0)
            throw new ArgumentException("Nenhum dos negócios selecionados possui um telefone válido para envio.");

        WhatsAppTemplateMensagem.ExigirVariaveisPreenchidas(preparacao.VariaveisPendentes);

        var individual = EhIndividual(request) && idsSolicitados.Length == 1;
        var tipo = individual ? "individual" : "massa";

        // O fornecedor só informa o resultado da campanha. Registre uma campanha por telefone
        // escolhido no envio individual para preservar os resultados de forma independente.
        var individualComTelefones = request.Telefones is not null;
        var campanhas = SepararCampanhas(preparacao, individualComTelefones);
        var disparos = new List<DisparoCriadoRow>(campanhas.Count);
        await using (var transaction = await connection.BeginTransactionAsync(ct))
        {
            foreach (var campanha in campanhas)
                disparos.Add(await RegistrarDisparoAsync(
                    connection, transaction, configuracao, template, campanha, tipo, titulo, usuarioId, usuarioNome, ct));
            await transaction.CommitAsync(ct);
        }

        // Use o início do envio para preservar respostas que chegarem enquanto o fornecedor confirma.
        var envioIniciadoEm = DateTime.UtcNow;
        var respostas = await Task.WhenAll(disparos.Select((disparo, indice) =>
            SolicitarEnvioAsync(configuracao, template, titulo, campanhas[indice].Destinatarios, disparo.PublicId, ct)));

        for (var i = 0; i < disparos.Count; i++)
        {
            var resposta = respostas[i];
            var destinatarios = campanhas[i].Destinatarios;
            await AtualizarResultadoAsync(connection, disparos[i].Id, StatusEnvio(resposta), resposta, destinatarios,
                usuarioId, configuracao.Canal.Trim(), envioIniciadoEm, individual,
                individualComTelefones ? destinatarios[0].Numero : null, CancellationToken.None);
        }

        var resumo = await ObterResumoAsync(connection, disparos[0].PublicId, CancellationToken.None);
        var falhas = respostas.Select(resposta => resposta.Falha).OfType<FalhaIntegracaoHttp>().ToArray();
        if (falhas.Length > 0) resumo = resumo with { FalhasIntegracao = falhas };
        if (!individualComTelefones)
            return resumo;

        var resultados = respostas.Select((resposta, indice) => new WhatsAppResultadoNumeroDto(
            campanhas[indice].Destinatarios[0].Numero, disparos[indice].PublicId, StatusEnvio(resposta),
            resposta.Sucesso ? null : resposta.Mensagem)).ToArray();
        return ResumirNumeros(resumo, resultados);
    }

    private static async Task<DisparoCriadoRow> RegistrarDisparoAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, WhatsAppConfiguracaoInterna configuracao,
        WhatsAppTemplateDto template, PreparacaoDestinatarios preparacao, string tipo, string titulo,
        long usuarioId, string usuarioNome, CancellationToken ct)
    {
        const string inserirDisparo = """
            INSERT INTO crm.whatsapp_disparo (
                integracao_id, tipo, titulo, template, template_language, status,
                usuario_id, usuario_nome, total_selecionados, total_destinatarios, total_excluidos,
                endpoint_fornecedor)
            VALUES (
                @IntegracaoId, @Tipo, @Titulo, @Template, @TemplateLanguage, 'pendente',
                @UsuarioId, @UsuarioNome, @TotalSelecionados, @TotalDestinatarios, @TotalExcluidos,
                @EndpointFornecedor)
            RETURNING id AS Id, public_id AS PublicId;
            """;
        var disparo = await connection.QuerySingleAsync<DisparoCriadoRow>(new CommandDefinition(
            inserirDisparo,
            new
            {
                configuracao.IntegracaoId,
                Tipo = tipo,
                Titulo = titulo,
                Template = template.Nome,
                TemplateLanguage = template.Idioma,
                UsuarioId = usuarioId,
                UsuarioNome = usuarioNome,
                preparacao.TotalSelecionados,
                TotalDestinatarios = preparacao.Destinatarios.Count,
                TotalExcluidos = preparacao.Excluidos.Count,
                EndpointFornecedor = IntegracaoHttp.UrlSegura(
                    IntegracaoHttp.ResolverUri(configuracao.BaseUrl, configuracao.EndpointDisparo)) ?? "",
            },
            transaction,
            cancellationToken: ct));

        const string inserirDestinatario = """
            INSERT INTO crm.whatsapp_disparo_destinatario (
                disparo_id, negocio_id, nome, numero, mensagem, variaveis, status, erro)
            VALUES (
                @DisparoId, @NegocioId, @Nome, @Numero, @Mensagem,
                CAST(@Variaveis AS jsonb), @Status, @Erro);
            """;

        foreach (var destinatario in preparacao.Destinatarios)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                inserirDestinatario,
                new
                {
                    DisparoId = disparo.Id,
                    destinatario.NegocioId,
                    destinatario.Nome,
                    destinatario.Numero,
                    destinatario.Mensagem,
                    Variaveis = JsonSerializer.Serialize(destinatario.Variaveis),
                    Status = "pendente",
                    Erro = (string?)null,
                },
                transaction,
                cancellationToken: ct));
        }

        foreach (var excluido in preparacao.Excluidos)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                inserirDestinatario,
                new
                {
                    DisparoId = disparo.Id,
                    excluido.NegocioId,
                    excluido.Nome,
                    Numero = excluido.Numero,
                    Mensagem = (string?)null,
                    Variaveis = "{}",
                    Status = "ignorado",
                    Erro = excluido.Motivo,
                },
                transaction,
                cancellationToken: ct));
        }

        return disparo;
    }

    private async Task<SisnetsulDisparoResultado> SolicitarEnvioAsync(
        WhatsAppConfiguracaoInterna configuracao, WhatsAppTemplateDto template, string titulo,
        IReadOnlyList<WhatsAppDestinatarioPreparado> destinatarios, Guid disparoPublicId, CancellationToken ct)
    {
        SisnetsulDisparoResultado resultado;
        try
        {
            resultado = await _client.DispararAsync(
                configuracao,
                template,
                titulo,
                destinatarios,
                ct);
        }
        catch (Exception ex)
        {
            _logger.LogError("Falha inesperada ao enviar o disparo WhatsApp {DisparoId}. Tipo {Tipo}.",
                disparoPublicId, ex.GetType().Name);
            resultado = new SisnetsulDisparoResultado(
                false,
                null,
                "Não foi possível confirmar o resultado do disparo.",
                true,
                null,
                null);
        }

        return resultado;
    }

    private static string StatusEnvio(SisnetsulDisparoResultado resultado) =>
        resultado.Sucesso ? "aceito_fornecedor" : resultado.ResultadoIncerto ? "resultado_incerto" : "rejeitado";

    public async Task<IReadOnlyList<WhatsAppDisparoResumoDto>> ListarDisparosAsync(
        int limite = 100,
        CancellationToken ct = default)
    {
        limite = Math.Clamp(limite, 1, 500);
        await using var connection = new NpgsqlConnection(_connectionString);
        var rows = await connection.QueryAsync<DisparoResumoRow>(new CommandDefinition(
            QueryResumo + " ORDER BY d.criado_em DESC LIMIT @Limite;",
            new { Limite = limite },
            cancellationToken: ct));
        return rows.Select(ParaResumo).ToList();
    }

    public async Task<WhatsAppDisparoDetalheDto?> ObterDisparoAsync(
        Guid publicId,
        CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        var resumo = await connection.QuerySingleOrDefaultAsync<DisparoResumoRow>(new CommandDefinition(
            QueryResumo + " AND d.public_id = @PublicId;",
            new { PublicId = publicId },
            cancellationToken: ct));
        if (resumo is null) return null;

        const string queryDestinatarios = """
            SELECT
                n.public_id AS NegocioPublicId,
                dd.nome AS Nome,
                dd.numero AS Numero,
                dd.mensagem AS Mensagem,
                dd.status AS Status,
                dd.erro AS Erro
            FROM crm.whatsapp_disparo_destinatario dd
            LEFT JOIN crm.negocio n ON n.id = dd.negocio_id
            INNER JOIN crm.whatsapp_disparo d ON d.id = dd.disparo_id
            WHERE d.public_id = @PublicId
            ORDER BY dd.id;
            """;
        var destinatarios = await connection.QueryAsync<WhatsAppDisparoDestinatarioDto>(new CommandDefinition(
            queryDestinatarios,
            new { PublicId = publicId },
            cancellationToken: ct));
        return new WhatsAppDisparoDetalheDto(ParaResumo(resumo), destinatarios.AsList());
    }

    private async Task AtualizarResultadoAsync(
        NpgsqlConnection connection,
        long disparoId,
        string status,
        SisnetsulDisparoResultado resultado,
        IReadOnlyList<WhatsAppDestinatarioPreparado> destinatarios,
        long usuarioId,
        string canal,
        DateTime envioIniciadoEm,
        bool individual,
        string? numeroIndividual,
        CancellationToken ct)
    {
        await using var transaction = await connection.BeginTransactionAsync(ct);
        try
        {
            const string atualizarDisparo = """
                UPDATE crm.whatsapp_disparo
                SET status = @Status,
                    campanha_id_externo = @CampanhaId,
                    http_status_fornecedor = @HttpStatusFornecedor,
                    mensagem_retorno = CASE WHEN @Sucesso THEN @Mensagem ELSE NULL END,
                    erro = CASE WHEN @Sucesso THEN NULL ELSE @Mensagem END,
                    concluido_em = now()
                WHERE id = @DisparoId;

                UPDATE crm.whatsapp_disparo_destinatario
                SET status = @StatusDestinatario,
                    erro = CASE WHEN @Sucesso THEN NULL ELSE @Mensagem END
                WHERE disparo_id = @DisparoId
                  AND status = 'pendente';
                """;
            await connection.ExecuteAsync(new CommandDefinition(
                atualizarDisparo,
                new
                {
                    DisparoId = disparoId,
                    Status = status,
                    resultado.CampanhaId,
                    resultado.HttpStatusFornecedor,
                    resultado.Mensagem,
                    resultado.Sucesso,
                    StatusDestinatario = status,
                },
                transaction,
                cancellationToken: ct));

            if (resultado.Sucesso || numeroIndividual is not null)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    CicloCobranca.BloquearViradaSql, transaction: transaction, cancellationToken: ct));
                var negocioIds = destinatarios
                    .SelectMany(destinatario => destinatario.NegocioIdsRelacionados)
                    .Distinct()
                    .ToArray();
                await connection.ExecuteAsync(new CommandDefinition(
                    individual ? InserirAtividadesIndividuaisSql : InserirAtividadesSql,
                    new
                    {
                        UsuarioId = usuarioId,
                        NegocioIds = negocioIds,
                        Titulo = resultado.Sucesso ? "Mensagem inicial enviada"
                            : resultado.ResultadoIncerto ? "Envio inicial de WhatsApp sem confirmação"
                            : "Envio inicial de WhatsApp rejeitado",
                        Descricao = numeroIndividual is not null
                            ? $"WhatsApp +{numeroIndividual}. {resultado.Mensagem}"
                            : resultado.CampanhaId is null
                                ? "Mensagem inicial aceita pela Sisnetsul."
                                : $"Mensagem inicial aceita pela Sisnetsul. Campanha {resultado.CampanhaId}.",
                    },
                    transaction,
                    cancellationToken: ct));

                if (resultado.Sucesso)
                {
                    // Uma mensagem de outro mês não pode limpar alertas atuais do mesmo telefone.
                    if (!individual || await connection.QuerySingleAsync<bool>(new CommandDefinition($"""
                        SELECT EXISTS (SELECT 1 FROM crm.negocio n WHERE n.id = ANY(@negocioIds) AND {CicloCobranca.Operavel("n")});
                        """, new { negocioIds }, transaction, cancellationToken: ct)))
                        await SisnetsulAlertas.RegistrarEnviosAsync(connection, transaction, canal,
                            destinatarios.Select(destinatario => destinatario.Numero), envioIniciadoEm, ct);

                    var negociosMovidos = await MoverParaContatoEmAndamentoAsync(
                        connection,
                        transaction,
                        negocioIds,
                        individual,
                        usuarioId,
                        ct);

                    _logger.LogInformation(
                        "{Total} negócio(s) movido(s) automaticamente para Contato em Andamento após o disparo WhatsApp {DisparoId}.",
                        negociosMovidos,
                        disparoId);
                }
            }

            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    internal static readonly string InserirAtividadesSql = SqlAtividades(individual: false);
    internal static readonly string InserirAtividadesIndividuaisSql = SqlAtividades(individual: true);

    private static string FiltroDisparo(bool individual) => individual
        ? $"NOT {NegociosConsulta.NegocioOcultoSql}"
        : $"NOT n.ocultado_manualmente AND {CicloCobranca.Operavel("n")}";

    private static string SqlAtividades(bool individual) => $"""
        INSERT INTO crm.atividade (negocio_id, usuario_id, tipo, titulo, descricao)
        SELECT n.id, @UsuarioId, 'whatsapp', @Titulo, @Descricao
        FROM crm.negocio n
        JOIN crm.negocio_etapa etapa ON etapa.id = n.etapa_id
        WHERE n.ativo AND n.deleted_at IS NULL AND {FiltroDisparo(individual)}
          AND (
              n.id = ANY(@NegocioIds)
              OR (etapa.classificacao = 'aberta' AND EXISTS (
                  SELECT 1 FROM crm.negocio origem
                  WHERE origem.id = ANY(@NegocioIds) AND origem.cliente_id = n.cliente_id
                    AND origem.ativo AND origem.deleted_at IS NULL AND NOT origem.ocultado_manualmente
                    AND {(individual ? CicloCobranca.MesmoCiclo("n", "origem") : CicloCobranca.Operavel("origem"))}
              ))
          );
        """;

    private static async Task<int> MoverParaContatoEmAndamentoAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IReadOnlyList<long> negocioIds,
        bool individual,
        long usuarioId,
        CancellationToken ct)
    {
        const string buscarEtapa = """
            SELECT id
            FROM crm.negocio_etapa
            WHERE codigo = 'contato_em_andamento'
              AND ativo = true
            LIMIT 1;
            """;
        var etapaDestinoId = await connection.QuerySingleOrDefaultAsync<long?>(new CommandDefinition(
            buscarEtapa,
            transaction: transaction,
            cancellationToken: ct));
        if (etapaDestinoId is null)
            throw new InvalidOperationException("A etapa Contato em Andamento não está disponível.");

        var moverNegocios = $"""
            WITH negocios_anteriores AS MATERIALIZED (
                SELECT n.id, n.etapa_id
                FROM crm.negocio n
                WHERE n.id = ANY(@NegocioIds)
                  AND {FiltroDisparo(individual)}
                  AND n.ativo = true
                  AND n.deleted_at IS NULL
                  AND n.etapa_id = (
                      SELECT id
                      FROM crm.negocio_etapa
                      WHERE codigo = 'nova_posicao'
                  )
                FOR UPDATE
            ),
            negocios_atualizados AS (
                UPDATE crm.negocio n
                SET etapa_id = @EtapaDestinoId,
                    updated_at = now()
                FROM negocios_anteriores anterior
                WHERE n.id = anterior.id
                RETURNING n.id
            )
            INSERT INTO crm.negocio_historico (
                negocio_id,
                usuario_id,
                tipo_evento,
                descricao,
                etapa_anterior_id,
                etapa_nova_id)
            SELECT
                anterior.id,
                @UsuarioId,
                'mudanca_etapa',
                'Movido automaticamente para "Contato em Andamento" após envio de WhatsApp.',
                anterior.etapa_id,
                @EtapaDestinoId
            FROM negocios_anteriores anterior
            INNER JOIN negocios_atualizados atualizado ON atualizado.id = anterior.id;
            """;
        return await connection.ExecuteAsync(new CommandDefinition(
            moverNegocios,
            new
            {
                NegocioIds = negocioIds.ToArray(),
                EtapaDestinoId = etapaDestinoId.Value,
                UsuarioId = usuarioId,
            },
            transaction,
            cancellationToken: ct));
    }

    private static Guid[] ValidarNegocios(IReadOnlyList<Guid>? negocioIds)
    {
        if (negocioIds is null || negocioIds.Count == 0)
            throw new ArgumentException("Selecione pelo menos um negócio.");

        var ids = negocioIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
            throw new ArgumentException("Os negócios selecionados são inválidos.");
        if (ids.Length > 5000)
            throw new ArgumentException("Cada disparo pode conter no máximo 5.000 negócios.");
        return ids;
    }

    private static async Task ValidarNegociosVisiveisAsync(
        NpgsqlConnection connection, Guid[] ids, CriarDisparoWhatsAppRequest request, CancellationToken ct)
    {
        if (await NegociosConsulta.TemNegocioOcultoAsync(connection, ids, ct))
            throw new InvalidOperationException(EhIndividual(request)
                ? NegociosConsulta.MotivoNegocioOculto
                : NegociosConsulta.MotivoSelecaoComOcultos);
    }

    private static async Task<(WhatsAppTemplateDto Template, PreparacaoDestinatarios Preparacao)> PrepararDisparoAsync(
        NpgsqlConnection connection,
        WhatsAppConfiguracaoInterna configuracao,
        Guid[] ids,
        CriarDisparoWhatsAppRequest request,
        string usuarioNome,
        bool paraEnvio,
        CancellationToken ct)
    {
        var modelo = await WhatsAppCatalogoTemplates.ResolverAsync(connection, configuracao, request.TemplateId, ct);
        var template = WhatsAppDePara.Aplicar(await WhatsAppMapeamentosStore.DescreverAsync(connection, modelo, ct));
        var estipulantes = FiltroEstipulantes.Normalizar(request.Estipulantes, request.Estipulante);
        var individual = EhIndividual(request) && ids.Length == 1;
        var query = $"""
            SELECT
                n.id AS NegocioId,
                n.public_id AS NegocioPublicId,
                n.cliente_id AS ClienteId,
                n.competencia_mes AS CompetenciaMes,
                n.competencia_ano AS CompetenciaAno,
                n.origem AS Origem,
                n.valor AS Valor,
                n.data_vencimento::timestamp AS Vencimento,
                n.referencia AS Referencia,
                op.nome AS Responsavel,
                e.classificacao = 'aberta' AS Aberto,
                p.nome AS Nome,
                (
                    SELECT pc.valor
                    FROM core.pessoa_contato pc
                    WHERE pc.pessoa_id = cl.pessoa_id
                      AND UPPER(pc.tipo_contato) IN ('CELULAR', 'TELEFONE')
                      AND pc.ativo = true
                      AND NULLIF(BTRIM(pc.valor), '') IS NOT NULL
                    ORDER BY
                      pc.principal DESC,
                      CASE UPPER(pc.tipo_contato) WHEN 'CELULAR' THEN 0 ELSE 1 END,
                      pc.id
                    LIMIT 1
                ) AS Telefone
            FROM crm.negocio n
            INNER JOIN crm.negocio_etapa e ON e.id = n.etapa_id
            LEFT JOIN seguranca.usuario op ON op.id = n.operador_id
            INNER JOIN cadastro.cliente cl ON cl.id = n.cliente_id
            INNER JOIN core.pessoa p ON p.id = cl.pessoa_id
            WHERE n.public_id = ANY(@Ids)
              AND {FiltroDisparo(individual)}
              AND n.ativo = true
              AND n.deleted_at IS NULL
              {FiltroEstipulantes.Sql}
            ORDER BY n.competencia_ano, n.competencia_mes, n.id;
            """;
        var rows = (await connection.QueryAsync<NegocioWhatsAppRow>(new CommandDefinition(
            query,
            new { Ids = ids, Estipulantes = estipulantes },
            cancellationToken: ct))).AsList();
        IReadOnlyList<NegocioWhatsAppRow> outrosNegocios = [];
        if (individual && rows.Count > 0 &&
            template.Variaveis.Any(variavel => (variavel.Fonte ?? variavel.CampoPadrao) is
                WhatsAppTemplateMensagem.Parcela or WhatsAppTemplateMensagem.Seguro or WhatsAppDePara.TodasCompetencias or WhatsAppDePara.ValorTotal))
        {
            var queryOutros = $"""
                SELECT n.cliente_id AS ClienteId,
                       n.competencia_mes AS CompetenciaMes,
                       n.competencia_ano AS CompetenciaAno,
                       n.origem AS Origem,
                       n.valor AS Valor,
                       true AS Aberto
                FROM crm.negocio n
                INNER JOIN crm.negocio_etapa etapa ON etapa.id = n.etapa_id
                WHERE n.cliente_id = ANY(@Clientes)
                  AND {NegociosConsulta.ParcelaAbertaVisivelSql}
                  AND EXISTS (SELECT 1 FROM crm.negocio origem
                      WHERE origem.public_id = ANY(@Ids) AND {CicloCobranca.MesmoCiclo("n", "origem")})
                  AND NOT (n.public_id = ANY(@Ids))
                  {FiltroEstipulantes.Sql}
                ORDER BY n.competencia_ano, n.competencia_mes, n.id;
                """;
            outrosNegocios = (await connection.QueryAsync<NegocioWhatsAppRow>(new CommandDefinition(
                queryOutros, new { Clientes = rows.Select(row => row.ClienteId).Distinct().ToArray(), Ids = ids, Estipulantes = estipulantes },
                cancellationToken: ct))).AsList();
        }

        IReadOnlyList<WhatsAppTelefoneDto>? telefones = null;
        IReadOnlyList<string>? numeros = null;
        if (request.Telefones is { } selecao)
        {
            telefones = rows.Count == 1 ? await ListarTelefonesAsync(connection, rows[0].ClienteId, ct) : [];
            numeros = ResolverTelefonesSelecionados(telefones, selecao);
        }

        var idsNoRecorte = FiltroEstipulantes.IdsDoRecorte(estipulantes, ids, rows.Select(row => row.NegocioPublicId));
        var preparacao = PrepararDestinatarios(
            idsNoRecorte, rows, template, request, usuarioNome, configuracao.SeguroPadrao, paraEnvio, outrosNegocios, numeros);
        return (template, preparacao with { Telefones = telefones });
    }

    internal static PreparacaoDestinatarios PrepararDestinatarios(
        Guid[] ids,
        IReadOnlyList<NegocioWhatsAppRow> rows,
        WhatsAppTemplateDto template,
        CriarDisparoWhatsAppRequest request,
        string usuarioNome,
        string seguroPadrao,
        bool paraEnvio,
        IReadOnlyList<NegocioWhatsAppRow>? outrosNegocios = null,
        IReadOnlyList<string>? numerosSelecionados = null)
    {
        var encontrados = rows.Select(row => row.NegocioPublicId).ToHashSet();
        var excluidos = ids
            .Where(id => !encontrados.Contains(id))
            .Select(id => new DestinatarioExcluido(0, id, "Negócio não encontrado", null, "Negócio não encontrado ou inativo."))
            .ToList();

        var porNumero = new Dictionary<string, List<NegocioWhatsAppRow>>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (numerosSelecionados is not null)
            {
                foreach (var selecionado in numerosSelecionados)
                    porNumero.Add(selecionado, [row]);
                continue;
            }

            var numero = TelefoneBrasileiro.Normalizar(row.Telefone);
            if (numero is null)
            {
                excluidos.Add(new DestinatarioExcluido(
                    row.NegocioId,
                    row.NegocioPublicId,
                    row.Nome,
                    row.Telefone,
                    "Telefone ausente ou inválido."));
                continue;
            }

            if (!porNumero.TryGetValue(numero, out var negociosDoNumero))
            {
                negociosDoNumero = [];
                porNumero[numero] = negociosDoNumero;
            }
            negociosDoNumero.Add(row);
        }

        if (numerosSelecionados is null && porNumero.Count > 1)
        {
            if (request.Variaveis is { Count: > 0 } || request.Parcela is not null || request.Seguro is not null)
                throw new ArgumentException("Em envios para mais de um destinatário, os campos da mensagem são preenchidos automaticamente e não podem ser alterados.");

            // A prévia ainda informa quantos números ficaram aptos para o seletor poder bloquear o modelo.
            if (paraEnvio && template.Variaveis.Any(variavel => string.IsNullOrWhiteSpace(variavel.Fonte ?? variavel.CampoPadrao)))
                throw new ArgumentException("Este modelo tem variável sem preenchimento automático. Use-o apenas no envio individual.");
        }

        if (paraEnvio && numerosSelecionados is null
            && (porNumero.Count > 1 || string.Equals(request.Tipo, "massa", StringComparison.OrdinalIgnoreCase)) &&
            template.BloqueioMassa is { } bloqueioMassa)
            throw new ArgumentException(bloqueioMassa);

        var (parcela, seguro) = ValidarSobrescritas(request.Parcela, request.Seguro);
        var sobrescritas = WhatsAppTemplateMensagem.ValidarSobrescritas(template, request.Variaveis);
        var destinatarios = new List<WhatsAppDestinatarioPreparado>();
        var variaveisPendentes = new HashSet<string>(StringComparer.Ordinal);
        var outrosPorCliente = (EhIndividual(request) ? outrosNegocios ?? [] : []).ToLookup(row => row.ClienteId);
        var cultura = CultureInfo.GetCultureInfo("pt-BR");
        foreach (var (numero, negociosDoNumero) in porNumero)
        {
            var principal = negociosDoNumero[0];
            // Um número compartilhado não deve misturar parcelas de clientes diferentes na mesma mensagem.
            var negociosDoCliente = negociosDoNumero.Where(row => row.ClienteId == principal.ClienteId)
                .Concat(outrosPorCliente[principal.ClienteId]).ToArray();
            var emAberto = negociosDoCliente.Where(row => row.Aberto).ToArray();
            var dados = new WhatsAppTemplateDados(principal.Nome, usuarioNome,
                parcela ?? WhatsAppDadosCobranca.FormatarParcelas(negociosDoCliente.Select(row => (row.CompetenciaMes, row.CompetenciaAno))),
                seguro ?? WhatsAppDadosCobranca.FormatarSeguro(negociosDoCliente.Select(row => row.Origem), seguroPadrao),
                Competencia: parcela ?? WhatsAppDadosCobranca.FormatarParcelas([(principal.CompetenciaMes, principal.CompetenciaAno)]),
                TodasCompetencias: parcela ?? WhatsAppDadosCobranca.FormatarParcelas(emAberto.Select(row => (row.CompetenciaMes, row.CompetenciaAno))),
                ValorParcela: principal.Valor.ToString("C", cultura),
                ValorTotal: emAberto.Length == 0 ? "" : emAberto.Sum(row => row.Valor).ToString("C", cultura),
                DataVencimento: principal.Vencimento?.ToString("dd/MM/yyyy", cultura) ?? "",
                Referencia: principal.Referencia ?? "", Responsavel: principal.Responsavel ?? "");
            var (mensagem, variaveis) = WhatsAppTemplateMensagem.Montar(template, dados, sobrescritas);
            foreach (var (chave, valor) in variaveis)
            {
                if (string.IsNullOrWhiteSpace(valor))
                    variaveisPendentes.Add(chave);
            }

            destinatarios.Add(new WhatsAppDestinatarioPreparado(
                principal.NegocioId,
                principal.NegocioPublicId,
                negociosDoNumero.Select(item => item.NegocioId).Distinct().ToArray(),
                principal.Nome,
                numero,
                mensagem,
                variaveis));

            foreach (var duplicado in negociosDoNumero.Skip(1))
            {
                excluidos.Add(new DestinatarioExcluido(
                    duplicado.NegocioId,
                    duplicado.NegocioPublicId,
                    duplicado.Nome,
                    numero,
                    "Telefone repetido na mesma campanha; será enviado apenas uma vez."));
            }
        }

        return new PreparacaoDestinatarios(numerosSelecionados?.Count ?? ids.Length, destinatarios, excluidos, variaveisPendentes.Order().ToArray());
    }

    private static bool EhIndividual(CriarDisparoWhatsAppRequest request) =>
        string.Equals(request.Tipo, "individual", StringComparison.OrdinalIgnoreCase);

    internal static (string? Parcela, string? Seguro) ValidarSobrescritas(string? parcela, string? seguro)
    {
        parcela = TextoOpcional(parcela);
        seguro = TextoOpcional(seguro);
        if (parcela?.Length > WhatsAppDadosCobranca.LimiteParcela)
            throw new ArgumentException($"A parcela deve ter no máximo {WhatsAppDadosCobranca.LimiteParcela} caracteres.");
        if (seguro?.Length > 150)
            throw new ArgumentException("O seguro deve ter no máximo 150 caracteres.");
        return (parcela, seguro);
    }

    private static WhatsAppPreviewDto ParaPreview(PreparacaoDestinatarios preparacao, WhatsAppTemplateDto template)
    {
        var chaveParcela = template.Variaveis.FirstOrDefault(v => (v.Fonte ?? v.CampoPadrao) is WhatsAppTemplateMensagem.Parcela or WhatsAppDePara.Competencia or WhatsAppDePara.TodasCompetencias)?.Chave;
        var chaveSeguro = template.Variaveis.FirstOrDefault(v => (v.Fonte ?? v.CampoPadrao) == WhatsAppTemplateMensagem.Seguro)?.Chave;
        return new(
            preparacao.TotalSelecionados,
            preparacao.Destinatarios.Count,
            preparacao.Excluidos.Count,
            preparacao.Destinatarios.Select(item => new WhatsAppPreviewDestinatarioDto(
                item.NegocioPublicId,
                item.Nome,
                item.Numero,
                item.Mensagem,
                chaveParcela is null ? string.Empty : item.Variaveis[chaveParcela],
                chaveSeguro is null ? string.Empty : item.Variaveis[chaveSeguro],
                item.Variaveis)).ToList(),
            preparacao.Excluidos.Select(item => new WhatsAppPreviewExcluidoDto(
                item.NegocioPublicId,
                item.Nome,
                item.Numero,
                item.Motivo)).ToList(),
            template.Cabecalho is null ? template.Corpo : $"{template.Cabecalho}\n\n{template.Corpo}",
            template,
            preparacao.VariaveisPendentes,
            preparacao.Telefones);
    }

    private async Task<WhatsAppConfiguracaoInterna> CarregarConfiguracaoAsync(
        NpgsqlConnection connection,
        CancellationToken ct) =>
        await CarregarConfiguracaoAsync(connection, null, ct);

    private static async Task<WhatsAppConfiguracaoInterna> CarregarConfiguracaoAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        CancellationToken ct) =>
        await BuscarConfiguracaoAtivaAsync(connection, transaction, ct)
        ?? throw new InvalidOperationException("A integração WhatsApp/Sisnetsul não está configurada.");

    internal static async Task<WhatsAppConfiguracaoInterna?> BuscarConfiguracaoAtivaAsync(
        NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken ct, bool bloquear = false)
    {
        const string query = """
            SELECT
                i.id AS IntegracaoId,
                i.public_id AS PublicId,
                i.nome AS Nome,
                i.fornecedor AS Fornecedor,
                i.base_url AS BaseUrl,
                i.endpoint_disparo AS EndpointDisparo,
                w.canal AS Canal,
                w.template_padrao AS TemplatePadrao,
                w.template_language AS TemplateLanguage,
                w.mensagem_template AS MensagemTemplate,
                w.seguro_padrao AS SeguroPadrao,
                w.abrir_atendimento AS AbrirAtendimento,
                w.fila_disparo AS FilaDisparo,
                w.agente_disparo AS AgenteDisparo,
                w.timeout_segundos AS TimeoutSegundos,
                i.atualizado_em AS AtualizadoEm,
                u.nome AS AtualizadoPor,
                w.fila_padrao_id AS FilaPadraoId,
                EXISTS (SELECT 1 FROM crm.sisnetsul_sincronizacao s WHERE s.canal = w.canal) AS CanalSincronizado
            FROM crm.integracao i
            INNER JOIN crm.integracao_whatsapp_configuracao w ON w.integracao_id = i.id
            LEFT JOIN seguranca.usuario u ON u.id = i.atualizado_por
            WHERE i.codigo = 'sisnetsul_whatsapp'
              AND i.ativo = true
            LIMIT 1
            """;
        return await connection.QuerySingleOrDefaultAsync<WhatsAppConfiguracaoInterna>(new CommandDefinition(
            bloquear ? query + " FOR UPDATE OF i, w" : query,
            transaction: transaction,
            cancellationToken: ct));
    }

    private WhatsAppConfiguracaoDto ParaDto(WhatsAppConfiguracaoInterna configuracao) => new(
        configuracao.PublicId,
        configuracao.Nome,
        configuracao.Fornecedor,
        configuracao.BaseUrl,
        configuracao.EndpointDisparo,
        configuracao.Canal,
        configuracao.TemplatePadrao,
        configuracao.TemplateLanguage,
        configuracao.MensagemTemplate,
        configuracao.SeguroPadrao,
        configuracao.AbrirAtendimento,
        configuracao.FilaDisparo,
        configuracao.AgenteDisparo,
        configuracao.TimeoutSegundos,
        !string.IsNullOrWhiteSpace(_configuration["Integracoes:Sisnetsul:ApiKey"]),
        configuracao.AtualizadoEm,
        configuracao.AtualizadoPor,
        configuracao.FilaPadraoId);

    private static void ValidarConfiguracao(AtualizarWhatsAppConfiguracaoRequest request)
    {
        if (!Uri.TryCreate(request.BaseUrl?.Trim(), UriKind.Absolute, out var baseUri)
            || !string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Informe um endereço base HTTPS válido.");
        if (string.IsNullOrWhiteSpace(baseUri.Host))
            throw new ArgumentException("O endereço base deve possuir um domínio válido.");
        if (string.IsNullOrWhiteSpace(request.EndpointDisparo))
            throw new ArgumentException("Informe o endpoint de disparo.");
        if (SomenteDigitos(request.Canal).Length < 10)
            throw new ArgumentException("Informe um canal oficial válido.");
        if (string.IsNullOrWhiteSpace(request.TemplatePadrao))
            throw new ArgumentException("Informe o template padrão.");
        if (string.IsNullOrWhiteSpace(request.TemplateLanguage))
            throw new ArgumentException("Informe o idioma do template.");
        if (string.IsNullOrWhiteSpace(request.MensagemTemplate))
            throw new ArgumentException("Informe o texto usado para registrar a mensagem.");
        if (string.IsNullOrWhiteSpace(request.SeguroPadrao))
            throw new ArgumentException("Informe o seguro padrão da terceira variável do template.");
        if (request.TimeoutSegundos is < 5 or > 120)
            throw new ArgumentException("O timeout deve ficar entre 5 e 120 segundos.");
    }

    private static string NormalizarEndpoint(string endpoint) => "/" + endpoint.Trim().TrimStart('/');
    private static string? TextoOpcional(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
    private static string SomenteDigitos(string? valor) => DigitosRegex().Replace(valor ?? string.Empty, string.Empty);

    private const string QueryResumo = """
        SELECT
            d.public_id AS PublicId,
            d.tipo AS Tipo,
            d.titulo AS Titulo,
            d.template AS Template,
            d.status AS Status,
            d.total_selecionados AS TotalSelecionados,
            d.total_destinatarios AS TotalDestinatarios,
            d.total_excluidos AS TotalExcluidos,
            d.endpoint_fornecedor AS EndpointFornecedor,
            d.http_status_fornecedor AS HttpStatusFornecedor,
            d.campanha_id_externo AS CampanhaIdExterno,
            d.mensagem_retorno AS MensagemRetorno,
            d.erro AS Erro,
            d.criado_em AS CriadoEm,
            d.concluido_em AS ConcluidoEm,
            COALESCE(u.nome, d.usuario_nome, 'Sistema') AS OperadorNome
        FROM crm.whatsapp_disparo d
        LEFT JOIN seguranca.usuario u ON u.id = d.usuario_id
        WHERE 1 = 1
        """;

    private static async Task<WhatsAppDisparoResumoDto> ObterResumoAsync(
        NpgsqlConnection connection,
        Guid publicId,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleAsync<DisparoResumoRow>(new CommandDefinition(
            QueryResumo + " AND d.public_id = @PublicId;",
            new { PublicId = publicId },
            cancellationToken: ct));
        return ParaResumo(row);
    }

    private static WhatsAppDisparoResumoDto ParaResumo(DisparoResumoRow row) => new(
        row.PublicId,
        row.Tipo,
        row.Titulo,
        row.Template,
        row.Status,
        row.TotalSelecionados,
        row.TotalDestinatarios,
        row.TotalExcluidos,
        IntegracaoHttp.UrlSegura(Uri.TryCreate(row.EndpointFornecedor, UriKind.Absolute, out var uri) ? uri : null) ?? "",
        row.HttpStatusFornecedor,
        row.CampanhaIdExterno,
        row.MensagemRetorno,
        row.Erro,
        row.CriadoEm,
        row.ConcluidoEm,
        row.OperadorNome);

    [GeneratedRegex("\\D+")]
    private static partial Regex DigitosRegex();

    internal sealed class NegocioWhatsAppRow
    {
        public long NegocioId { get; init; }
        public long ClienteId { get; init; }
        public Guid NegocioPublicId { get; init; }
        public short CompetenciaMes { get; init; }
        public short CompetenciaAno { get; init; }
        public string? Origem { get; init; }
        public bool Aberto { get; init; }
        public decimal Valor { get; init; }
        public DateTime? Vencimento { get; init; }
        public string? Referencia { get; init; }
        public string? Responsavel { get; init; }
        public string Nome { get; init; } = string.Empty;
        public string? Telefone { get; init; }
    }

    private sealed class DisparoCriadoRow
    {
        public long Id { get; init; }
        public Guid PublicId { get; init; }
    }

    private sealed class DisparoResumoRow
    {
        public Guid PublicId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public string Titulo { get; init; } = string.Empty;
        public string Template { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public int TotalSelecionados { get; init; }
        public int TotalDestinatarios { get; init; }
        public int TotalExcluidos { get; init; }
        public string EndpointFornecedor { get; init; } = string.Empty;
        public int? HttpStatusFornecedor { get; init; }
        public long? CampanhaIdExterno { get; init; }
        public string? MensagemRetorno { get; init; }
        public string? Erro { get; init; }
        public DateTime CriadoEm { get; init; }
        public DateTime? ConcluidoEm { get; init; }
        public string OperadorNome { get; init; } = string.Empty;
    }

    internal sealed record DestinatarioExcluido(
        long NegocioId,
        Guid NegocioPublicId,
        string Nome,
        string? Numero,
        string Motivo);

    internal sealed record PreparacaoDestinatarios(
        int TotalSelecionados,
        IReadOnlyList<WhatsAppDestinatarioPreparado> Destinatarios,
        IReadOnlyList<DestinatarioExcluido> Excluidos,
        IReadOnlyList<string> VariaveisPendentes,
        IReadOnlyList<WhatsAppTelefoneDto>? Telefones = null);
}
