using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.Indicadores;

public sealed record IndicadoresFiltro(DateOnly? Inicio, DateOnly? Fim, string? Estipulante, string? Apolice,
    long? Cobrador, string? Etiqueta, int? Competencia, string? MesCobranca = null, int Pagina = 1, string? Etapas = null);

public sealed record MetaIndicadores(decimal Percentual);
public sealed record MetaEstipulante(decimal? Valor, decimal? Percentual, DateOnly? Prazo);
public sealed record SalvarMetaEstipulante(string ChaveEmpresa, string MesCobranca, decimal? Valor, decimal? Percentual, DateOnly? Prazo);
public sealed record OpcaoIndicador(string Valor, string Nome);
public sealed record OpcoesIndicadores(IReadOnlyList<OpcaoIndicador> Estipulantes,
    IReadOnlyList<OpcaoIndicador> Apolices, IReadOnlyList<OpcaoIndicador> Cobradores,
    IReadOnlyList<OpcaoIndicador> Etiquetas, IReadOnlyList<int> Competencias, IReadOnlyList<string> MesesCobranca)
{
    public IReadOnlyList<FechamentoCobrancaDto> Fechamentos { get; init; } = [];
}

public sealed record TotaisIndicadores(decimal Carteira, decimal Recuperado, decimal Pendente,
    decimal EncerradoSemPagamento, decimal? PercentualRecuperacao, decimal Meta,
    decimal? AtingimentoMeta, decimal? TicketMedio, int Negocios, int Quitados, int Boletos,
    DateOnly? PrazoInicial, DateOnly? PrazoFinal, int SemPrazo);
public sealed record GrupoIndicadores(string Chave, string Nome, TotaisIndicadores Totais,
    decimal? Participacao, IReadOnlyList<GrupoIndicadores> Apolices,
    MetaEstipulante? MetaEspecifica = null, int? DiasParaMeta = null);
public sealed record DiaIndicadores(DateOnly Data, decimal Carteira, decimal Recuperado, int Contatos, int Quitados);
public sealed record TotaisDiariosIndicadores(decimal Carteira, decimal Recuperado, int Contatos, int Quitados);
public sealed record ContatosIndicadores(int Ligacao, int WhatsApp, int Sms, int Total);
public sealed record ProdutividadeIndicadores(long? CobradorId, string Cobrador, TotaisIndicadores Totais,
    ContatosIndicadores Contatos);
public sealed record NegocioIndicadores(Guid PublicId, string Etapa, string Cobrador, string Estipulante,
    string Apolice, int Competencia, decimal Valor, string? Etiqueta, DateOnly LiberadoEm, string NomeCliente, string? Referencia);
public sealed record RelatorioIndicadores(DateOnly? Inicio, DateOnly Corte, decimal MetaPercentual,
    TotaisIndicadores Totais, ContatosIndicadores Contatos, int EstipulantesAtendidos, int Cobradores,
    OpcoesIndicadores Opcoes, IReadOnlyList<GrupoIndicadores> Grupos, IReadOnlyList<DiaIndicadores> Dias, TotaisDiariosIndicadores TotaisDiarios,
    IReadOnlyList<ProdutividadeIndicadores> Produtividade, IReadOnlyList<NegocioIndicadores> Negocios,
    int Pagina, int TotalPaginas, string MesCobranca);

internal sealed class NegocioIndicadorLinha
{
    public long Id { get; init; }
    public Guid PublicId { get; init; }
    public string? NomeCliente { get; init; }
    public string? Referencia { get; init; }
    public decimal Valor { get; init; }
    public string? Origem { get; init; }
    public long? OperadorId { get; init; }
    public string? Operador { get; init; }
    public int Competencia { get; init; }
    public string Etapa { get; init; } = "";
    public string EtapaCodigo { get; init; } = "";
    public string? CodigoNoCorte { get; init; }
    public bool QuitadoNoCorte { get; init; }
    public DateTime? QuitadoEm { get; init; }
    public DateTime LiberadoEm { get; init; }
    public string[] MesesCobranca { get; init; } = [];
    public DateTime? Prazo { get; init; }
    public Guid? EtiquetaId { get; init; }
    public string? Etiqueta { get; init; }
    public bool Boleto { get; init; }
}

internal sealed class ContatoIndicadorLinha
{
    public long NegocioId { get; init; }
    public long UsuarioId { get; init; }
    public string Usuario { get; init; } = "";
    public DateTime OcorridoEm { get; init; }
    public string Canal { get; init; } = "";
    public bool Integracao { get; init; }
}
