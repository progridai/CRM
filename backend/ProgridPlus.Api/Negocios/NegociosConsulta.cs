using ProgridPlus.Api.Contatos;
using System.Text.Json.Serialization;
using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Negocios;

public sealed class NegociosConsulta
{
    private readonly string _connectionString;

    public NegociosConsulta(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing DefaultConnection string");
    }

    private const string QueryEtapas = """
        SELECT 
            id AS Id,
            public_id AS PublicId,
            codigo AS Codigo,
            nome AS Nome,
            classificacao AS Classificacao,
            cor_hex AS CorHex
        FROM crm.negocio_etapa
        WHERE ativo = true
        ORDER BY ordem ASC;
        """;

    private const string OrigemMesesCobrancaSql = CicloCobranca.VinculosSql;
    private const string ImportacaoMensalSql = CicloCobranca.OperacaoMensalSql;
    private const string VinculoAbertoSql = "i.encerrado_por_operacao_id IS NULL";
    private const string ImportacaoAbertaSql = ImportacaoMensalSql + " AND " + VinculoAbertoSql;
    private const string PeriodoMesCobrancaSql = "o.ano_cobranca::text || '-' || LPAD(o.mes_cobranca::text, 2, '0')";

    private const string ColunasVinculosMensaisSql = $"""
        i.negocio_id,
        ARRAY_AGG(DISTINCT {PeriodoMesCobrancaSql} ORDER BY {PeriodoMesCobrancaSql})
            FILTER (WHERE {VinculoAbertoSql}) AS meses
        """;

    internal const string ResumoVinculosMensaisSql = $"""
        SELECT {ColunasVinculosMensaisSql}
        {OrigemMesesCobrancaSql}
        WHERE {ImportacaoMensalSql}
        GROUP BY i.negocio_id
        """;

    // Uma linha no resumo prova que houve uma carga mensal bem-sucedida.
    internal const string OcultoNoResumoSql = "(n.ocultado_manualmente OR (mc.negocio_id IS NOT NULL AND mc.meses IS NULL))";

    // Para buscar poucos negócios por ID, usa o índice dos vínculos por negócio.
    internal const string NegocioOcultoSql = $"""
        (n.ocultado_manualmente OR (EXISTS (SELECT 1 {OrigemMesesCobrancaSql}
                 WHERE {ImportacaoMensalSql} AND i.negocio_id = n.id
                   AND i.encerrado_por_operacao_id IS NOT NULL)
        AND NOT EXISTS (SELECT 1 {OrigemMesesCobrancaSql}
                        WHERE {ImportacaoAbertaSql} AND i.negocio_id = n.id)))
        """;

    internal const string ParcelaAbertaVisivelSql = $"""
        n.ativo = true AND n.deleted_at IS NULL
        AND etapa.classificacao = 'aberta'
        AND NOT {NegocioOcultoSql}
        """;

    internal const string MotivoNegocioOculto = "O envio está bloqueado porque este negócio está oculto.";
    internal const string MotivoSelecaoComOcultos = "A seleção inclui um negócio oculto. Atualize a lista e revise a seleção.";

    internal static Task<bool> TemNegocioOcultoAsync(NpgsqlConnection conn, Guid[] ids, CancellationToken ct) =>
        conn.QuerySingleAsync<bool>(new CommandDefinition($"""
            SELECT EXISTS (
                SELECT 1 FROM crm.negocio n
                WHERE n.public_id = ANY(@ids) AND n.ativo AND n.deleted_at IS NULL
                  AND {NegocioOcultoSql}
            );
            """, new { ids }, cancellationToken: ct));

    private const string QueryMesesCobranca = $"""
        SELECT DISTINCT {PeriodoMesCobrancaSql}
        FROM crm.importacao_operacao o
        WHERE {ImportacaoMensalSql}
          AND EXISTS (SELECT 1 FROM crm.importacao_negocio i WHERE i.importacao_operacao_id = o.id)
        ORDER BY 1 DESC;
        """;

