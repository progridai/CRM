using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using ProgridPlus.Api.Controllers;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Suporte;
using Xunit;

namespace ProgridPlus.Api.Tests;

public sealed class SuporteLeituraTests
{
    private static readonly DateTime Inicio = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ListaSomenteAsVinteMaisAntigasDoAssistenteAindaNaoLidasDoUsuario()
    {
        await using var db = CriarBancoEmMemoria();
        var conversa = CriarConversa("dono", "duvida");
        var outraConversa = CriarConversa("dono");
        var conversaAlheia = CriarConversa("outro");
        var aviso = CriarMensagem(outraConversa, "assistente", 1);
        var pergunta = CriarMensagem(conversa, "usuario", 0);
        var resposta = CriarMensagem(conversa, "assistente", 2, emRespostaA: pergunta.Id);
        db.AddRange(conversa, outraConversa, conversaAlheia, aviso, pergunta, resposta,
            CriarMensagem(conversa, "assistente", 0, lidaEm: Inicio),
            CriarMensagem(conversaAlheia, "assistente", 0));
        db.AddRange(Enumerable.Range(3, 20).Reverse().Select(i => CriarMensagem(conversa, "assistente", i)));
        db.Add(new SuporteAnexo
        {
            MensagemId = aviso.Id, Nome = "aviso.pdf", Tipo = "application/pdf", Tamanho = 1,
            Conteudo = [0], TokenPublico = SuporteAnexos.GerarTokenPublico()
        });
        await db.SaveChangesAsync();

        var api = CriarController(db);
        var resultado = Assert.IsType<OkObjectResult>(await api.ListarNaoLidas(default));
        var itens = Assert.IsType<List<SuporteMensagemNaoLidaDto>>(resultado.Value);
        Assert.Equal(Enumerable.Range(1, 20).Select(i => Inicio.AddMinutes(i)), itens.Select(i => i.CriadoEm));
        Assert.Equal(aviso.Id, itens[0].Id);
        Assert.Equal(outraConversa.Id, itens[0].ConversaId);
        Assert.Equal("relato", itens[0].Modo);
        Assert.Null(itens[0].EmRespostaA);
        Assert.Equal("aviso.pdf", Assert.Single(itens[0].Anexos).Nome);
        Assert.Equal(pergunta.Id, itens[1].EmRespostaA);
        Assert.Equal("duvida", itens[1].Modo);

        await api.ListarMensagens(conversa.Id, default);
        Assert.Null(resposta.LidaEm);
        Assert.Null((await db.Set<SuporteMensagem>().AsNoTracking().SingleAsync(m => m.Id == resposta.Id)).LidaEm);
    }

    [Fact]
    public async Task FiltroParaMarcarAceitaSomenteIdsDoAssistenteAindaNaoLidosDoUsuario()
    {
        await using var db = CriarBancoEmMemoria();
        var conversa = CriarConversa("dono");
        var outraConversa = CriarConversa("outro");
        var alvo = CriarMensagem(conversa, "assistente", 1);
        var jaLida = CriarMensagem(conversa, "assistente", 0, lidaEm: Inicio);
        var naoSolicitada = CriarMensagem(conversa, "assistente", 2);
        var pergunta = CriarMensagem(conversa, "usuario", 0);
        var alheia = CriarMensagem(outraConversa, "assistente", 0);
        db.AddRange(conversa, outraConversa, alvo, jaLida, naoSolicitada, pergunta, alheia);
        await db.SaveChangesAsync();

        var conversas = db.Set<SuporteConversa>().Where(c => c.UsuarioId == "dono");
        var filtro = SuporteLeitura.ParaMarcar(conversas, [alvo.Id, alvo.Id, jaLida.Id, pergunta.Id, alheia.Id, Guid.NewGuid()]);
        var marcavel = Assert.Single(await filtro.ToListAsync());
        Assert.Equal(alvo.Id, marcavel.Id);
        marcavel.LidaEm = Inicio.AddMinutes(3);
        await db.SaveChangesAsync();

        Assert.Empty(await filtro.ToListAsync());
        Assert.Equal(Inicio.AddMinutes(3), alvo.LidaEm);
        Assert.Equal(Inicio, jaLida.LidaEm);
        Assert.Null(naoSolicitada.LidaEm);
        Assert.Null(pergunta.LidaEm);
        Assert.Null(alheia.LidaEm);
    }

    [Fact]
    public async Task MarcarLidasGeraUpdateAtomicoEDevolve204()
    {
        var sql = new CapturarUpdate();
        var opcoes = new DbContextOptionsBuilder<CrmDbContext>()
            .UseNpgsql("Host=localhost;Database=crm_leitura_sql_teste")
            .AddInterceptors(sql, new IgnorarAbertura())
            .Options;
        await using var db = new CrmDbContext(opcoes);
        var api = CriarController(db);
        Assert.IsType<BadRequestObjectResult>(await api.MarcarLidas(new(new Guid[101]), default));
        Assert.Null(sql.Comando);

        Assert.IsType<NoContentResult>(await api.MarcarLidas(new([Guid.NewGuid()]), default));
        Assert.Contains("UPDATE crm.suporte_mensagem", sql.Comando);
        Assert.Contains("SET lida_em =", sql.Comando);
        Assert.Contains("usuario_id", sql.Comando);
        Assert.Contains("autor = 'assistente'", sql.Comando);
        Assert.Contains("lida_em IS NULL", sql.Comando);
    }

    private static CrmDbContext CriarBancoEmMemoria() => new(new DbContextOptionsBuilder<CrmDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static SuporteController CriarController(CrmDbContext db) => new(db, Options.Create(new SuporteOpcoes()))
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "dono")], "teste"))
            }
        }
    };

    private static SuporteConversa CriarConversa(string usuario, string modo = "relato") =>
        new() { UsuarioId = usuario, UsuarioNome = "Pessoa", UsuarioEmail = "", Modo = modo };

    private static SuporteMensagem CriarMensagem(SuporteConversa conversa, string autor, int minuto,
        DateTime? lidaEm = null, Guid? emRespostaA = null) =>
        new()
        {
            ConversaId = conversa.Id, Autor = autor, Texto = "Mensagem", CriadoEm = Inicio.AddMinutes(minuto),
            LidaEm = lidaEm, EmRespostaA = emRespostaA
        };

    private sealed class IgnorarAbertura : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class CapturarUpdate : DbCommandInterceptor
    {
        public string? Comando { get; private set; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Comando = command.CommandText;
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
        }
    }
}
