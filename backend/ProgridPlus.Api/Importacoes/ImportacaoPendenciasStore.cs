using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Importacoes;

internal static class ImportacaoPendenciasStore
{
    private const string AlfabetoCodigo = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private static readonly JsonSerializerOptions FormatoLinhas = new() { Converters = { new TextoJsonbConverter() } };

    public static async Task<long?> ValidarOperacaoAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        string modo, string? codigo, string nomeArquivo, int mes, int ano, bool bloquearLote, CancellationToken ct)
    {
        if (modo == "substituir")
        {
            var temPendencias = await conn.ExecuteScalarAsync<bool>(new CommandDefinition("""
                SELECT EXISTS (SELECT 1 FROM crm.importacao_pendencia_lote
                    WHERE ano_cobranca = @Ano AND mes_cobranca = @Mes AND status = 'ABERTO');
                """, new { Ano = ano, Mes = mes }, tx, cancellationToken: ct));
            if (temPendencias)
                throw new ArgumentException("O mês tem pendências abertas. Resolva ou descarte os lotes antes de substituir a carga.");
        }

        if (modo != "pendencias") return null;

        const string sql = """
            SELECT id AS Id, nome_arquivo AS NomeArquivo, status AS Status
            FROM crm.importacao_pendencia_lote
            WHERE codigo = @Codigo AND ano_cobranca = @Ano AND mes_cobranca = @Mes
            """;
        var lote = await conn.QuerySingleOrDefaultAsync<LoteParaReimportar>(new CommandDefinition(
            bloquearLote ? sql + " FOR UPDATE" : sql,
            new { Codigo = codigo, Ano = ano, Mes = mes }, tx, cancellationToken: ct));
        if (lote is null || lote.Status != "ABERTO")
            throw new ArgumentException("O lote de pendências não está aberto para este mês de cobrança.");
        ValidarNomeArquivo(nomeArquivo, lote.NomeArquivo);
        return lote.Id;
    }

    internal static void ValidarNomeArquivo(string nomeArquivo, string nomeEsperado)
    {
        if (!string.Equals(Path.GetFileName(nomeArquivo), nomeEsperado, StringComparison.Ordinal))
            throw new ArgumentException("Este não é o arquivo esperado para reimportação.");
    }

    public static async Task<ImportacaoPendenciaArquivoDto> CriarAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        int mes, int ano, long operacao, long? loteAnterior, long usuario, ImportacaoPendenciaLinha[] linhas, CancellationToken ct)
    {
        var json = SerializarLinhas(linhas);
        for (var tentativa = 0; tentativa < 5; tentativa++)
        {
            var codigo = RandomNumberGenerator.GetString(AlfabetoCodigo, 8);
            var nomeArquivo = FormattableString.Invariant($"pendencias-{ano:D4}-{mes:D2}-{codigo}.xlsx");
            var inseridos = await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO crm.importacao_pendencia_lote (codigo, mes_cobranca, ano_cobranca, operacao_origem_id,
                    lote_anterior_id, nome_arquivo, quantidade_linhas, linhas, criado_por_usuario_id)
                VALUES (@Codigo, @Mes, @Ano, @Operacao, @LoteAnterior, @NomeArquivo, @Quantidade, CAST(@Json AS jsonb), @Usuario)
                ON CONFLICT (codigo) DO NOTHING;
                """, new { Codigo = codigo, Mes = mes, Ano = ano, Operacao = operacao, LoteAnterior = loteAnterior,
                    NomeArquivo = nomeArquivo, Quantidade = linhas.Length, Json = json, Usuario = usuario }, tx, cancellationToken: ct));
            if (inseridos == 1) return new ImportacaoPendenciaArquivoDto(codigo, nomeArquivo, linhas.Length);
        }

        throw new InvalidOperationException("Não foi possível gerar um código para o lote de pendências. Tente novamente.");
    }

    public static Task ConcluirAsync(NpgsqlConnection conn, NpgsqlTransaction tx, long lote, long operacao, long usuario, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            UPDATE crm.importacao_pendencia_lote
            SET status = 'CONCLUIDO', operacao_resolucao_id = @Operacao, encerrado_por_usuario_id = @Usuario, encerrado_em = now()
            WHERE id = @Lote AND status = 'ABERTO';
            """, new { Lote = lote, Operacao = operacao, Usuario = usuario }, tx, cancellationToken: ct));

    public static Task CancelarAbertosAsync(NpgsqlConnection conn, NpgsqlTransaction tx,
        int mes, int ano, long operacao, long usuario, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            UPDATE crm.importacao_pendencia_lote
            SET status = 'CANCELADO', operacao_resolucao_id = @Operacao, encerrado_por_usuario_id = @Usuario, encerrado_em = now()
            WHERE ano_cobranca = @Ano AND mes_cobranca = @Mes AND status = 'ABERTO';
            """, new { Ano = ano, Mes = mes, Operacao = operacao, Usuario = usuario }, tx, cancellationToken: ct));

    internal static string SerializarLinhas(ImportacaoPendenciaLinha[] linhas) => JsonSerializer.Serialize(linhas, FormatoLinhas);

    internal static ImportacaoPendenciaLinha[] LerLinhas(string json) =>
        JsonSerializer.Deserialize<ImportacaoPendenciaLinha[]>(json, FormatoLinhas)
        ?? throw new InvalidDataException("As linhas do lote de pendências estão indisponíveis.");

    private sealed record LoteParaReimportar(long Id, string NomeArquivo, string Status);

    // O XLSX pode conter NUL escapado. JSONB rejeita NUL mesmo escapado, então codificamos só os textos que precisam.
    private sealed class TextoJsonbConverter : JsonConverter<string>
    {
        private const char Marcador = '\u0001';

        public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var texto = reader.GetString()!;
            return texto.StartsWith(Marcador) ? Encoding.UTF8.GetString(Convert.FromBase64String(texto[1..])) : texto;
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Contains('\0') || value.StartsWith(Marcador)
                ? Marcador + Convert.ToBase64String(Encoding.UTF8.GetBytes(value)) : value);
    }
}