    private const string FiltroMesCobrancaSql = $"""
        AND (@IncluirOcultos OR NOT n.ocultado_manualmente)
        AND EXISTS (
            SELECT 1
            {OrigemMesesCobrancaSql}
            WHERE {ImportacaoAbertaSql} AND i.negocio_id = n.id
                AND o.ano_cobranca = @AnoCobranca AND o.mes_cobranca = @MesCobranca
        )
        """;

    private static readonly string FiltroMesAtualSql =
        $"AND (@IncluirOcultos OR NOT n.ocultado_manualmente) AND {CicloCobranca.NoPeriodoOuSemCiclo("n", CicloCobranca.AtualSql)}";

    private const string FiltroClienteDoNegocioSql = """
        AND n.cliente_id = (
            SELECT alvo.cliente_id FROM crm.negocio alvo
            WHERE alvo.public_id = @NegocioPublicId AND alvo.ativo AND alvo.deleted_at IS NULL
        )
        """;

    private const string FiltroSemMesSql = $"""
        AND (@IncluirOcultos OR NOT n.ocultado_manualmente)
        AND NOT EXISTS (
            SELECT 1 {OrigemMesesCobrancaSql}
            WHERE {ImportacaoMensalSql} AND i.negocio_id = n.id
        )
        """;

    private const string OrigemNegociosSql = """
        FROM crm.negocio n
        INNER JOIN crm.negocio_etapa e ON e.id = n.etapa_id
        INNER JOIN cadastro.cliente cl ON cl.id = n.cliente_id
        INNER JOIN core.pessoa p ON p.id = cl.pessoa_id
        """;

    private const string NegocioAtivoSql = "n.ativo AND n.deleted_at IS NULL";

    private static string CtesDoRecorte(string filtroInicial) => $"""
        negocios_base AS (
            SELECT n.id, cl.pessoa_id
            {OrigemNegociosSql}
            WHERE {NegocioAtivoSql}
            {filtroInicial}
        ),
        meses_cobranca AS (
            SELECT {ColunasVinculosMensaisSql}
            {OrigemMesesCobrancaSql}
            INNER JOIN negocios_base b ON b.id = i.negocio_id
            WHERE {ImportacaoMensalSql}
            GROUP BY i.negocio_id
        ),
        pessoas_recorte AS (
            SELECT DISTINCT pessoa_id FROM negocios_base
        ),
        """;

