namespace ProgridPlus.Api.Contatos;

/// <summary>
/// Representa um cliente do cadastro compartilhado e seus dados exibidos no CRM.
/// </summary>
public sealed record ContatoDto(
    Guid   ClientePublicId,    // cadastro.cliente.public_id — identificador preferencial
    long   PessoaId,           // core.pessoa.id — mantido para compatibilidade
    string Nome,
    string Documento,
    int    TipoPessoa,         // 1 = Física, 2 = Jurídica
    string TelefonePrincipal,
    IReadOnlyList<ContatoTelefoneDto> Telefones,
    string Origem,
    decimal TotalEmDebito,
    string StatusGeral,
    string StatusCodigo,
    string? StatusCorHex,
    ClienteObservacaoDto? ObservacaoCliente = null,
    int NegociosEmAberto = 0,
    IReadOnlyList<NegocioAbertoContatoDto>? ParcelasAbertas = null
);

public sealed record NegocioAbertoContatoDto(Guid PublicId, int CompetenciaAno, int CompetenciaMes, decimal Valor);

public sealed record ContatoTelefoneDto(
    long Id,
    string Tipo,
    string Valor,
    bool Principal,
    string? Observacao = null
);

/// <summary>
/// Envelope paginado de contatos.
/// </summary>
public sealed record ContatosPaginadosDto(
    int             Total,
    int             Pagina,
    int             TamanhoPagina,
    List<ContatoDto> Itens
);
