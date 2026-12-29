namespace ProgridPlus.Api.Importacoes;

public sealed record ImportacaoNegociosResultadoDto(
    string Arquivo,
    int MesCobranca,
    int AnoCobranca,
    IReadOnlyList<string> AbasLidas,
    int TotalLinhas,
    int Inseridos,
    int Vinculados,
    int NaoImportados,
    decimal ValorImportado,
    IReadOnlyList<ImportacaoNegociosLogDto> Logs,
    ImportacaoPendenciaArquivoDto? PendenciaGerada);

public sealed record ImportacaoPlanilhaAnaliseDto(
    string Arquivo,
    IReadOnlyList<PeriodoCompetenciaDto> Competencias,
    IReadOnlyList<string> AbasLidas,
    int TotalLinhas,
    decimal ValorEncontrado,
    decimal ValorTotal,
    int Novos,
    int Existentes,
    int Rejeitados,
    int SemDistribuicao,
    int VinculosEncerrados,
    IReadOnlyList<ImportacaoNegociosLogDto> Logs,
    IReadOnlyList<ImportacaoCobradoraDto> Cobradoras,
    IReadOnlyList<ImportacaoDistribuicaoDto> Distribuicao,
    IReadOnlyList<ImportacaoApoliceDto> Apolices,
    IReadOnlyList<ImportacaoEstipulanteDto> Estipulantes,
    ImportacaoRebalanceamentoDto? Rebalanceamento,
    string Revisao,
    string? MesAFechar,
    AlertaLimpezaDto? AlertaLimpeza);

public sealed record AlertaLimpezaDto(int Negocios, decimal ValorTotal, decimal ValorEmAberto);

public sealed record ImportacaoEstipulanteDto(string Chave, string Nome, int QuantidadeLinhas);

public sealed record ImportacaoApoliceDto(
    string Chave,
    string Rotulo,
    IReadOnlyList<string> Origens,
    int QuantidadeNegocios,
    IReadOnlyList<DateOnly> DatasFimAtuais);

public sealed record ImportacaoCobradoraDto(long Id, string Nome);

public sealed record ImportacaoDistribuicaoDto(
    long? CobradoraId, string Nome, int Clientes, int Negocios, decimal ValorTotal,
    int Existentes, int Planilha, int Distribuidos, int Rebalanceados);

public sealed record ImportacaoRebalanceamentoDto(
    bool HouveMovimentos, bool Insuficiente, IReadOnlyList<ImportacaoMovimentoDto> Movimentos);

public sealed record ImportacaoMovimentoDto(
    string De, string Para, int Clientes, int Negocios, decimal Valor, int OutrosNegociosAfetados);

public sealed record PeriodoCompetenciaDto(int Mes, int Ano);

public sealed record ImportacaoNegociosLogDto(
    int Ordem,
    string Aba,
    int Linha,
    string Status,
    string Mensagem,
    string? Nome,
    string? Cpf,
    string? Referencia,
    decimal? Valor,
    PeriodoCompetenciaDto? Competencia,
    string? ClienteChave,
    string CompetenciaTexto,
    IReadOnlyList<string> Alertas,
    bool ClienteNaoEncontrado,
    string? CpfParaCadastro);

public sealed record ImportacaoOperacaoDto(
    Guid PublicId,
    string TipoOperacao,
    int? MesCobranca,
    int? AnoCobranca,
    int? CompetenciaLegadoMes,
    int? CompetenciaLegadoAno,
    string? NomeArquivo,
    long? UsuarioId,
    string? UsuarioNome,
    DateTimeOffset DataHora,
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
    ImportacaoPendenciaArquivoDto? PendenciaGerada);

public sealed record ImportacaoPendenciaArquivoDto(string Codigo, string NomeArquivo, int QuantidadeLinhas);

public sealed record ImportacaoPendenciaLoteDto(
    string Codigo,
    string NomeArquivo,
    int QuantidadeLinhas,
    DateTimeOffset CriadoEm,
    string? UsuarioNome,
    string? ArquivoOrigem,
    DateTimeOffset DataOperacaoOrigem);

public sealed record MesCobrancaResumoDto(
    int MesCobranca,
    int AnoCobranca,
    int Quantidade,
    decimal ValorTotal,
    int PendenciasAbertas);

internal sealed record ImportacaoPlanilhaLinha(
    int Ordem,
    string Aba,
    int Linha,
    string Estipulante,
    string Matricula,
    string Nome,
    string Cpf,
    int CompetenciaMes,
    int CompetenciaAno,
    string Situacao,
    string Premio,
    string Cobrador,
    string NegocioPublicId,
    ImportacaoLinhaOriginal Original);

internal sealed record ImportacaoLinhaOriginal(
    string Estipulante,
    string Matricula,
    string Nome,
    string Cpf,
    string CompetenciaTexto,
    string AnoTexto,
    string Situacao,
    string Premio,
    string Cobrador,
    string NegocioPublicId);

internal sealed record ImportacaoPendenciaLinha(ImportacaoLinhaOriginal Original, string Motivo);

internal sealed record ImportacaoPlanilhaResultado(
    IReadOnlyList<string> AbasLidas,
    IReadOnlyList<ImportacaoPlanilhaLinha> Linhas);