    private static string QueryNegocios(string? ctesDoRecorte = null, string filtroFinal = "", bool observacaoCliente = false) => $"""
        WITH {ctesDoRecorte ?? $"meses_cobranca AS ({ResumoVinculosMensaisSql}),"}
        ultima_recuperacao AS (
            SELECT h.negocio_id, MAX(h.ocorrido_em) AS recuperado_em
            FROM crm.negocio_historico h
            {(ctesDoRecorte is not null ? "INNER JOIN negocios_base r ON r.id = h.negocio_id" : "")}
            INNER JOIN crm.negocio_etapa etapa_historico
                ON etapa_historico.id = h.etapa_nova_id
               AND etapa_historico.classificacao = 'fechada_positiva'
            GROUP BY h.negocio_id
        ),
        atividades AS (
            SELECT a.negocio_id, COUNT(*) AS total
            FROM crm.atividade a
            {(ctesDoRecorte is not null ? "INNER JOIN negocios_base r ON r.id = a.negocio_id" : "")}
            WHERE a.deleted_at IS NULL
            GROUP BY a.negocio_id
        ),
        telefone AS (
            SELECT DISTINCT ON (pc.pessoa_id) pc.pessoa_id, pc.valor
            FROM core.pessoa_contato pc
            {(ctesDoRecorte is not null ? "INNER JOIN pessoas_recorte pr ON pr.pessoa_id = pc.pessoa_id" : "")}
            WHERE UPPER(pc.tipo_contato) IN ('CELULAR', 'TELEFONE')
              AND pc.ativo = true
              AND NULLIF(BTRIM(pc.valor), '') IS NOT NULL
            ORDER BY pc.pessoa_id, pc.principal DESC,
              CASE UPPER(pc.tipo_contato) WHEN 'CELULAR' THEN 0 ELSE 1 END, pc.id
        ),
        email AS (
            SELECT DISTINCT ON (pc.pessoa_id) pc.pessoa_id, BTRIM(pc.valor) AS valor
            FROM core.pessoa_contato pc
            {(ctesDoRecorte is not null ? "INNER JOIN pessoas_recorte pr ON pr.pessoa_id = pc.pessoa_id" : "")}
            WHERE pc.pessoa_id IS NOT NULL
              AND UPPER(pc.tipo_contato) = 'EMAIL'
              AND pc.ativo = true
              AND NULLIF(BTRIM(pc.valor), '') IS NOT NULL
            ORDER BY pc.pessoa_id, pc.principal DESC NULLS LAST, pc.id
        )
        SELECT
            n.public_id       AS PublicId,
            cl.public_id      AS ClientePublicId,
            n.valor           AS Valor,
            n.referencia      AS Referencia,
            n.competencia_mes AS CompetenciaMes,
            n.competencia_ano AS CompetenciaAno,
            COALESCE(mc.meses, ARRAY[]::text[]) AS MesesCobranca,
            {OcultoNoResumoSql} AS Oculto,
            n.ocultado_manualmente AS OcultadoManualmente,
            n.ocultado_em       AS OcultadoEm,
            n.ocultado_por      AS OcultadoPor,
            autor_ocultacao.nome AS NomeOcultadoPor,
            n.motivo_ocultacao  AS MotivoOcultacao,
            n.origem          AS Origem,
            n.notas           AS Notas,
            n.data_vencimento::timestamp AS DataVencimento,
            n.data_fim_cobranca AS DataFimCobranca,
            CASE
                WHEN e.classificacao = 'fechada_positiva'
                    THEN COALESCE(ur.recuperado_em, n.updated_at)
                ELSE NULL
            END AS RecuperadoEm,
            n.operador_id     AS OperadorId,
            op.nome           AS NomeOperador,
            e.codigo          AS EtapaCodigo,
            p.nome            AS NomeCliente,
            CASE
                WHEN isfinite(p.data_nascimento)
                    AND p.data_nascimento <= (CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo')::date
                THEN EXTRACT(YEAR FROM AGE((CURRENT_TIMESTAMP AT TIME ZONE 'America/Sao_Paulo')::date, p.data_nascimento))::int
            END               AS IdadeCliente,
            p.documento_principal AS Documento,
            tel.valor AS TelefonePrincipal,
            em.valor AS EmailPrincipal,
            COALESCE(atv.total, 0) AS AtividadesCount,
            etiqueta.public_id AS PublicId,
            etiqueta.nome AS Nome,
            etiqueta.cor AS Cor{(observacaoCliente ? ", obs.texto AS Texto, obs.atualizado_em AS AtualizadoEm, autor_obs.nome AS AtualizadoPor" : "")}
        {OrigemNegociosSql}
        {(ctesDoRecorte is not null ? "INNER JOIN negocios_base r ON r.id = n.id" : "")}
        LEFT JOIN seguranca.usuario op ON op.id = n.operador_id
        LEFT JOIN seguranca.usuario autor_ocultacao ON autor_ocultacao.id = n.ocultado_por
        LEFT JOIN ultima_recuperacao ur ON ur.negocio_id = n.id
        LEFT JOIN crm.etiqueta_negocio etiqueta ON etiqueta.id = n.etiqueta_id
        LEFT JOIN meses_cobranca mc ON mc.negocio_id = n.id
        LEFT JOIN atividades atv ON atv.negocio_id = n.id
        LEFT JOIN telefone tel ON tel.pessoa_id = cl.pessoa_id
        LEFT JOIN email em ON em.pessoa_id = p.id
        {(observacaoCliente ? """
        LEFT JOIN crm.cliente_observacao obs ON obs.cliente_id = n.cliente_id AND n.public_id = @NegocioPublicId
        LEFT JOIN seguranca.usuario autor_obs ON autor_obs.id = obs.atualizado_por_usuario_id
        """ : "")}
        WHERE {NegocioAtivoSql}
        {filtroFinal}
        ORDER BY n.created_at DESC;
        """;

