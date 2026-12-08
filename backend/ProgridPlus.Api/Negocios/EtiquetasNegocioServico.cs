using Dapper;
using Npgsql;

namespace ProgridPlus.Api.Negocios;

public sealed class EtiquetasNegocioServico(IConfiguration configuration)
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Missing DefaultConnection string");

    private const string Campos = "public_id AS PublicId, nome AS Nome, cor AS Cor";

    public async Task<IReadOnlyList<EtiquetaNegocioDto>> ListarAsync(CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        return (await conn.QueryAsync<EtiquetaNegocioDto>(new CommandDefinition(
            $"SELECT {Campos} FROM crm.etiqueta_negocio WHERE ativo ORDER BY id",
            cancellationToken: ct))).AsList();
    }

    public async Task<EtiquetaNegocioDto> CriarAsync(SalvarEtiquetaNegocioCommand cmd, long usuarioId, CancellationToken ct)
    {
        var (nome, nomeNormalizado, cor) = EtiquetaNegocioValidacao.Normalizar(cmd);
        await using var conn = new NpgsqlConnection(_connectionString);
        return await conn.QuerySingleAsync<EtiquetaNegocioDto>(new CommandDefinition(
            $"""
            INSERT INTO crm.etiqueta_negocio (nome, nome_normalizado, cor, criado_por)
            VALUES (@nome, @nomeNormalizado, @cor, @usuarioId)
            RETURNING {Campos};
            """, new { nome, nomeNormalizado, cor, usuarioId }, cancellationToken: ct));
    }

    public async Task<EtiquetaNegocioDto?> EditarAsync(Guid publicId, SalvarEtiquetaNegocioCommand cmd, CancellationToken ct)
    {
        var (nome, nomeNormalizado, cor) = EtiquetaNegocioValidacao.Normalizar(cmd);
        await using var conn = new NpgsqlConnection(_connectionString);
        return await conn.QuerySingleOrDefaultAsync<EtiquetaNegocioDto>(new CommandDefinition(
            $"""
            UPDATE crm.etiqueta_negocio
            SET nome = @nome, nome_normalizado = @nomeNormalizado, cor = @cor, atualizado_em = clock_timestamp()
            WHERE public_id = @publicId AND ativo
            RETURNING {Campos};
            """, new { publicId, nome, nomeNormalizado, cor }, cancellationToken: ct));
    }

    public async Task<bool> DesativarAsync(Guid publicId, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        return await conn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE crm.etiqueta_negocio SET ativo = false, atualizado_em = clock_timestamp()
            WHERE public_id = @publicId AND ativo;
            """, new { publicId }, cancellationToken: ct)) > 0;
    }

    public async Task<bool> AlterarVinculoAsync(Guid publicId, Guid? etiquetaPublicId, long usuarioId, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var negocio = await conn.QuerySingleOrDefaultAsync<NegocioEtiquetaRow>(new CommandDefinition(
            """
            SELECT n.id AS Id, n.etiqueta_id AS EtiquetaId, e.nome AS NomeEtiqueta
            FROM crm.negocio n
            LEFT JOIN crm.etiqueta_negocio e ON e.id = n.etiqueta_id
            WHERE n.public_id = @publicId AND n.ativo AND n.deleted_at IS NULL
            FOR UPDATE OF n;
            """, new { publicId }, transaction: tx, cancellationToken: ct));

        if (negocio is null)
            return false;

        EtiquetaRow? etiqueta = null;
        if (etiquetaPublicId.HasValue)
        {
            etiqueta = await conn.QuerySingleOrDefaultAsync<EtiquetaRow>(new CommandDefinition(
                """
                SELECT id AS Id, nome AS Nome
                FROM crm.etiqueta_negocio
                WHERE public_id = @etiquetaPublicId AND ativo
                FOR SHARE;
                """, new { etiquetaPublicId }, transaction: tx, cancellationToken: ct));
            if (etiqueta is null)
                throw new InvalidOperationException("A etiqueta selecionada não existe ou está desativada.");
        }

        if (negocio.EtiquetaId == etiqueta?.Id)
            return true;

        var descricao = etiqueta is null
            ? $"Etiqueta \"{negocio.NomeEtiqueta}\" removida."
            : negocio.EtiquetaId is null
                ? $"Etiqueta \"{etiqueta.Nome}\" aplicada."
                : $"Etiqueta alterada de \"{negocio.NomeEtiqueta}\" para \"{etiqueta.Nome}\".";

        await conn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE crm.negocio SET etiqueta_id = @etiquetaId, updated_at = clock_timestamp() WHERE id = @negocioId;

            INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em)
            VALUES (@negocioId, @usuarioId, 'etiqueta_alterada', @descricao, clock_timestamp());
            """,
            new { negocioId = negocio.Id, etiquetaId = etiqueta?.Id, usuarioId, descricao },
            transaction: tx, cancellationToken: ct));

        await tx.CommitAsync(ct);
        return true;
    }

    private sealed record NegocioEtiquetaRow(long Id, long? EtiquetaId, string? NomeEtiqueta);
    private sealed record EtiquetaRow(long Id, string Nome);
}
