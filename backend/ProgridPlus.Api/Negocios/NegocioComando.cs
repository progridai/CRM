using System.Text;
using System.Globalization;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Negocios;

/// <summary>
/// Serviço de escrita do módulo Negócios.
/// Toda mutação de crm.negocio passa por aqui; este serviço escreve somente no schema crm.
/// </summary>
public sealed partial class NegocioComando
{
    private readonly string _connectionString;
    private readonly ILogger<NegocioComando> _logger;

    public NegocioComando(IConfiguration configuration, ILogger<NegocioComando> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing DefaultConnection string");
        _logger = logger;
    }

    // ─── Queries ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Resolve o cliente_id (cadastro.cliente.id) e o nome da pessoa a partir de
    /// core.pessoa.id. A FK em crm.negocio aponta para cadastro.cliente.id.
    /// </summary>
    private const string QueryResolverCliente = """
        SELECT
            cl.id       AS ClienteId,
            p.nome      AS NomeCliente
        FROM cadastro.cliente cl
        INNER JOIN core.pessoa p
            ON p.id = cl.pessoa_id
           AND p.deleted_at IS NULL
        WHERE cl.public_id = @clientePublicId
        LIMIT 1;
        """;

    private const string QueryResolverEtapa = """
        SELECT
            id      AS Id,
            nome    AS Nome,
            codigo  AS Codigo
        FROM crm.negocio_etapa
        WHERE public_id = @publicId
          AND ativo = true
        LIMIT 1;
        """;

    private const string QueryInserirNegocio = """
        INSERT INTO crm.negocio (
            cliente_id,
            etapa_id,
            operador_id,
            referencia,
            valor,
            competencia_ano,
            competencia_mes,
            competencia_int,
            data_vencimento,
            origem,
            notas
        )
        VALUES (
            @clienteId,
            @etapaId,
            @operadorId,
            @referencia,
            @valor,
            @competenciaAno,
            @competenciaMes,
            @competenciaInt,
            @dataVencimento,
            @origem,
            @notas
        )
        RETURNING id AS Id, public_id AS PublicId;
        """;

    private const string QueryInserirHistorico = """
        INSERT INTO crm.negocio_historico (
            negocio_id,
            usuario_id,
            tipo_evento,
            descricao,
            etapa_nova_id
        )
        VALUES (
            @negocioId,
            @usuarioId,
            'criado',
            @descricao,
            @etapaId
        );
        """;

    private const string QueryResolverNegocio = """
        SELECT
            id          AS Id,
            public_id   AS PublicId,
            etapa_id    AS EtapaId
        FROM crm.negocio
        WHERE public_id = @negocioPublicId
          AND ativo = true
          AND deleted_at IS NULL
        LIMIT 1;
        """;

    private const string QueryResolverEtapaPorId = """
        SELECT
            id      AS Id,
            nome    AS Nome,
            codigo  AS Codigo
        FROM crm.negocio_etapa
        WHERE id = @id
        LIMIT 1;
        """;

    private const string QueryAtualizarEtapaNegocio = """
        UPDATE crm.negocio
        SET etapa_id = @novaEtapaId,
            updated_at = now()
        WHERE id = @negocioId;
        """;

    private const string QueryInserirHistoricoMudancaEtapa = """
        INSERT INTO crm.negocio_historico (
            negocio_id,
            usuario_id,
            tipo_evento,
            descricao,
            etapa_anterior_id,
            etapa_nova_id
        )
        VALUES (
            @negocioId,
            @usuarioId,
            'mudanca_etapa',
            @descricao,
            @etapaAnteriorId,
            @novaEtapaId
        );
        """;

    // ─── Método público ─────────────────────────────────────────────────────────