    private static readonly string QueryNegociosPorMes = QueryNegocios(CtesDoRecorte($"{FiltroMesCobrancaSql} {FiltroEstipulantes.Sql}"));
    private static readonly string QueryNegociosOcultos = QueryNegocios(CtesDoRecorte($"AND {NegocioOcultoSql} {FiltroEstipulantes.Sql}"));
    private static readonly string QueryNegociosSemMes = QueryNegocios(CtesDoRecorte($"{FiltroSemMesSql} {FiltroEstipulantes.Sql}"));
    private static readonly string QueryCarteiraCliente = QueryNegocios(CtesDoRecorte($"""
        {FiltroClienteDoNegocioSql}
        AND (@Todos OR n.public_id = @NegocioPublicId
            OR {CicloCobranca.NoPeriodoOuSemCiclo("n", $"COALESCE(@Periodo, {CicloCobranca.AtualSql})")})
        """), observacaoCliente: true);
    private static readonly string QueryNegociosDoMesAtual = QueryNegocios(CtesDoRecorte($"{FiltroMesAtualSql} {FiltroEstipulantes.Sql}"));
    // Pedidos amplos usam uma agregação por tabela, sem materializar a carteira repetidamente.
    private static readonly string QueryTodosNegocios = QueryNegocios(filtroFinal: FiltroEstipulantes.Sql);
    private static readonly string QueryNegociosVisiveis = QueryNegocios(filtroFinal: $"AND NOT {OcultoNoResumoSql} {FiltroEstipulantes.Sql}");

