using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Importacoes;

public sealed class ImportacaoOperacoesServico(IConfiguration configuration)
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Missing DefaultConnection string");

    public async Task<IReadOnlyList<ImportacaoOperacaoDto>> ListarHistoricoAsync(
        int limite,
        CancellationToken ct = default)
    {
        limite = Math.Clamp(limite, 1, 200);
        const string sql = """
            SELECT
                o.public_id AS PublicId,
                o.tipo_operacao AS TipoOperacao,
                o.mes_cobranca::int AS MesCobranca,
                o.ano_cobranca::int AS AnoCobranca,
                o.competencia_legado_mes::int AS CompetenciaLegadoMes,
                o.competencia_legado_ano::int AS CompetenciaLegadoAno,
                o.nome_arquivo AS NomeArquivo,
                o.usuario_id AS UsuarioId,
                o.usuario_nome AS UsuarioNome,
                o.data_hora AS DataHora,
                o.quantidade_registros AS QuantidadeRegistros,
                o.quantidade_inseridos AS QuantidadeInseridos,
                o.quantidade_vinculados AS QuantidadeVinculados,
                o.quantidade_atualizados AS QuantidadeAtualizados,
                o.quantidade_excluidos AS QuantidadeExcluidos,
                o.valor_total AS ValorTotal,
                o.resultado AS Resultado,
                o.mensagem AS Mensagem,
                o.dados_adicionais::text AS DadosAdicionais,
                o.dados_adicionais ->> 'CodigoPendencia' AS CodigoPendenciaReimportada,
                p.codigo AS CodigoPendenciaGerada,
                p.nome_arquivo AS NomePendenciaGerada,
                p.quantidade_linhas AS LinhasPendenciaGerada
            FROM crm.importacao_operacao o
            LEFT JOIN crm.importacao_pendencia_lote p ON p.operacao_origem_id = o.id
            WHERE o.tipo_operacao <> 'CADASTRO_MANUAL'
            ORDER BY o.data_hora DESC, o.id DESC
            LIMIT @limite;
            """;

        await using var connection = new NpgsqlConnection(_connectionString);
        var rows = await connection.QueryAsync<ImportacaoOperacaoRow>(new CommandDefinition(
            sql,
            new { limite },
            cancellationToken: ct));
        return rows.Select(row => new ImportacaoOperacaoDto(
            row.PublicId, row.TipoOperacao, row.MesCobranca, row.AnoCobranca,
            row.CompetenciaLegadoMes, row.CompetenciaLegadoAno, row.NomeArquivo, row.UsuarioId, row.UsuarioNome,
            new DateTimeOffset(DateTime.SpecifyKind(row.DataHora, DateTimeKind.Utc)),
            row.QuantidadeRegistros, row.QuantidadeInseridos, row.QuantidadeVinculados, row.QuantidadeAtualizados,
            row.QuantidadeExcluidos, row.ValorTotal, row.Resultado, row.Mensagem, row.DadosAdicionais,
            row.CodigoPendenciaReimportada,
            row.CodigoPendenciaGerada is not null && row.NomePendenciaGerada is not null && row.LinhasPendenciaGerada is int linhas
                ? new ImportacaoPendenciaArquivoDto(row.CodigoPendenciaGerada, row.NomePendenciaGerada, linhas) : null)).ToList();
    }

    public async Task<IReadOnlyList<ImportacaoPendenciaLoteDto>> ListarPendenciasAsync(int ano, int mes, CancellationToken ct)
    {
        ImportacaoNegociosServico.ValidarMesCobranca(mes, ano);
        await using var connection = new NpgsqlConnection(_connectionString);
        var lotes = await connection.QueryAsync<PendenciaLoteRow>(new CommandDefinition("""
            SELECT p.codigo AS Codigo, p.nome_arquivo AS NomeArquivo, p.quantidade_linhas AS QuantidadeLinhas,
                p.criado_em AS CriadoEm, o.usuario_nome AS UsuarioNome,
                o.nome_arquivo AS ArquivoOrigem, o.data_hora AS DataOperacaoOrigem
            FROM crm.importacao_pendencia_lote p
            JOIN crm.importacao_operacao o ON o.id = p.operacao_origem_id
            WHERE p.ano_cobranca = @Ano AND p.mes_cobranca = @Mes AND p.status = 'ABERTO'
            ORDER BY p.criado_em DESC, p.id DESC;
            """, new { Ano = ano, Mes = mes }, cancellationToken: ct));
        return lotes.Select(lote => new ImportacaoPendenciaLoteDto(lote.Codigo, lote.NomeArquivo, lote.QuantidadeLinhas,
            new DateTimeOffset(DateTime.SpecifyKind(lote.CriadoEm, DateTimeKind.Utc)), lote.UsuarioNome, lote.ArquivoOrigem,
            new DateTimeOffset(DateTime.SpecifyKind(lote.DataOperacaoOrigem, DateTimeKind.Utc)))).ToList();
    }

    public async Task<(string NomeArquivo, byte[] Conteudo)?> BaixarPendenciaAsync(string codigo, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        var lote = await connection.QuerySingleOrDefaultAsync<PendenciaArquivoRow>(new CommandDefinition("""
            SELECT nome_arquivo AS NomeArquivo, linhas::text AS Linhas
            FROM crm.importacao_pendencia_lote WHERE codigo = @Codigo;
            """, new { Codigo = codigo }, cancellationToken: ct));
        if (lote is null) return null;

        var linhas = ImportacaoPendenciasStore.LerLinhas(lote.Linhas);
        return (lote.NomeArquivo, PlanilhaPendenciasXlsx.Gerar(linhas));
    }

    public async Task<bool> DescartarPendenciaAsync(string codigo, long usuario, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        var alterados = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE crm.importacao_pendencia_lote
            SET status = 'DESCARTADO', encerrado_por_usuario_id = @Usuario, encerrado_em = now()
            WHERE codigo = @Codigo AND status = 'ABERTO';
            """, new { Codigo = codigo, Usuario = usuario }, cancellationToken: ct));
        return alterados == 1;
    }

    public async Task<MesCobrancaResumoDto> ConsultarMesCobrancaAsync(
        int anoCobranca,
        int mesCobranca,
        CancellationToken ct = default)
    {
        ImportacaoNegociosServico.ValidarMesCobranca(mesCobranca, anoCobranca);
        const string sql = """
            SELECT COUNT(*)::int AS Quantidade, COALESCE(SUM(n.valor), 0) AS ValorTotal,
                (SELECT COUNT(*)::int FROM crm.importacao_pendencia_lote p
                 WHERE p.ano_cobranca = @anoCobranca AND p.mes_cobranca = @mesCobranca AND p.status = 'ABERTO') AS PendenciasAbertas
            FROM crm.negocio n
            WHERE n.ativo = true AND n.deleted_at IS NULL
              AND EXISTS (
                  SELECT 1
                  FROM crm.importacao_negocio i
                  INNER JOIN crm.importacao_operacao o ON o.id = i.importacao_operacao_id
                  WHERE i.negocio_id = n.id AND o.resultado = 'SUCESSO'
                    AND i.encerrado_por_operacao_id IS NULL
                    AND o.ano_cobranca = @anoCobranca AND o.mes_cobranca = @mesCobranca
              );
            """;

        await using var connection = new NpgsqlConnection(_connectionString);
        var resumo = await connection.QuerySingleAsync<MesCobrancaResumoRow>(new CommandDefinition(
            sql,
            new { anoCobranca, mesCobranca },
            cancellationToken: ct));
        return new MesCobrancaResumoDto(mesCobranca, anoCobranca, resumo.Quantidade, resumo.ValorTotal, resumo.PendenciasAbertas);
    }

    // Npgsql retorna timestamptz como DateTime UTC.
    private sealed record ImportacaoOperacaoRow(
        Guid PublicId,
        string TipoOperacao,
        int? MesCobranca,
        int? AnoCobranca,
        int? CompetenciaLegadoMes,
        int? CompetenciaLegadoAno,
        string? NomeArquivo,
        long? UsuarioId,
        string? UsuarioNome,
        DateTime DataHora,
        int QuantidadeRegistros,
        int QuantidadeInseridos,
        int QuantidadeVinculados,
        int QuantidadeAtualizados,
        int QuantidadeExcluidos,
        decimal ValorTotal,
        string Resultado,
        string? Mensagem,
        string? DadosAdicionais,
        string? CodigoPendenciaReimportada,
        string? CodigoPendenciaGerada,
        string? NomePendenciaGerada,
        int? LinhasPendenciaGerada);

    private sealed record MesCobrancaResumoRow(int Quantidade, decimal ValorTotal, int PendenciasAbertas);

    private sealed record PendenciaLoteRow(string Codigo, string NomeArquivo, int QuantidadeLinhas,
        DateTime CriadoEm, string? UsuarioNome, string? ArquivoOrigem, DateTime DataOperacaoOrigem);

    private sealed record PendenciaArquivoRow(string NomeArquivo, string Linhas);
}