    /// <summary>
    /// Cria um negócio na base e registra o evento de criação no histórico.
    /// Executa tudo em uma única transação.
    /// </summary>
    /// <param name="cmd">Dados de criação validados pelo controller.</param>
    /// <param name="usuarioLogadoId">ID do usuário autenticado (de HttpContext.Items).</param>
    /// <param name="ct">CancellationToken da request.</param>
    /// <returns>DTO com dados básicos do negócio criado.</returns>
    /// <exception cref="InvalidOperationException">Cliente ou etapa não encontrados.</exception>
    /// <exception cref="ArgumentException">Dados inválidos no command.</exception>
    public async Task<NegocioCriadoDto> CriarAsync(
        CriarNegocioCommand cmd,
        long usuarioLogadoId,
        CancellationToken ct = default)
    {
        // ── Validações de domínio ──────────────────────────────────────────────
        if (cmd.Valor <= 0)
            throw new ArgumentException("O valor do débito deve ser maior que zero.", nameof(cmd.Valor));

        if (cmd.DataVencimento.Year is < 2000 or > 2100)
            throw new ArgumentException("Data de Vencimento inválida.", nameof(cmd.DataVencimento));

        if (!CicloCobranca.TentarLerMes(cmd.MesCobranca, out var mesCobranca) || mesCobranca is { Year: < 2000 or > 2100 })
            throw new ArgumentException("Informe um mês de cobrança válido no formato AAAA-MM.");

        var competenciaAno = mesCobranca?.Year ?? cmd.CompetenciaAno;
        var competenciaMes = mesCobranca?.Month ?? cmd.CompetenciaMes;
        if (competenciaAno is < 2000 or > 2100 || competenciaMes is < 1 or > 12)
            throw new ArgumentException("Competência inválida.");

        if (cmd.Origem is not null && cmd.Origem.Length > 150)
            throw new ArgumentException("Origem não pode exceder 150 caracteres.", nameof(cmd.Origem));

        if (cmd.Referencia is not null && cmd.Referencia.Length > 50)
            throw new ArgumentException("Referência não pode exceder 50 caracteres.", nameof(cmd.Referencia));

        // Operador: usa o usuário logado se não informado
        var operadorId = cmd.OperadorId ?? usuarioLogadoId;

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        try
        {
            // ── 1. Resolver cliente ────────────────────────────────────────────
            var clienteRow = await conn.QuerySingleOrDefaultAsync<ClienteRow>(
                new CommandDefinition(
                    QueryResolverCliente,
                    new { clientePublicId = cmd.ClientePublicId },
                    transaction: tx,
                    cancellationToken: ct));

            if (clienteRow is null)
                throw new InvalidOperationException(
                    $"Cliente não encontrado para public_id={cmd.ClientePublicId}.");

            // ── 2. Resolver etapa ──────────────────────────────────────────────
            var etapaRow = await conn.QuerySingleOrDefaultAsync<EtapaRow>(
                new CommandDefinition(
                    QueryResolverEtapa,
                    new { publicId = cmd.EtapaPublicId },
                    transaction: tx,
                    cancellationToken: ct));

            if (etapaRow is null)
                throw new InvalidOperationException(
                    $"Etapa não encontrada ou inativa: {cmd.EtapaPublicId}.");

            if (mesCobranca is not null)
            {
                var mesImportado = await conn.QuerySingleAsync<bool>(new CommandDefinition($"""
                    SELECT EXISTS (SELECT 1 {CicloCobranca.MesesImportadosSql}
                        AND o.ano_cobranca = @competenciaAno AND o.mes_cobranca = @competenciaMes);
                    """, new { competenciaAno, competenciaMes }, tx, cancellationToken: ct));
                if (!mesImportado)
                    throw new ArgumentException("Selecione um mês de cobrança que já tenha sido importado.");
            }

            // ── 3. Inserir negócio ─────────────────────────────────────────────
            var competenciaInt = competenciaAno * 100 + competenciaMes;

            var negocioRow = await conn.QuerySingleAsync<NegocioRow>(
                new CommandDefinition(
                    QueryInserirNegocio,
                    new
                    {
                        clienteId     = clienteRow.ClienteId,
                        etapaId       = etapaRow.Id,
                        operadorId,
                        referencia    = cmd.Referencia?.Trim(),
                        valor         = cmd.Valor,
                        competenciaAno,
                        competenciaMes,
                        competenciaInt,
                        dataVencimento = cmd.DataVencimento,
                        origem        = string.IsNullOrWhiteSpace(cmd.Origem) ? "Manual" : cmd.Origem.Trim(),
                        notas         = string.IsNullOrWhiteSpace(cmd.Notas)  ? null : cmd.Notas.Trim()
                    },
                    transaction: tx,
                    cancellationToken: ct));

            // ── 4. Registrar histórico de criação ──────────────────────────────
            await conn.ExecuteAsync(
                new CommandDefinition(
                    QueryInserirHistorico,
                    new
                    {
                        negocioId = negocioRow.Id,
                        usuarioId = usuarioLogadoId,
                        descricao = $"Negócio criado na etapa \"{etapaRow.Nome}\".",
                        etapaId   = etapaRow.Id
                    },
                    transaction: tx,
                    cancellationToken: ct));

            if (mesCobranca is not null)
                await conn.ExecuteAsync(new CommandDefinition("""
                    WITH cadastro AS (
                        INSERT INTO crm.importacao_operacao (
                            tipo_operacao, mes_cobranca, ano_cobranca, usuario_id,
                            quantidade_registros, quantidade_inseridos, valor_total, resultado, mensagem
                        )
                        VALUES ('CADASTRO_MANUAL', @competenciaMes, @competenciaAno, @usuarioLogadoId,
                            1, 1, @Valor, 'SUCESSO', 'Negócio criado manualmente.')
                        RETURNING id
                    )
                    INSERT INTO crm.importacao_negocio (importacao_operacao_id, negocio_id, aba, linha)
                    SELECT id, @NegocioId, 'Cadastro manual', 1 FROM cadastro;
                    """, new { competenciaMes, competenciaAno, usuarioLogadoId, cmd.Valor, NegocioId = negocioRow.Id },
                    tx, cancellationToken: ct));

            await tx.CommitAsync(ct);

            _logger.LogInformation(
                "Negócio criado: public_id={PublicId}, cliente_id={ClienteId}, etapa={Etapa}, operador={Operador}.",
                negocioRow.PublicId, clienteRow.ClienteId, etapaRow.Codigo, operadorId);

            return new NegocioCriadoDto(
                PublicId:       negocioRow.PublicId,
                NomeCliente:    clienteRow.NomeCliente ?? string.Empty,
                EtapaNome:      etapaRow.Nome,
                EtapaCodigo:    etapaRow.Codigo,
                Valor:          cmd.Valor,
                CompetenciaMes: competenciaMes,
                CompetenciaAno: competenciaAno);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Altera a etapa de um negócio no Kanban e registra a mudança no histórico.
    /// </summary>
    public async Task MoverEtapaAsync(
        Guid negocioPublicId,
        Guid novaEtapaPublicId,
        long usuarioLogadoId,
        CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        try
        {
            await conn.ExecuteAsync(new CommandDefinition(
                CicloCobranca.BloquearViradaSql, transaction: tx, cancellationToken: ct));

            // 1. Resolver Negócio
            var negocio = await conn.QuerySingleOrDefaultAsync<NegocioBaseRow>(
                new CommandDefinition(
                    QueryResolverNegocio,
                    new { negocioPublicId },
                    transaction: tx,
                    cancellationToken: ct));

            if (negocio is null)
                throw new InvalidOperationException($"Negócio não encontrado ou inativo: {negocioPublicId}.");

            // 2. Resolver Nova Etapa
            var novaEtapa = await conn.QuerySingleOrDefaultAsync<EtapaRow>(
                new CommandDefinition(
                    QueryResolverEtapa,
                    new { publicId = novaEtapaPublicId },
                    transaction: tx,
                    cancellationToken: ct));

            if (novaEtapa is null)
                throw new InvalidOperationException($"Etapa destino não encontrada ou inativa: {novaEtapaPublicId}.");

            if (negocio.EtapaId == novaEtapa.Id)
            {
                // Já está na mesma etapa, não faz nada
                await tx.RollbackAsync(ct);
                return;
            }

            // Opcional: resolver etapa anterior para montar a descrição
            var etapaAnterior = await conn.QuerySingleOrDefaultAsync<EtapaRow>(
                new CommandDefinition(
                    QueryResolverEtapaPorId,
                    new { id = negocio.EtapaId },
                    transaction: tx,
                    cancellationToken: ct));

            var nomeAnterior = etapaAnterior?.Nome ?? "Desconhecida";

            // 3. Atualizar etapa do negócio
            await conn.ExecuteAsync(
                new CommandDefinition(
                    QueryAtualizarEtapaNegocio,
                    new { novaEtapaId = novaEtapa.Id, negocioId = negocio.Id },
                    transaction: tx,
                    cancellationToken: ct));

            // 4. Inserir histórico
            await conn.ExecuteAsync(
                new CommandDefinition(
                    QueryInserirHistoricoMudancaEtapa,
                    new
                    {
                        negocioId = negocio.Id,
                        usuarioId = usuarioLogadoId,
                        descricao = $"Movido de \"{nomeAnterior}\" para \"{novaEtapa.Nome}\".",
                        etapaAnteriorId = negocio.EtapaId,
                        novaEtapaId = novaEtapa.Id
                    },
                    transaction: tx,
                    cancellationToken: ct));

            await tx.CommitAsync(ct);

            _logger.LogInformation(
                "Negócio {PublicId} movido da etapa {Antiga} para {Nova} pelo usuário {Usuario}.",
                negocioPublicId, negocio.EtapaId, novaEtapa.Id, usuarioLogadoId);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<bool> AlterarOperadorAsync(
        Guid negocioPublicId,
        long operadorId,
        long usuarioLogadoId,
        CancellationToken ct = default)
    {
        if (operadorId <= 0)
            throw new ArgumentException("Selecione um responsável ativo.");

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        // Serializa trocas concorrentes para que o histórico reflita a ordem das mudanças.
        var negocio = await conn.QuerySingleOrDefaultAsync<NegocioOperadorRow>(new CommandDefinition(
            """
            SELECT n.id AS Id, n.operador_id AS OperadorId,
                   COALESCE(NULLIF(BTRIM(u.nome), ''), NULLIF(BTRIM(u.username), '')) AS NomeOperador
            FROM crm.negocio n
            LEFT JOIN seguranca.usuario u ON u.id = n.operador_id
            WHERE n.public_id = @negocioPublicId AND n.ativo = true AND n.deleted_at IS NULL
            FOR UPDATE OF n;
            """,
            new { negocioPublicId }, transaction: tx, cancellationToken: ct));

        if (negocio is null)
            return false;

        var novoNome = await conn.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            """
            SELECT COALESCE(NULLIF(BTRIM(nome), ''), NULLIF(BTRIM(username), ''), 'Usuário ' || id::text)
            FROM seguranca.usuario
            WHERE id = @operadorId AND ativo = true;
            """,
            new { operadorId }, transaction: tx, cancellationToken: ct));

        if (novoNome is null)
            throw new ArgumentException("O responsável selecionado não existe ou está inativo.");

        if (negocio.OperadorId == operadorId)
            return true;

        await conn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE crm.negocio
            SET operador_id = @operadorId, updated_at = clock_timestamp()
            WHERE id = @negocioId;
            """,
            new { operadorId, negocioId = negocio.Id }, transaction: tx, cancellationToken: ct));

        var nomeAnterior = negocio.NomeOperador ?? (negocio.OperadorId is long anteriorId ? $"Usuário {anteriorId}" : "Sem responsável");
        await conn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em)
            VALUES (@negocioId, @usuarioId, 'operador_alterado', @descricao, clock_timestamp());
            """,
            new
            {
                negocioId = negocio.Id,
                usuarioId = usuarioLogadoId,
                descricao = $"Responsável alterado de {nomeAnterior} para {novoNome}."
            },
            transaction: tx, cancellationToken: ct));

        await tx.CommitAsync(ct);
        return true;
    }

