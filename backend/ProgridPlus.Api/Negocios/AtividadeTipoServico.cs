using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ProgridPlus.Api.Data;

namespace ProgridPlus.Api.Negocios;

public sealed record AtividadeTipoDto(Guid PublicId, string Codigo, string Nome, string Icone, string Cor,
    bool Ativo, bool Protegido, bool Sistema, int Ordem);

public sealed record SalvarAtividadeTipoCommand(string Nome, string Icone, string Cor);

public sealed partial class AtividadeTipoServico(CrmDbContext db)
{
    private static readonly HashSet<string> Icones =
        ["mensagem", "telefone", "pagamento", "anotacao", "email", "sistema", "calendario", "tarefa"];
    private static readonly HashSet<string> Cores =
        ["indigo", "azul", "verde", "ambar", "roxo", "rosa", "turquesa", "cinza"];

    public Task<List<AtividadeTipoDto>> ListarAsync(bool incluirInativos, CancellationToken ct) =>
        db.Set<AtividadeTipo>().AsNoTracking().Where(tipo => incluirInativos || tipo.Ativo)
            .OrderBy(tipo => tipo.Ordem).ThenBy(tipo => tipo.Nome).ThenBy(tipo => tipo.Codigo)
            .Select(tipo => new AtividadeTipoDto(tipo.PublicId, tipo.Codigo, tipo.Nome, tipo.Icone, tipo.Cor,
                tipo.Ativo, tipo.Protegido, tipo.Sistema, tipo.Ordem)).ToListAsync(ct);

    public async Task<AtividadeTipoDto> CriarAsync(SalvarAtividadeTipoCommand cmd, long usuarioId, CancellationToken ct)
    {
        var nome = Validar(cmd);
        var codigo = GerarCodigo(nome);
        if (await db.Set<AtividadeTipo>().AnyAsync(tipo => tipo.Codigo == codigo, ct))
            throw new AtividadeTipoConflitoException("Já existe um tipo com esse código. Escolha outro nome.");

        var agora = DateTime.UtcNow;
        var tipo = new AtividadeTipo
        {
            PublicId = Guid.NewGuid(), Codigo = codigo, Nome = nome, Icone = cmd.Icone, Cor = cmd.Cor,
            CriadoEm = agora, AtualizadoEm = agora, CriadoPor = usuarioId, AtualizadoPor = usuarioId
        };
        db.Add(tipo);
        await db.SaveChangesAsync(ct);
        return ParaDto(tipo);
    }

    public async Task<AtividadeTipoDto?> EditarAsync(Guid publicId, SalvarAtividadeTipoCommand cmd, long usuarioId, CancellationToken ct)
    {
        var nome = Validar(cmd);
        var tipo = await db.Set<AtividadeTipo>().SingleOrDefaultAsync(tipo => tipo.PublicId == publicId, ct);
        if (tipo is null) return null;
        tipo.Nome = nome;
        tipo.Icone = cmd.Icone;
        tipo.Cor = cmd.Cor;
        await SalvarAlteracaoAsync(tipo, usuarioId, ct);
        return ParaDto(tipo);
    }

    public async Task<AtividadeTipoDto?> AlterarStatusAsync(Guid publicId, bool ativo, long usuarioId, CancellationToken ct)
    {
        var tipo = await db.Set<AtividadeTipo>().SingleOrDefaultAsync(tipo => tipo.PublicId == publicId, ct);
        if (tipo is null) return null;
        if (tipo.Sistema && !ativo)
            throw new AtividadeTipoConflitoException("O tipo Sistema precisa permanecer ativo.");
        tipo.Ativo = ativo;
        await SalvarAlteracaoAsync(tipo, usuarioId, ct);
        return ParaDto(tipo);
    }

    public async Task<bool> ExcluirAsync(Guid publicId, CancellationToken ct)
    {
        var tipo = await db.Set<AtividadeTipo>().SingleOrDefaultAsync(tipo => tipo.PublicId == publicId, ct);
        if (tipo is null) return false;
        if (tipo.Protegido)
            throw new AtividadeTipoConflitoException("Tipos protegidos não podem ser excluídos.");

        db.Remove(tipo);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private Task SalvarAlteracaoAsync(AtividadeTipo tipo, long usuarioId, CancellationToken ct)
    {
        tipo.AtualizadoEm = DateTime.UtcNow;
        tipo.AtualizadoPor = usuarioId;
        return db.SaveChangesAsync(ct);
    }

    internal static async Task ValidarTipoManualAsync(NpgsqlConnection conn, NpgsqlTransaction tx, string? codigo, CancellationToken ct)
    {
        const string mensagem = "Selecione um tipo de atividade ativo disponível para registro manual.";
        if (string.IsNullOrWhiteSpace(codigo)) throw new ArgumentException(mensagem);

        const string sql = """
            SELECT true FROM crm.atividade_tipo
            WHERE codigo = @codigo AND ativo AND NOT sistema
            FOR SHARE;
            """;
        if (!await conn.QuerySingleOrDefaultAsync<bool>(new CommandDefinition(sql, new { codigo }, tx, cancellationToken: ct)))
            throw new ArgumentException(mensagem);
    }

    private static AtividadeTipoDto ParaDto(AtividadeTipo tipo) =>
        new(tipo.PublicId, tipo.Codigo, tipo.Nome, tipo.Icone, tipo.Cor, tipo.Ativo, tipo.Protegido, tipo.Sistema, tipo.Ordem);

    private static string Validar(SalvarAtividadeTipoCommand cmd)
    {
        var nome = cmd.Nome?.Trim();
        if (string.IsNullOrEmpty(nome) || nome.Length > 100)
            throw new ArgumentException("Informe um nome de até 100 caracteres.");
        if (!Icones.Contains(cmd.Icone) || !Cores.Contains(cmd.Cor))
            throw new ArgumentException("Selecione um ícone e uma cor disponíveis.");
        return nome;
    }

    internal static string GerarCodigo(string nome)
    {
        var semAcentos = string.Concat(nome.Normalize(NormalizationForm.FormD)
            .Where(letra => CharUnicodeInfo.GetUnicodeCategory(letra) != UnicodeCategory.NonSpacingMark));
        var codigo = Separadores().Replace(semAcentos.ToLowerInvariant(), "-").Trim('-');
        if (codigo.Length is 0 or > 50)
            throw new ArgumentException("O nome deve gerar um código de 1 a 50 caracteres com letras de A a Z ou números.");
        return codigo;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex Separadores();
}

public sealed class AtividadeTipoConflitoException(string mensagem) : Exception(mensagem);
