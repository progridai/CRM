using System.Text;
using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Negocios;

public sealed record OcultarNegocioCommand(bool TodosDoCliente = false, string? Motivo = null);

public sealed partial class NegocioComando
{
    public Task<bool> OcultarAsync(Guid publicId, OcultarNegocioCommand comando, long usuarioId, CancellationToken ct)
    {
        var motivo = comando.Motivo?.Trim();
        if (motivo is not null && (motivo.Contains('\0') || motivo.EnumerateRunes().Count() > 500))
            throw new ArgumentException("Informe um motivo válido com até 500 caracteres.");

        return AlterarOcultacaoAsync(publicId, ocultar: true, comando.TodosDoCliente,
            string.IsNullOrEmpty(motivo) ? null : motivo, usuarioId, ct);
    }

    public Task<bool> ReexibirAsync(Guid publicId, long usuarioId, CancellationToken ct) =>
        AlterarOcultacaoAsync(publicId, ocultar: false, todosDoCliente: false, motivo: null, usuarioId, ct);

    private async Task<bool> AlterarOcultacaoAsync(
        Guid publicId, bool ocultar, bool todosDoCliente, string? motivo, long usuarioId, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        // A mesma ordem de bloqueio evita deadlocks entre ocultações simultâneas da mesma carteira.
        var alvos = await conn.QueryAsync<AlvoOcultacao>(new CommandDefinition("""
            SELECT n.id AS Id, n.public_id AS PublicId
            FROM crm.negocio n
            JOIN crm.negocio alvo ON alvo.public_id = @publicId AND alvo.ativo AND alvo.deleted_at IS NULL
            WHERE n.ativo AND n.deleted_at IS NULL
              AND (n.id = alvo.id OR (@todosDoCliente AND n.cliente_id = alvo.cliente_id))
            ORDER BY n.id
            FOR UPDATE OF n;
            """, new { publicId, todosDoCliente }, tx, cancellationToken: ct));

        if (!alvos.Any(alvo => alvo.PublicId == publicId))
            return false;

        var descricao = ocultar ? "Negócio ocultado manualmente." : "Ocultação manual removida.";
        if (motivo is not null)
            descricao += $" Motivo: {motivo}";

        // Não alterar updated_at. A listagem o usa como data de recuperação quando não há evento de quitação.
        await conn.ExecuteAsync(new CommandDefinition("""
            WITH alterados AS (
                UPDATE crm.negocio
                SET ocultado_manualmente = @ocultar,
                    ocultado_em = CASE WHEN @ocultar THEN statement_timestamp() END,
                    ocultado_por = CASE WHEN @ocultar THEN @usuarioId END,
                    motivo_ocultacao = @motivo
                WHERE id = ANY(@ids) AND ocultado_manualmente <> @ocultar
                RETURNING id
            )
            INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em)
            SELECT id, @usuarioId, @tipoEvento, @descricao, statement_timestamp()
            FROM alterados;
            """, new
        {
            ids = alvos.Select(alvo => alvo.Id).ToArray(),
            ocultar,
            motivo,
            usuarioId,
            tipoEvento = ocultar ? "negocio_ocultado" : "negocio_reexibido",
            descricao
        }, tx, cancellationToken: ct));

        await tx.CommitAsync(ct);
        return true;
    }

    private sealed record AlvoOcultacao(long Id, Guid PublicId);
}
