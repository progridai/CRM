using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Contatos;

internal static class IdentificadorCompartilhado
{
    internal const string Pessoa = "core.pessoa";
    internal const string Cliente = "cadastro.cliente";
    internal const string Contato = "core.pessoa_contato";

    public static Task BloquearAsync(NpgsqlConnection db, NpgsqlTransaction tx, string tabela, CancellationToken ct) =>
        db.ExecuteAsync(new CommandDefinition($"LOCK TABLE {TabelaPermitida(tabela)} IN SHARE ROW EXCLUSIVE MODE;",
            transaction: tx, cancellationToken: ct));

    // Quem chama já mantém o lock da tabela. Os INSERTs do WebApólice com identity também passam por esse lock.
    public static async Task<Reserva> ProximoAsync(NpgsqlConnection db, NpgsqlTransaction tx, string tabela, CancellationToken ct)
    {
        tabela = TabelaPermitida(tabela);
        var sequence = await db.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT pg_get_serial_sequence(@tabela, 'id');", new { tabela }, tx, cancellationToken: ct))
            ?? throw new InvalidOperationException("A sequência de identificadores do cadastro compartilhado não está configurada.");
        var id = await db.ExecuteScalarAsync<long>(new CommandDefinition($"""
            SELECT GREATEST(COALESCE((SELECT MAX(id) FROM {tabela}), 0), (SELECT last_value FROM {sequence})) + 1;
            """, transaction: tx, cancellationToken: ct));
        return new Reserva(id, sequence);
    }

    private static string TabelaPermitida(string tabela) => tabela is Pessoa or Cliente or Contato
        ? tabela : throw new ArgumentOutOfRangeException(nameof(tabela));

    internal sealed record Reserva(long Id, string Sequence)
    {
        public Task AvancarAsync(NpgsqlConnection db, NpgsqlTransaction tx, long maiorIdUsado, CancellationToken ct) =>
            db.ExecuteAsync(new CommandDefinition("SELECT setval(CAST(@sequence AS regclass), @maiorIdUsado, true);",
                new { sequence = Sequence, maiorIdUsado }, tx, cancellationToken: ct));
    }
}