    private sealed record NegocioOperadorRow(long Id, long? OperadorId, string? NomeOperador);

    public async Task<bool> AlterarValorAsync(
        Guid negocioPublicId,
        decimal valor,
        long usuarioLogadoId,
        CancellationToken ct = default)
    {
        var novoValor = NegocioValor.Normalizar(valor);

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var negocio = await conn.QuerySingleOrDefaultAsync<NegocioValorRow>(new CommandDefinition(
            """
            SELECT n.id AS Id, n.valor AS Valor
            FROM crm.negocio n
            WHERE n.public_id = @negocioPublicId AND n.ativo = true AND n.deleted_at IS NULL
            FOR UPDATE OF n;
            """,
            new { negocioPublicId }, transaction: tx, cancellationToken: ct));

        if (negocio is null)
            return false;

        if (negocio.Valor == novoValor)
            return true;

        await conn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE crm.negocio
            SET valor = @novoValor, updated_at = clock_timestamp()
            WHERE id = @negocioId;
            """,
            new { novoValor, negocioId = negocio.Id }, transaction: tx, cancellationToken: ct));

        var cultura = CultureInfo.GetCultureInfo("pt-BR");
        var valorAnteriorFormatado = negocio.Valor.ToString("C2", cultura);
        var novoValorFormatado = novoValor.ToString("C2", cultura);
        await conn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em)
            VALUES (@negocioId, @usuarioId, 'valor_alterado', @descricao, clock_timestamp());
            """,
            new
            {
                negocioId = negocio.Id,
                usuarioId = usuarioLogadoId,
                descricao = $"Valor alterado de {valorAnteriorFormatado} para {novoValorFormatado}."
            },
            transaction: tx, cancellationToken: ct));

        await tx.CommitAsync(ct);
        return true;
    }

    private sealed record NegocioValorRow(long Id, decimal Valor);

    public async Task<bool> AlterarOrigemAsync(
        Guid negocioPublicId,
        string? origem,
        long usuarioLogadoId,
        CancellationToken ct = default)
    {
        var novaOrigem = origem?.Trim();
        if (string.IsNullOrEmpty(novaOrigem))
            throw new ArgumentException("Informe o estipulante.");
        if (novaOrigem.Contains('\0') || novaOrigem.EnumerateRunes().Count() > 150)
            throw new ArgumentException("Informe um estipulante válido com até 150 caracteres.");

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var negocio = await conn.QuerySingleOrDefaultAsync<NegocioOrigemRow>(new CommandDefinition(
            """
            SELECT n.id AS Id, n.origem AS Origem
            FROM crm.negocio n
            WHERE n.public_id = @negocioPublicId AND n.ativo AND n.deleted_at IS NULL
            FOR UPDATE OF n;
            """,
            new { negocioPublicId }, transaction: tx, cancellationToken: ct));

        if (negocio is null)
            return false;

        var origemAnterior = negocio.Origem?.Trim();
        if (origemAnterior == novaOrigem)
            return true;

        var anterior = string.IsNullOrEmpty(origemAnterior) ? "sem estipulante" : $"“{origemAnterior}”";
        await conn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE crm.negocio
            SET origem = @novaOrigem, updated_at = clock_timestamp()
            WHERE id = @negocioId;

            INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em)
            VALUES (@negocioId, @usuarioId, 'atividade_registrada', @descricao, clock_timestamp());
            """,
            new
            {
                novaOrigem,
                negocioId = negocio.Id,
                usuarioId = usuarioLogadoId,
                descricao = $"Estipulante alterado de {anterior} para “{novaOrigem}”."
            },
            transaction: tx, cancellationToken: ct));

        await tx.CommitAsync(ct);
        return true;
    }

    private sealed record NegocioOrigemRow(long Id, string? Origem);

    public async Task<bool> AlterarNotasAsync(
        Guid negocioPublicId,
        string? notas,
        long usuarioLogadoId,
        CancellationToken ct = default)
    {
        var novasNotas = NegocioNotas.Normalizar(notas);

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var negocio = await conn.QuerySingleOrDefaultAsync<NegocioNotasRow>(new CommandDefinition(
            """
            SELECT n.id AS Id, n.notas AS Notas
            FROM crm.negocio n
            WHERE n.public_id = @negocioPublicId AND n.ativo = true AND n.deleted_at IS NULL
            FOR UPDATE OF n;
            """,
            new { negocioPublicId }, transaction: tx, cancellationToken: ct));

        if (negocio is null)
            return false;

        if (negocio.Notas == novasNotas)
            return true;

        await conn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE crm.negocio
            SET notas = @notas, updated_at = clock_timestamp()
            WHERE id = @negocioId;

            INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em)
            VALUES (@negocioId, @usuarioId, 'notas_alteradas', @descricao, clock_timestamp());
            """,
            new
            {
                notas = novasNotas,
                negocioId = negocio.Id,
                usuarioId = usuarioLogadoId,
                descricao = novasNotas is null ? "Observações removidas." : "Observações atualizadas."
            },
            transaction: tx, cancellationToken: ct));

        await tx.CommitAsync(ct);
        return true;
    }

    private sealed record NegocioNotasRow(long Id, string? Notas);

    internal async Task<ResultadoExcluirAtividade> ExcluirAtividadeAsync(
        Guid negocioPublicId, Guid atividadePublicId, string? motivo,
        long usuarioId, bool administrador, CancellationToken ct)
    {
        motivo = motivo?.Trim();
        if (string.IsNullOrEmpty(motivo))
            throw new ArgumentException("Informe o motivo da exclusão.");
        if (motivo.Contains('\0') || motivo.EnumerateRunes().Count() > 500)
            throw new ArgumentException("Informe um motivo válido com até 500 caracteres.");

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        var atividade = await conn.QuerySingleOrDefaultAsync<AtividadeParaExcluir>(new CommandDefinition(
            """
            SELECT a.id AS Id, a.usuario_id AS AutorId, a.titulo AS Titulo, a.descricao AS Descricao,
                   (a.deleted_at IS NOT NULL) AS Excluida
            FROM crm.atividade a
            JOIN crm.negocio n ON n.id = a.negocio_id
            WHERE n.public_id = @negocioPublicId AND a.public_id = @atividadePublicId
              AND n.ativo AND n.deleted_at IS NULL
            FOR UPDATE OF a;
            """,
            new { negocioPublicId, atividadePublicId }, transaction: tx, cancellationToken: ct));

        if (atividade is null)
            return ResultadoExcluirAtividade.NaoEncontrada;
        if (!administrador && atividade.AutorId != usuarioId)
            return ResultadoExcluirAtividade.Proibida;
        if (atividade.Excluida)
            return ResultadoExcluirAtividade.Excluida;

        var descricaoOriginal = atividade.Descricao?.Trim();
        if (descricaoOriginal?.Length > 500)
        {
            var limite = char.IsHighSurrogate(descricaoOriginal[499]) ? 499 : 500;
            descricaoOriginal = descricaoOriginal[..limite] + "…";
        }
        var descricao = $"Atividade: {atividade.Titulo}";
        if (!string.IsNullOrEmpty(descricaoOriginal))
            descricao += $"\nDescrição original: {descricaoOriginal}";
        descricao += $"\nMotivo da exclusão: {motivo}";

        await conn.ExecuteAsync(new CommandDefinition(
            """
            WITH excluida AS (
                UPDATE crm.atividade
                SET deleted_at = clock_timestamp(), excluida_por = @usuarioId, motivo_exclusao = @motivo
                WHERE id = @id
                RETURNING negocio_id, deleted_at
            )
            INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em)
            SELECT negocio_id, @usuarioId, 'atividade_excluida', @descricao, deleted_at FROM excluida;
            """,
            new { id = atividade.Id, usuarioId, motivo, descricao }, transaction: tx, cancellationToken: ct));
        await tx.CommitAsync(ct);
        return ResultadoExcluirAtividade.Excluida;
    }

    private sealed record AtividadeParaExcluir(long Id, long AutorId, string Titulo, string? Descricao, bool Excluida);

    private const string QueryInserirAtividade = """
        INSERT INTO crm.atividade (negocio_id, usuario_id, tipo, titulo, descricao)
        SELECT destino.id, @usuarioId, @tipo, @titulo, @descricao
        FROM unnest(@negocioIds::bigint[]) AS destino(id)
        RETURNING negocio_id AS NegocioId, public_id AS PublicId, tipo AS Tipo,
                  titulo AS Titulo, descricao AS Descricao, ocorrido_em AS OcorridoEm;
        """;

    public async Task<AtividadeDto> RegistrarAtividadeAsync(
        Guid negocioPublicId,
        RegistrarAtividadeCommand cmd,
        long usuarioLogadoId,
        CancellationToken ct = default)
    {
        var atividades = await RegistrarAtividadeLoteAsync(
            new RegistrarAtividadeLoteCommand([negocioPublicId], cmd.Tipo, cmd.Titulo, cmd.Descricao),
            usuarioLogadoId, ct);
        return atividades.Single();
    }

    public async Task<IReadOnlyList<AtividadeDto>> RegistrarAtividadeLoteAsync(
        RegistrarAtividadeLoteCommand cmd,
        long usuarioLogadoId,
        CancellationToken ct = default)
    {
        var ids = AtividadeLoteValidacao.ValidarEntrada(cmd.NegocioIds, cmd.Tipo, cmd.Titulo);
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await AtividadeTipoServico.ValidarTipoManualAsync(conn, tx, cmd.Tipo, ct);
        // Mantém os destinos ativos e vinculados ao mesmo cliente até a gravação.
        var negocios = (await conn.QueryAsync<NegocioAtividadeRow>(new CommandDefinition(
            """
            SELECT n.id AS Id, n.public_id AS PublicId, n.cliente_id AS ClienteId
            FROM crm.negocio n
            WHERE n.public_id = ANY(@ids) AND n.ativo AND n.deleted_at IS NULL
            ORDER BY n.id
            FOR SHARE;
            """,
            new { ids }, transaction: tx, cancellationToken: ct))).AsList();
        AtividadeLoteValidacao.ValidarDestinos(ids.Length, negocios.Select(negocio => negocio.ClienteId).ToArray());
        var usuarioNome = await conn.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT nome FROM seguranca.usuario WHERE id = @id",
            new { id = usuarioLogadoId }, transaction: tx, cancellationToken: ct)) ?? "Sistema";

        var publicIds = negocios.ToDictionary(negocio => negocio.Id, negocio => negocio.PublicId);
        var rows = await conn.QueryAsync<AtividadeRow>(new CommandDefinition(
            QueryInserirAtividade,
            new
            {
                negocioIds = publicIds.Keys.ToArray(),
                usuarioId = usuarioLogadoId,
                tipo = cmd.Tipo,
                titulo = cmd.Titulo,
                descricao = cmd.Descricao
            },
            transaction: tx, cancellationToken: ct));

        var atividades = rows.Select(row => new AtividadeDto(
            row.PublicId, row.Tipo, row.Titulo, row.Descricao, row.OcorridoEm,
            usuarioNome, publicIds[row.NegocioId], usuarioLogadoId.ToString(System.Globalization.CultureInfo.InvariantCulture), PodeExcluir: true)).ToArray();

        await tx.CommitAsync(ct);
        return atividades;
    }

    // ─── Mapeamento interno ─────────────────────────────────────────────────────

    private sealed class ClienteRow
    {
        public long    ClienteId   { get; init; }
        public string? NomeCliente { get; init; }
    }

    private sealed class EtapaRow
    {
        public long   Id     { get; init; }
        public string Nome   { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
    }

    private sealed class NegocioRow
    {
        public long Id       { get; init; }
        public Guid PublicId { get; init; }
    }

    private sealed class NegocioBaseRow
    {
        public long Id { get; init; }
        public Guid PublicId { get; init; }
        public long EtapaId { get; init; }
    }

    private sealed record NegocioAtividadeRow(long Id, Guid PublicId, long ClienteId);

    private sealed class AtividadeRow
    {
        public long NegocioId { get; init; }
        public Guid PublicId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public string Titulo { get; init; } = string.Empty;
        public string? Descricao { get; init; }
        public DateTime OcorridoEm { get; init; }
    }
}
