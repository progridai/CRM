using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Voip;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class VoipAtividadesTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LigacaoAceitaPreservaSucessoMesmoSeAtividadeFalhar(bool falharRegistro)
    {
        await using var db = CriarDb();
        var negocioId = Guid.NewGuid();
        var atividades = new List<VoipServico.AtividadeLigacao>();

        var resposta = await CriarServico(db).LigarAsync(new(" (104) ", "(11) 91234-5678", negocioId.ToString()), 23,
            (id, _) =>
            {
                Assert.Equal(negocioId, id);
                return Task.FromResult<VoipServico.NegocioLigacao?>(new(47, 55));
            },
            (ramal, destino) =>
            {
                Assert.Equal("104", ramal);
                Assert.Equal("11912345678", destino);
                Assert.Empty(atividades);
                return Task.FromResult(202);
            },
            (atividade, _) =>
            {
                atividades.Add(atividade);
                return falharRegistro ? Task.FromException(new InvalidOperationException("Falha simulada")) : Task.CompletedTask;
            }, default);

        Assert.Equal("Chamada iniciada! Atenda no ramal 104.", resposta.Mensagem);
        var atividade = Assert.Single(atividades);
        var chamada = Assert.Single(db.Set<VoipChamada>());
        Assert.Equal("aceito", chamada.Status);
        Assert.Equal(202, chamada.HttpStatus);
        Assert.Equal(chamada.Id, atividade.ChamadaId);
        Assert.Equal(chamada.CriadoEm, atividade.OcorridoEm);
        Assert.Equal(47, atividade.NegocioId);
        Assert.Equal(55, atividade.ClienteId);
        Assert.Equal(23, atividade.UsuarioId);
        Assert.Equal("ligacao", atividade.Tipo);
        Assert.Equal("Ligação via Discador VoIP", atividade.Titulo);
        Assert.Equal("Ligação aceita pela Sisnetsul. Destino: 11912345678. Ramal: 104.", atividade.Descricao);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("invalido", false)]
    [InlineData("00000000-0000-0000-0000-000000000000", false)]
    [InlineData("312c285b-d95a-44bb-bb2b-c385b4cda0e6", true)]
    public async Task LigacaoSemNegocioValidoGravaHistoricoSemRegistrarAtividade(string? negocio, bool deveConsultar)
    {
        await using var db = CriarDb();
        var consultas = 0;
        var disparos = 0;
        var registros = 0;

        var resposta = await CriarServico(db).LigarAsync(new("104", "11912345678", negocio), 23,
            (_, _) =>
            {
                consultas++;
                return Task.FromResult<VoipServico.NegocioLigacao?>(null);
            },
            (_, _) =>
            {
                disparos++;
                return Task.FromResult(202);
            },
            (_, _) =>
            {
                registros++;
                return Task.CompletedTask;
            }, default);

        Assert.Equal("Chamada iniciada! Atenda no ramal 104.", resposta.Mensagem);
        Assert.Equal(deveConsultar ? 1 : 0, consultas);
        Assert.Equal(1, disparos);
        Assert.Equal(0, registros);
        db.ChangeTracker.Clear();
        var chamada = Assert.Single(db.Set<VoipChamada>());
        Assert.Null(chamada.NegocioId);
        Assert.Null(chamada.ClienteId);
        Assert.Equal(23, chamada.UsuarioId);
        Assert.Equal("aceito", chamada.Status);
        Assert.Equal(202, chamada.HttpStatus);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LigacaoRejeitadaFicaNoHistoricoSemCriarAtividade(bool comNegocio)
    {
        await using var db = CriarDb();
        var registros = 0;
        var falha = new VoipFalha(502, "provedor", "Ligação recusada.");

        var erro = await Assert.ThrowsAsync<VoipFalha>(() => CriarServico(db).LigarAsync(
            new("104", "11912345678", comNegocio ? Guid.NewGuid().ToString() : null), 23,
            (_, _) => Task.FromResult<VoipServico.NegocioLigacao?>(new(47, 55)),
            (_, _) => Task.FromException<int>(falha),
            (_, _) =>
            {
                registros++;
                return Task.CompletedTask;
            }, default));

        Assert.Same(falha, erro);
        Assert.Equal(0, registros);
        db.ChangeTracker.Clear();
        var chamada = Assert.Single(db.Set<VoipChamada>());
        Assert.Equal("erro", chamada.Status);
        Assert.Equal(comNegocio ? 47L : (long?)null, chamada.NegocioId);
    }

    private static CrmDbContext CriarDb() => new(new DbContextOptionsBuilder<CrmDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static VoipServico CriarServico(CrmDbContext db)
    {
        var config = new ConfigurationBuilder().Build();
        return new VoipServico(config, new VoipSegredo(config),
            new VoipClient(null!, NullLogger<VoipClient>.Instance, new Microsoft.AspNetCore.Http.HttpContextAccessor()),
            db, NullLogger<VoipServico>.Instance);
    }
}
