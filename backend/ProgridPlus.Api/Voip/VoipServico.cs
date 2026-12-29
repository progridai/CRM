using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
using ProgridPlus.Api.Data;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.Voip;

public sealed class VoipServico(
    IConfiguration configuration, VoipSegredo segredo, VoipClient client,
    CrmDbContext crmDb, ILogger<VoipServico> logger)
{
    public const string UrlPadrao = "https://bravida.sisnetsul.com.br/api/click2call/";
    internal const string TituloAtividade = "Ligação via Discador VoIP";
    private static readonly Regex Digitos = new(@"\D", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private NpgsqlConnection Conectar() => new(configuration.GetConnectionString("DefaultConnection"));

    public async Task<VoipConfiguracaoDto> ObterAsync(CancellationToken ct)
    {
        await using var db = Conectar();
        var atual = await LerAsync(db, ct);
        return Projetar(atual);
    }

    public async Task<VoipConfiguracaoDto> SalvarAsync(SalvarVoipRequest request, long usuario, CancellationToken ct)
    {
        var url = ValidarUrl(request.UrlApi);
        var tokenInformado = request.Token?.Trim();
        if (tokenInformado?.Length > 2048)
            throw new VoipFalha(400, "token_invalido", "O token informado é longo demais.");

        await using var db = Conectar();
        var atual = await LerAsync(db, ct);
        var protegido = string.IsNullOrEmpty(tokenInformado)
            ? atual?.TokenCriptografado
            : segredo.Proteger(tokenInformado);
        if (string.IsNullOrEmpty(protegido))
            throw new VoipFalha(400, "token_ausente", "Informe o token da API para salvar a integração.");

        await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm.voip_configuracao (id, url_api, token_criptografado, ativo, atualizado_por)
            VALUES (1, @url, @token, @ativo, @usuario)
            ON CONFLICT (id) DO UPDATE SET
                url_api = excluded.url_api,
                token_criptografado = excluded.token_criptografado,
                ativo = excluded.ativo,
                atualizado_em = now(),
                atualizado_por = excluded.atualizado_por;
            """, new { url, token = protegido, ativo = request.Ativo, usuario }, cancellationToken: ct));

        return Projetar(await LerAsync(db, ct)
            ?? throw new VoipFalha(500, "configuracao_indisponivel", "Não foi possível confirmar a configuração salva."));
    }

    public async Task<LigarVoipResposta> LigarAsync(LigarVoipRequest request, long usuario, CancellationToken ct)
    {
        await using var db = Conectar();
        return await LigarAsync(request, usuario,
            (id, cancelamento) => BuscarNegocioAsync(db, id, cancelamento),
            (ramal, destino) => DispararAsync(db, ramal, destino, ct),
            (atividade, cancelamento) => InserirAtividadesAsync(db, atividade, cancelamento), ct);
    }

    internal async Task<LigarVoipResposta> LigarAsync(
        LigarVoipRequest request, long usuario,
        Func<Guid, CancellationToken, Task<NegocioLigacao?>> buscarNegocio,
        Func<string, string, Task<int>> disparar,
        Func<AtividadeLigacao, CancellationToken, Task> inserirAtividades, CancellationToken ct)
    {
        var ramal = Digitos.Replace(request.Ramal ?? "", "");
        var destino = Digitos.Replace(request.Destino ?? "", "");
        if (ramal.Length is < 1 or > 12 || destino.Length is < 8 or > 15)
            throw new VoipFalha(400, "destino_invalido", "Informe o ramal e um telefone de destino válido.");

        var negocio = await ResolverNegocioAsync(request.Negocio, buscarNegocio, ct);
        var chamada = new VoipChamada
        {
            NegocioId = negocio?.NegocioId,
            ClienteId = negocio?.ClienteId,
            UsuarioId = usuario,
            Ramal = ramal,
            Destino = destino,
            Status = "erro",
        };
        await LigarERegistrarHistoricoAsync(chamada, () => disparar(ramal, destino));
        if (negocio is not null)
        {
            try
            {
                using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await inserirAtividades(new AtividadeLigacao(chamada.Id, negocio.NegocioId, negocio.ClienteId, usuario,
                    TituloAtividade, $"Ligação aceita pela Sisnetsul. Destino: {destino}. Ramal: {ramal}.", chamada.CriadoEm),
                    prazo.Token);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    "Falha ao gravar as atividades VoIP. ChamadaId={ChamadaId} Tipo={TipoExcecao}",
                    chamada.Id, ex.GetType().Name);
            }
        }

        return new LigarVoipResposta($"Chamada iniciada! Atenda no ramal {ramal}.");
    }

    private async Task<NegocioLigacao?> ResolverNegocioAsync(
        string? publicId, Func<Guid, CancellationToken, Task<NegocioLigacao?>> buscarNegocio, CancellationToken ct)
    {
        if (!Guid.TryParse(publicId, out var id) || id == Guid.Empty)
            return null;

        try
        {
            using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            prazo.CancelAfter(TimeSpan.FromSeconds(5));
            return await buscarNegocio(id, prazo.Token);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError("Falha ao identificar o negócio da chamada VoIP. Tipo={TipoExcecao}", ex.GetType().Name);
            return null;
        }
    }

    private static Task<NegocioLigacao?> BuscarNegocioAsync(NpgsqlConnection db, Guid id, CancellationToken ct) =>
        db.QuerySingleOrDefaultAsync<NegocioLigacao>(new CommandDefinition("""
            SELECT n.id AS NegocioId, cl.id AS ClienteId
            FROM crm.negocio n
            JOIN cadastro.cliente cl ON cl.id = n.cliente_id
            WHERE n.public_id = @id AND n.ativo AND n.deleted_at IS NULL;
            """, new { id }, cancellationToken: ct));

    internal static readonly string InserirAtividadesSql = $"""
            INSERT INTO crm.atividade (public_id, voip_chamada_id, negocio_id, usuario_id, tipo, titulo, descricao, ocorrido_em)
            SELECT CASE WHEN n.id = @NegocioId THEN @ChamadaId ELSE gen_random_uuid() END,
                   @ChamadaId, n.id, @UsuarioId, @Tipo, @Titulo, @Descricao, @OcorridoEm
            FROM crm.negocio n
            JOIN crm.negocio_etapa etapa ON etapa.id = n.etapa_id
            WHERE n.cliente_id = @ClienteId
              AND n.ativo AND n.deleted_at IS NULL AND NOT {NegociosConsulta.NegocioOcultoSql}
              AND (n.id = @NegocioId OR etapa.classificacao = 'aberta')
              AND EXISTS (
                  SELECT 1 FROM crm.negocio origem
                  WHERE origem.id = @NegocioId AND origem.cliente_id = n.cliente_id
                    AND origem.ativo AND origem.deleted_at IS NULL
                    AND NOT {NegociosConsulta.Oculto("origem")}
                    AND {CicloCobranca.MesmoCiclo("n", "origem")}
              )
            ON CONFLICT (voip_chamada_id, negocio_id) WHERE voip_chamada_id IS NOT NULL DO NOTHING;
            """;

    internal static async Task<int> InserirAtividadesAsync(NpgsqlConnection db, AtividadeLigacao atividade, CancellationToken ct)
    {
        if (db.State != System.Data.ConnectionState.Open)
            await db.OpenAsync(ct);

        await using var tx = await db.BeginTransactionAsync(ct);
        await db.ExecuteAsync(new CommandDefinition(CicloCobranca.BloquearViradaSql, transaction: tx, cancellationToken: ct));
        var inseridas = await db.ExecuteAsync(new CommandDefinition(InserirAtividadesSql, atividade, tx, cancellationToken: ct));
        await tx.CommitAsync(ct);
        return inseridas;
    }

    public async Task<IReadOnlyList<VoipHistoricoDto>> HistoricoAsync(Guid clientePublicId, int pagina, CancellationToken ct)
    {
        await using var db = Conectar();
        var clienteId = await db.QuerySingleOrDefaultAsync<long?>(new CommandDefinition("""
            SELECT cl.id
            FROM cadastro.cliente cl JOIN core.pessoa p ON p.id = cl.pessoa_id
            WHERE cl.public_id = @clientePublicId AND p.deleted_at IS NULL;
            """, new { clientePublicId }, cancellationToken: ct))
            ?? throw new VoipFalha(404, "cliente_ausente", "Cliente não encontrado no cadastro oficial.");

        const int tamanho = 20;
        var offset = (Math.Clamp(pagina, 1, 100000) - 1) * tamanho;
        var registros = await db.QueryAsync<VoipHistoricoDto>(new CommandDefinition("""
            SELECT c.id, c.criado_em AS DataHora,
                   COALESCE(NULLIF(u.nome, ''), u.username, 'Usuário indisponível') AS Cobrador,
                   c.ramal, c.destino, c.status, c.http_status AS HttpStatus,
                   c.codigo_erro AS CodigoErro, c.mensagem_erro AS MensagemErro
            FROM crm.voip_chamada c
            LEFT JOIN seguranca.usuario u ON u.id = c.usuario_id
            WHERE c.cliente_id = @clienteId
            ORDER BY c.criado_em DESC, c.id DESC OFFSET @offset LIMIT @tamanho;
            """, new { clienteId, offset, tamanho }, cancellationToken: ct));
        return registros.AsList();
    }

    private async Task LigarERegistrarHistoricoAsync(VoipChamada chamada, Func<Task<int>> disparar)
    {
        try
        {
            chamada.HttpStatus = await disparar();
            chamada.Status = "aceito";
        }
        catch (VoipFalha ex)
        {
            chamada.Status = ex.Codigo == "tempo_esgotado" ? "resultado_incerto" : "erro";
            chamada.HttpStatus = ex.Falha?.StatusHttpExterno;
            // Somente mensagens da aplicação. O detalhe técnico e o corpo do provedor não entram no histórico.
            chamada.CodigoErro = ex.Codigo;
            chamada.MensagemErro = ex.Message;
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            chamada.CodigoErro = "erro_interno";
            chamada.MensagemErro = "Erro interno ao iniciar a ligação.";
            throw;
        }
        finally
        {
            await RegistrarHistoricoAsync(chamada);
        }
    }

    private async Task RegistrarHistoricoAsync(VoipChamada chamada)
    {
        try
        {
            using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            crmDb.Add(chamada);
            await crmDb.SaveChangesAsync(prazo.Token);
        }
        catch (Exception ex)
        {
            logger.LogError(
                "Falha ao gravar o histórico VoIP. ChamadaId={ChamadaId} Tipo={TipoExcecao}",
                chamada.Id, ex.GetType().Name);
        }
    }

    private async Task<int> DispararAsync(NpgsqlConnection db, string ramal, string destino, CancellationToken ct)
    {
        var atual = await LerAsync(db, ct);
        if (atual is null || !atual.Ativo || string.IsNullOrEmpty(atual.TokenCriptografado))
            throw new VoipFalha(409, "integracao_inativa", "A integração do Discador VoIP não está ativa ou ainda não tem token.");

        var token = segredo.Abrir(atual.TokenCriptografado);
        return await client.DispararAsync(atual.UrlApi, token, ramal, destino, ct);
    }

    private static VoipConfiguracaoDto Projetar(VoipConfiguracao? atual) => new(
        atual?.UrlApi ?? UrlPadrao,
        atual?.Ativo ?? false,
        !string.IsNullOrEmpty(atual?.TokenCriptografado),
        atual?.AtualizadoEm,
        atual?.AtualizadoPor);

    private static string ValidarUrl(string? informada)
    {
        var url = (informada ?? "").Trim();
        if (url.Length is < 12 or > 500
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrEmpty(uri.Host)
            || !string.IsNullOrEmpty(uri.UserInfo))
            throw new VoipFalha(400, "url_invalida", "Informe uma URL https:// válida para a API do Discador VoIP.");
        return VoipClient.GarantirBarraFinal(uri);
    }

    private static Task<VoipConfiguracao?> LerAsync(NpgsqlConnection db, CancellationToken ct) =>
        db.QuerySingleOrDefaultAsync<VoipConfiguracao>(new CommandDefinition("""
            SELECT c.url_api AS UrlApi,
                   c.token_criptografado AS TokenCriptografado,
                   c.ativo AS Ativo,
                   c.atualizado_em AS AtualizadoEm,
                   COALESCE(u.nome, u.username) AS AtualizadoPor
            FROM crm.voip_configuracao c
            LEFT JOIN seguranca.usuario u ON u.id = c.atualizado_por
            WHERE c.id = 1;
            """, cancellationToken: ct));

    private sealed record VoipConfiguracao(
        string UrlApi, string? TokenCriptografado, bool Ativo, DateTime? AtualizadoEm, string? AtualizadoPor);

    internal sealed record NegocioLigacao(long NegocioId, long ClienteId);

    internal sealed record AtividadeLigacao(
        Guid ChamadaId, long NegocioId, long ClienteId, long UsuarioId, string Titulo, string Descricao, DateTime OcorridoEm)
    {
        public string Tipo => "ligacao";
    }
}
