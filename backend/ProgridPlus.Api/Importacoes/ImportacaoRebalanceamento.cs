using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProgridPlus.Api.Importacoes;

internal static class ImportacaoRebalanceamento
{
    internal sealed record Parametros(string Modo, int? QuantidadeClientes = null, int? Percentual = null);
    internal sealed record Cliente(long Id, long OperadorId, decimal Valor, int Prioridade, bool Movivel = true);
    internal sealed record Movimento(long ClienteId, long De, long Para);
    internal sealed record Resultado(Movimento[] Movimentos, bool Insuficiente);

    private const int PrioridadePromessa = 3;

    private static readonly JsonSerializerOptions OpcoesJson = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
    };

    public static Parametros? LerParametros(string? json, bool administrador)
    {
        if (json is null) return null;
        if (!administrador) throw new UnauthorizedAccessException("Somente administradores podem rebalancear a importação.");

        Parametros? parametros;
        try { parametros = JsonSerializer.Deserialize<Parametros>(json, OpcoesJson); }
        catch (JsonException ex) { throw new ArgumentException("Parâmetros de rebalanceamento inválidos.", ex); }

        return parametros switch
        {
            { Modo: "equilibrar", QuantidadeClientes: null, Percentual: null } => parametros,
            { Modo: "transferir", QuantidadeClientes: >= 1, Percentual: null } => parametros,
            { Modo: "transferir", QuantidadeClientes: null, Percentual: >= 1 and <= 50 } => parametros,
            _ => throw new ArgumentException("Use Equilibrar ou informe uma quantidade inteira de clientes ou um percentual de 1 a 50 para Transferir."),
        };
    }

    public static bool PodeReiniciar(bool vinculoNoMes, bool vinculoOutroMes, bool temAtividade, bool temHistoricoExtra) =>
        vinculoNoMes && !vinculoOutroMes && !temAtividade && !temHistoricoExtra;

    public static int Prioridade(bool temAtividade, bool temAtividadeRecente, bool temPromessa) =>
        temPromessa ? PrioridadePromessa : temAtividadeRecente ? 2 : temAtividade ? 1 : 0;

    private static readonly IComparer<Cliente> OrdemMovimento = Comparer<Cliente>.Create((a, b) =>
        (a.Prioridade, -a.Valor, a.Id).CompareTo((b.Prioridade, -b.Valor, b.Id)));

    public static Resultado Planejar(Parametros parametros, IReadOnlyList<long> participantes,
        IReadOnlyList<Cliente> clientes, decimal valorTotalCarga)
    {
        if (participantes.Count < 2) return new Resultado([], true);

        var porOperador = clientes.ToLookup(c => c.OperadorId);
        var carteiras = participantes.Distinct().Order().Select(id => new Carteira(id, porOperador[id])).ToArray();
        if (carteiras.Length < 2) return new Resultado([], true);

        var vazias = carteiras.Where(c => c.Quantidade == 0).ToArray();
        var doadoras = carteiras.Where(c => c.Quantidade > 0).ToArray();

        // Garanta primeiro um cliente por destinatária, antes de tentar preencher metas maiores.
        foreach (var destino in vazias)
            TransferirUm(doadoras, destino);

        if (parametros.Modo == "transferir")
        {
            var metaValor = valorTotalCarga * (parametros.Percentual ?? 0) / 100m;
            bool AtingiuMeta(Carteira carteira) => parametros.QuantidadeClientes is int quantidade
                ? carteira.Quantidade >= quantidade : carteira.Valor >= metaValor && carteira.Quantidade > 0;

            var houveTransferencia = true;
            while (houveTransferencia)
            {
                houveTransferencia = false;
                foreach (var destino in vazias.Where(c => !AtingiuMeta(c)))
                    houveTransferencia |= TransferirUm(doadoras, destino);
            }
            return new Resultado(Movimentos(carteiras), vazias.Any(c => !AtingiuMeta(c)));
        }

        var limite = Math.Min(20_000, clientes.Count * 2);
        for (var i = 0; i < limite; i++)
        {
            var destino = carteiras.MinBy(c => (c.Valor, c.Id))!;
            var maiorValor = carteiras.Max(c => c.Valor);
            if (maiorValor <= destino.Valor) break;
            var candidatas = carteiras.Where(c => c.Quantidade > 1 && c.Valor == maiorValor);
            if (!MoverPreferido(candidatas, destino, (cliente, _) => cliente.Valor < maiorValor - destino.Valor)) break;
        }
        return new Resultado(Movimentos(carteiras), carteiras.Any(c => c.Quantidade == 0));
    }

    private static bool TransferirUm(IEnumerable<Carteira> doadoras, Carteira destino) =>
        MoverPreferido(doadoras.Where(c => c.Quantidade > 1).OrderByDescending(c => c.Valor).ThenBy(c => c.Id),
            destino, (_, _) => true);

    private static bool MoverPreferido(IEnumerable<Carteira> doadoras, Carteira destino, Func<Cliente, Carteira, bool> podeMover)
    {
        (Carteira Origem, Cliente Cliente)? comPromessa = null;
        foreach (var origem in doadoras)
        {
            var cliente = origem.Moveis.FirstOrDefault(c => podeMover(c, origem));
            if (cliente is null) continue;
            if (cliente.Prioridade < PrioridadePromessa)
            {
                origem.Mover(cliente, destino);
                return true;
            }
            comPromessa ??= (origem, cliente);
        }
        if (comPromessa is not { } ultimoRecurso) return false;
        ultimoRecurso.Origem.Mover(ultimoRecurso.Cliente, destino);
        return true;
    }

    private static Movimento[] Movimentos(IEnumerable<Carteira> carteiras) => carteiras
        .SelectMany(c => c.Moveis.Where(cliente => cliente.OperadorId != c.Id)
            .Select(cliente => new Movimento(cliente.Id, cliente.OperadorId, c.Id)))
        .OrderBy(m => m.ClienteId).ToArray();

    private sealed class Carteira(long id, IEnumerable<Cliente> clientes)
    {
        public long Id { get; } = id;
        public decimal Valor { get; private set; } = clientes.Sum(c => c.Valor);
        public int Quantidade { get; private set; } = clientes.Count();
        public SortedSet<Cliente> Moveis { get; } = new(clientes.Where(c => c.Movivel), OrdemMovimento);

        public void Mover(Cliente cliente, Carteira destino)
        {
            Moveis.Remove(cliente);
            Valor -= cliente.Valor;
            Quantidade--;
            destino.Moveis.Add(cliente);
            destino.Valor += cliente.Valor;
            destino.Quantidade++;
        }
    }
}
