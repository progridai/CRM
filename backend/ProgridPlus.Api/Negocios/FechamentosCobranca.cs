using System.Globalization;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Negocios;

public sealed record FechamentoCobrancaDto(string Mes, string FechadoPor, DateTime FechadoEm);

internal static class FechamentosCobranca
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    private const string ConsultaSql = """
        SELECT (periodo / 100)::text || '-' || lpad((periodo % 100)::text, 2, '0') AS Mes,
               fechado_por_nome AS FechadoPor, fechado_em AS FechadoEm
        FROM crm.fechamento_mes_cobranca
        """;

    internal static Task<FechamentoCobrancaDto?> ObterAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        int periodo, CancellationToken ct) =>
        conn.QuerySingleOrDefaultAsync<FechamentoCobrancaDto>(new CommandDefinition(
            ConsultaSql + " WHERE periodo = @periodo", new { periodo }, tx, cancellationToken: ct));

    internal static async Task<IReadOnlyList<FechamentoCobrancaDto>> ListarAsync(NpgsqlConnection conn,
        NpgsqlTransaction? tx, CancellationToken ct) =>
        (await conn.QueryAsync<FechamentoCobrancaDto>(new CommandDefinition(
            ConsultaSql + " ORDER BY periodo DESC", transaction: tx, cancellationToken: ct))).AsList();

    internal static Task RegistrarAsync(NpgsqlConnection conn, NpgsqlTransaction tx, int periodo,
        long usuarioId, string nome, long operacaoId, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm.fechamento_mes_cobranca (periodo, fechado_por_usuario_id, fechado_por_nome, importacao_operacao_id)
            VALUES (@periodo, @usuarioId, @nome, @operacaoId);
            """, new { periodo, usuarioId, nome, operacaoId }, tx, cancellationToken: ct));

    internal static string MesIso(int periodo) => FormattableString.Invariant($"{periodo / 100:D4}-{periodo % 100:D2}");

    internal static string MensagemMesFechado(FechamentoCobrancaDto fechamento)
    {
        var mes = DateOnly.ParseExact(fechamento.Mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fechamento.FechadoEm, DateTimeKind.Utc), SaoPaulo);
        return FormattableString.Invariant(
            $"O mês de cobrança {mes:MM/yyyy} foi fechado para importação em {local:dd/MM/yyyy} às {local:HH:mm} por {fechamento.FechadoPor}. Não é possível importar nesse mês.");
    }
}
