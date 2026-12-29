using System.Text.Json;

namespace ProgridPlus.Api.Importacoes;

internal sealed class EscopoSubstituicao
{
    private const string MesInteiro = "mes_inteiro";
    private const string EstipulantesSelecionados = "estipulantes";
    private readonly HashSet<string> _estipulantes;

    private EscopoSubstituicao(string tipo, IEnumerable<string> estipulantes)
    {
        Tipo = tipo;
        _estipulantes = estipulantes.ToHashSet(StringComparer.Ordinal);
        Estipulantes = _estipulantes.Order(StringComparer.Ordinal).ToArray();
    }

    public string Tipo { get; }
    public IReadOnlyList<string> Estipulantes { get; }
    internal bool Limitado => Tipo == EstipulantesSelecionados;

    public static EscopoSubstituicao? Ler(string modo, string? json)
    {
        if (modo is not ("substituir" or "limpar"))
        {
            if (json is not null)
                throw new ArgumentException("O escopo só pode ser informado nos modos Substituir e Limpar.");
            return null;
        }

        if (json is null)
            return modo == "limpar" ? null : new EscopoSubstituicao(MesInteiro, []);

        Entrada? entrada;
        try
        {
            entrada = JsonSerializer.Deserialize<Entrada>(json, JsonSerializerOptions.Web);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Informe um escopo de substituição válido.", ex);
        }

        if (entrada?.Tipo is not (MesInteiro or EstipulantesSelecionados))
            throw new ArgumentException(modo == "limpar"
                ? "Escolha limpar os estipulantes selecionados ou o mês inteiro."
                : "Escolha substituir os estipulantes selecionados ou o mês inteiro.");

        var chaves = (entrada.Estipulantes ?? []).Select(Normalizar).Where(chave => chave.Length > 0).ToArray();
        if (entrada.Tipo == EstipulantesSelecionados && chaves.Length == 0)
            throw new ArgumentException(modo == "limpar"
                ? "Selecione pelo menos um estipulante para limpar."
                : "Selecione pelo menos um estipulante para substituir.");
        if (entrada.Tipo == MesInteiro && chaves.Length > 0)
            throw new ArgumentException("A substituição do mês inteiro não recebe uma lista de estipulantes.");

        return new EscopoSubstituicao(entrada.Tipo, chaves);
    }

    public static ImportacaoEstipulanteDto[] Agrupar(IEnumerable<string> origens) =>
        origens.GroupBy(Normalizar, StringComparer.Ordinal)
            .Where(grupo => grupo.Key.Length > 0)
            .OrderBy(grupo => grupo.Key, StringComparer.Ordinal)
            .Select(grupo => new ImportacaoEstipulanteDto(grupo.Key, ColapsarEspacos(grupo.First()), grupo.Count()))
            .ToArray();

    public void ValidarEstipulantesDoArquivo(IEnumerable<ImportacaoEstipulanteDto> estipulantes)
    {
        if (Limitado && !_estipulantes.IsSubsetOf(estipulantes.Select(item => item.Chave)))
            throw new ArgumentException("Selecione apenas estipulantes presentes na planilha.");
    }

    public bool DeveEncerrar(string? origem, bool constaNaCarga) =>
        !constaNaCarga && (!Limitado || _estipulantes.Contains(Normalizar(origem)));

    private static string Normalizar(string? origem) =>
        ColapsarEspacos(origem).ToUpperInvariant();

    private static string ColapsarEspacos(string? origem) =>
        string.Join(" ", (origem ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private sealed record Entrada(string? Tipo, string?[]? Estipulantes);
}
