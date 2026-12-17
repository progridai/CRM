using Dapper;
using Npgsql;
using Microsoft.Extensions.Configuration;

namespace ProgridPlus.Api.Negocios;

public sealed class AtividadeAtalhoComando(IConfiguration configuration)
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection") 
        ?? throw new InvalidOperationException("DefaultConnection is missing");
    public async Task<Guid> CriarAsync(SalvarAtividadeAtalhoCommand cmd, CancellationToken ct = default)
    {
        cmd = Validar(cmd);
        const string sql = """
            INSERT INTO crm.atividade_atalho (nome, tipo, titulo_padrao, descricao_padrao, ordem, ativo)
            VALUES (@Nome, @Tipo, @TituloPadrao, @DescricaoPadrao, @Ordem, @Ativo)
            RETURNING public_id;
            """;

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        await AtividadeTipoServico.ValidarTipoManualAsync(conn, tx, cmd.Tipo, ct);
        var publicId = await conn.QuerySingleAsync<Guid>(new CommandDefinition(sql, cmd, tx, cancellationToken: ct));
        await tx.CommitAsync(ct);
        return publicId;
    }

    public async Task AtualizarAsync(Guid publicId, SalvarAtividadeAtalhoCommand cmd, CancellationToken ct = default)
    {
        cmd = Validar(cmd);
        const string sql = """
            UPDATE crm.atividade_atalho
            SET nome = @Nome,
                tipo = @Tipo,
                titulo_padrao = @TituloPadrao,
                descricao_padrao = @DescricaoPadrao,
                ordem = @Ordem,
                ativo = @Ativo,
                updated_at = NOW()
            WHERE public_id = @PublicId;
            """;

        var p = new DynamicParameters(cmd);
        p.Add("PublicId", publicId);

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        await AtividadeTipoServico.ValidarTipoManualAsync(conn, tx, cmd.Tipo, ct);
        var rows = await conn.ExecuteAsync(new CommandDefinition(sql, p, tx, cancellationToken: ct));
        if (rows == 0)
            throw new KeyNotFoundException("Atalho não encontrado.");
        await tx.CommitAsync(ct);
    }

    public async Task ExcluirAsync(Guid publicId, CancellationToken ct = default)
    {
        var sql = "DELETE FROM crm.atividade_atalho WHERE public_id = @PublicId;";
        await using var conn = new NpgsqlConnection(_connectionString);
        var rows = await conn.ExecuteAsync(new CommandDefinition(sql, new { PublicId = publicId }, cancellationToken: ct));
        if (rows == 0)
            throw new KeyNotFoundException("Atalho não encontrado.");
    }
    private static SalvarAtividadeAtalhoCommand Validar(SalvarAtividadeAtalhoCommand cmd)
    {
        var nome = cmd.Nome?.Trim();
        var titulo = cmd.TituloPadrao?.Trim();
        if (string.IsNullOrEmpty(nome) || nome.Length > 100)
            throw new ArgumentException("Informe um nome de até 100 caracteres.");
        if (string.IsNullOrEmpty(titulo) || titulo.Length > 150)
            throw new ArgumentException("Informe um título de até 150 caracteres.");
        if (string.IsNullOrWhiteSpace(cmd.Tipo))
            throw new ArgumentException("Selecione um tipo de atividade.");

        return cmd with { Nome = nome, TituloPadrao = titulo, DescricaoPadrao = cmd.DescricaoPadrao?.Trim() };
    }
}