    public async Task<IReadOnlyList<EtapaDto>> ListarEtapasAsync(CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        var rows = await conn.QueryAsync<EtapaDto>(
            new CommandDefinition(QueryEtapas, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<string>> ListarMesesCobrancaAsync(CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        var rows = await conn.QueryAsync<string>(
            new CommandDefinition(QueryMesesCobranca, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<string>> ListarOrigensAsync(CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        var origens = await conn.QueryAsync<string>(new CommandDefinition(
            """
            SELECT DISTINCT origem FROM crm.negocio
            WHERE ativo AND deleted_at IS NULL AND origem IS NOT NULL;
            """, cancellationToken: ct));

        var comparador = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);
        return origens.Select(origem => Regex.Replace(origem.Trim(), @"\s+", " "))
            .Where(origem => origem.Length > 0)
            .Order(StringComparer.Ordinal)
            .Distinct(comparador)
            .Order(comparador)
            .ToArray();
    }

    public Task<IReadOnlyList<NegocioListaDto>> ListarNegociosAsync(
        DateOnly? mesCobranca = null, CancellationToken ct = default, bool incluirOcultos = false, string? recorte = null,
        string[]? estipulantes = null)
    {
        var filtro = estipulantes ?? [];
        if (mesCobranca is { } periodo)
            return ConsultarNegociosAsync(QueryNegociosPorMes,
                new { AnoCobranca = (short)periodo.Year, MesCobranca = (short)periodo.Month, Estipulantes = filtro, IncluirOcultos = incluirOcultos }, ct);

        var sql = recorte switch
        {
            "ocultos" => QueryNegociosOcultos,
            "sem-mes" => QueryNegociosSemMes,
            "todos" => incluirOcultos ? QueryTodosNegocios : QueryNegociosVisiveis,
            _ => incluirOcultos ? QueryTodosNegocios : QueryNegociosDoMesAtual
        };
        return ConsultarNegociosAsync(sql, new { Estipulantes = filtro, IncluirOcultos = incluirOcultos }, ct);
    }

    public async Task<IReadOnlyList<NegocioListaDto>> ListarCarteiraClienteAsync(Guid negocioPublicId, CancellationToken ct, DateOnly? mesCobranca = null, bool todos = false)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        int? periodo = mesCobranca is { } mes ? mes.Year * 100 + mes.Month : null;
        var consulta = new CommandDefinition(QueryCarteiraCliente, new { NegocioPublicId = negocioPublicId, Periodo = periodo, Todos = todos },
            cancellationToken: ct);
        var rows = await conn.QueryAsync<NegocioListaDto, EtiquetaNegocioDto, ClienteObservacaoDto, NegocioListaDto>(
            consulta, (negocio, etiqueta, observacao) =>
            {
                negocio.Etiqueta = etiqueta;
                negocio.ObservacaoCliente = observacao;
                return negocio;
            }, splitOn: "PublicId,Texto");
        return rows.AsList();
    }

    private async Task<IReadOnlyList<NegocioListaDto>> ConsultarNegociosAsync(
        string sql, object? parametros, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        var consulta = new CommandDefinition(sql, parametros, cancellationToken: ct);
        var rows = await conn.QueryAsync<NegocioListaDto, EtiquetaNegocioDto, NegocioListaDto>(
            consulta,
            (negocio, etiqueta) =>
            {
                negocio.Etiqueta = etiqueta;
                return negocio;
            }, splitOn: "PublicId");
        return rows.AsList();
    }

    private const string QueryAtividades = """
        SELECT 
            a.public_id AS PublicId,
            a.tipo AS Tipo,
            a.titulo AS Titulo,
            a.descricao AS Descricao,
            a.ocorrido_em AS OcorridoEm,
            u.nome AS NomeUsuario,
            n.public_id AS NegocioPublicId,
            a.usuario_id::text AS UsuarioId,
            (@Administrador OR a.usuario_id = @UsuarioId) AS PodeExcluir,
            t.nome AS TipoNome, t.icone AS TipoIcone, t.cor AS TipoCor
        FROM crm.atividade a
        LEFT JOIN crm.atividade_tipo t ON t.codigo = a.tipo
        INNER JOIN seguranca.usuario u ON u.id = a.usuario_id
        INNER JOIN crm.negocio n ON n.id = a.negocio_id
        WHERE n.public_id = ANY(@NegocioIds) AND a.deleted_at IS NULL
        ORDER BY a.ocorrido_em DESC, a.id DESC;
        """;

    public async Task<IReadOnlyList<AtividadeDto>> ListarAtividadesAsync(
        Guid[] negocioIds, long usuarioId, bool administrador, CancellationToken ct = default)
    {
        if (negocioIds.Length == 0) return Array.Empty<AtividadeDto>();

        await using var conn = new NpgsqlConnection(_connectionString);
        var rows = await conn.QueryAsync<AtividadeDto>(
            new CommandDefinition(QueryAtividades, new { NegocioIds = negocioIds, UsuarioId = usuarioId, Administrador = administrador }, cancellationToken: ct));
        return rows.AsList();
    }

    private const string QueryHistorico = """
        SELECT
            h.id AS Id,
            h.tipo_evento AS TipoEvento,
            h.descricao AS Descricao,
            h.ocorrido_em AS OcorridoEm,
            COALESCE(u.nome, 'Sistema') AS NomeUsuario,
            ea.nome AS EtapaAnteriorNome,
            en.nome AS EtapaNovaNome
        FROM crm.negocio_historico h
        INNER JOIN crm.negocio n ON n.id = h.negocio_id
        LEFT JOIN seguranca.usuario u ON u.id = h.usuario_id
        LEFT JOIN crm.negocio_etapa ea ON ea.id = h.etapa_anterior_id
        LEFT JOIN crm.negocio_etapa en ON en.id = h.etapa_nova_id
        WHERE n.public_id = @NegocioPublicId
        ORDER BY h.ocorrido_em DESC;
        """;

    public async Task<IReadOnlyList<HistoricoDto>> ListarHistoricoAsync(Guid negocioPublicId, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        var rows = await conn.QueryAsync<HistoricoDto>(
            new CommandDefinition(QueryHistorico, new { NegocioPublicId = negocioPublicId }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<NegocioImportacaoDto>> ListarImportacoesAsync(
        Guid negocioPublicId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                o.public_id AS PublicId,
                o.mes_cobranca AS MesCobranca,
                o.ano_cobranca AS AnoCobranca,
                o.nome_arquivo AS NomeArquivo,
                o.data_hora AS DataHora,
                i.aba AS Aba,
                i.linha AS Linha,
                i.encerrado_por_operacao_id IS NOT NULL AS Encerrado
            FROM crm.negocio n
            INNER JOIN crm.importacao_negocio i ON i.negocio_id = n.id
            INNER JOIN crm.importacao_operacao o ON o.id = i.importacao_operacao_id
            WHERE n.public_id = @negocioPublicId AND o.resultado = 'SUCESSO' AND o.ano_cobranca IS NOT NULL
            ORDER BY o.data_hora DESC, o.id DESC;
            """;

        await using var conn = new NpgsqlConnection(_connectionString);
        var importacoes = await conn.QueryAsync<NegocioImportacaoDto>(new CommandDefinition(
            sql, new { negocioPublicId }, cancellationToken: ct));
        return importacoes.AsList();
    }
}

public sealed class NegocioImportacaoDto
{
    public Guid PublicId { get; set; }
    public int MesCobranca { get; set; }
    public int AnoCobranca { get; set; }
    public string? NomeArquivo { get; set; }
    public DateTime DataHora { get; set; }
    public string Aba { get; set; } = string.Empty;
    public int Linha { get; set; }
    public bool Encerrado { get; set; }
}

public sealed class HistoricoDto
{
    public long Id { get; set; }
    public string TipoEvento { get; set; } = string.Empty;
    public string? Descricao { get; set; }
    public DateTime OcorridoEm { get; set; }
    public string NomeUsuario { get; set; } = string.Empty;
    public string? EtapaAnteriorNome { get; set; }
    public string? EtapaNovaNome { get; set; }
}

public sealed class NegocioListaDto
{
    public Guid PublicId { get; set; }
    public Guid ClientePublicId { get; set; }
    public int? IdadeCliente { get; set; }
    public decimal Valor { get; set; }
    public string? Referencia { get; set; }
    public int CompetenciaMes { get; set; }
    public int CompetenciaAno { get; set; }
    public string[] MesesCobranca { get; set; } = [];
    public bool Oculto { get; set; }
    public bool OcultadoManualmente { get; set; }
    public DateTime? OcultadoEm { get; set; }
    public long? OcultadoPor { get; set; }
    public string? NomeOcultadoPor { get; set; }
    public string? MotivoOcultacao { get; set; }
    public string? Origem { get; set; }
    public string? Notas { get; set; }
    public DateTime? DataVencimento { get; set; }
    public DateOnly? DataFimCobranca { get; set; }
    public DateTime? RecuperadoEm { get; set; }
    public string EtapaCodigo { get; set; } = string.Empty;
    public string NomeCliente { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? TelefonePrincipal { get; set; }
    public string? EmailPrincipal { get; set; }
    public long? OperadorId { get; set; }
    public string? NomeOperador { get; set; }
    public int AtividadesCount { get; set; }
    public EtiquetaNegocioDto? Etiqueta { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ClienteObservacaoDto? ObservacaoCliente { get; set; }
}
