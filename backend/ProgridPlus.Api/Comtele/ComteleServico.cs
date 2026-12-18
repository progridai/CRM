using ProgridPlus.Api.Infraestrutura;
using System.Security.Cryptography;
using System.Text.Json;
using Dapper;
using Npgsql;
using ProgridPlus.Api.Negocios;
using ProgridPlus.Api.Contatos;

namespace ProgridPlus.Api.Comtele;

public sealed class ComteleServico(IConfiguration configuration, ComteleSegredo segredo, ComteleClient client)
{
    private const int MaxNegocios = 500;
    private const int TamanhoPagina = 50;

    private const string NegociosSql = $"""
        SELECT n.id AS NegocioId, n.public_id AS NegocioPublicId, cl.id AS ClienteId, p.nome AS Nome,
               pc.valor AS Valor, UPPER(pc.tipo_contato) AS Tipo, COALESCE(pc.principal, false) AS Principal
        FROM crm.negocio n
        JOIN cadastro.cliente cl ON cl.id = n.cliente_id
        JOIN core.pessoa p ON p.id = cl.pessoa_id
        LEFT JOIN core.pessoa_contato pc ON pc.pessoa_id = p.id
            AND pc.ativo = true AND UPPER(pc.tipo_contato) IN ('CELULAR', 'TELEFONE')
        WHERE n.public_id = ANY(@ids) AND n.ativo = true AND n.deleted_at IS NULL
        {FiltroEstipulantes.Sql}
        ORDER BY n.competencia_ano, n.competencia_mes, n.id,
                 CASE UPPER(pc.tipo_contato) WHEN 'CELULAR' THEN 0 ELSE 1 END,
                 pc.principal DESC NULLS LAST, pc.id
        """;

    private const string ResumoSql = """
        SELECT d.id AS PublicId, d.conteudo, d.criado_em AS CriadoEm,
               COALESCE(NULLIF(u.nome, ''), u.username, 'Usuário ' || d.usuario_id) AS Cobrador,
               totais.Aceitos AS TotalAceitos, totais.Erros AS TotalErros, totais.Incertos AS TotalIncertos,
               totais.Pendentes AS TotalPendentes, totais.Ignorados AS TotalIgnorados, totais.NaoEnviados AS TotalNaoEnviados
        FROM crm.sms_disparo d
        LEFT JOIN seguranca.usuario u ON u.id = d.usuario_id
        CROSS JOIN LATERAL (
            SELECT count(*) FILTER (WHERE r.status = 'aceito')::int AS Aceitos,
                   count(*) FILTER (WHERE r.status = 'erro')::int AS Erros,
                   count(*) FILTER (WHERE r.status = 'resultado_incerto')::int AS Incertos,
                   count(*) FILTER (WHERE r.status = 'pendente')::int AS Pendentes,
                   count(*) FILTER (WHERE r.status = 'ignorado')::int AS Ignorados,
                   count(*) FILTER (WHERE r.status = 'nao_enviado')::int AS NaoEnviados
            FROM crm.sms_destinatario r WHERE r.disparo_id = d.id
        ) totais
        """;

    private const string LogSql = """
        SELECT r.id, r.nome, r.telefone, d.conteudo, r.criado_em AS CriadoEm,
               COALESCE(NULLIF(u.nome, ''), u.username, 'Usuário ' || d.usuario_id) AS Cobrador,
               d.origem, r.status, r.lote, r.http_status AS HttpStatus,
               r.request_unique_id AS RequestUniqueId, r.resposta
        FROM crm.sms_destinatario r
        JOIN crm.sms_disparo d ON d.id = r.disparo_id
        LEFT JOIN seguranca.usuario u ON u.id = d.usuario_id
        """;

    public async Task<ComteleConfiguracaoDto> ObterConfiguracaoAsync(CancellationToken ct)
    {
        await using var conn = Conectar();
        return Projetar(await CarregarConfiguracaoAsync(conn, ct));
    }

    public async Task<ComteleConfiguracaoDto> SalvarConfiguracaoAsync(
        SalvarComteleRequest request, long usuario, CancellationToken ct)
    {
        var url = ComteleClient.ValidarBase(request.BaseUrl).AbsoluteUri;
        var sender = string.IsNullOrWhiteSpace(request.Sender) ? null : request.Sender.Trim();
        if (sender?.Length > 120)
            throw new ComteleFalha(400, "O remetente deve ter no máximo 120 caracteres.");

        string? protegida = null;
        if (!string.IsNullOrWhiteSpace(request.ChaveApi))
        {
            if (!Guid.TryParseExact(request.ChaveApi.Trim(), "D", out _))
                throw new ComteleFalha(400, "Informe a chave de API da Comtele no formato UUID.");
            protegida = segredo.Proteger(request.ChaveApi.Trim());
        }

        // O UPDATE sem chave preserva a credencial atual, inclusive durante uma rotação concorrente.
        const string atualizar = """
            UPDATE crm.comtele_configuracao SET base_url = @url, sender = @sender,
                incluir_prefixo_55 = @IncluirPrefixo55, atualizado_em = now(), atualizado_por = @usuario
            WHERE id = 1
            RETURNING base_url AS BaseUrl, sender, incluir_prefixo_55 AS IncluirPrefixo55, chave_protegida AS ChaveProtegida;
            """;
        const string gravar = """
            INSERT INTO crm.comtele_configuracao (id, base_url, sender, incluir_prefixo_55, chave_protegida, atualizado_por)
            VALUES (1, @url, @sender, @IncluirPrefixo55, @protegida, @usuario)
            ON CONFLICT (id) DO UPDATE SET base_url = EXCLUDED.base_url, sender = EXCLUDED.sender,
                incluir_prefixo_55 = EXCLUDED.incluir_prefixo_55, chave_protegida = EXCLUDED.chave_protegida,
                atualizado_em = now(), atualizado_por = EXCLUDED.atualizado_por
            RETURNING base_url AS BaseUrl, sender, incluir_prefixo_55 AS IncluirPrefixo55, chave_protegida AS ChaveProtegida;
            """;
        await using var conn = Conectar();
        var config = await conn.QuerySingleOrDefaultAsync<ComteleConfiguracao>(new CommandDefinition(
            protegida is null ? atualizar : gravar, new { url, sender, request.IncluirPrefixo55, protegida, usuario },
            cancellationToken: ct));
        return Projetar(config ?? throw new ComteleFalha(400, "Informe a chave de API da Comtele."));
    }

    public async Task<SmsFichaDto> ObterFichaAsync(Guid negocioId, CancellationToken ct)
    {
        await using var conn = Conectar();
        await ValidarNegociosVisiveisAsync(conn, [negocioId], massa: false, ct);
        var config = await CarregarConfiguracaoAsync(conn, ct);
        var contatos = await BuscarContatosAsync(conn, [negocioId], ct);
        if (contatos.Count == 0)
            throw new ComteleFalha(404, "Negócio não encontrado.");
        return new SmsFichaDto(TemChave(config), Telefones(contatos, config).ToArray());
    }

    public async Task<SmsPreviaDto> PrepararAsync(SmsSelecaoRequest request, CancellationToken ct)
    {
        var ids = ValidarSelecao(request.NegocioIds);
        await using var conn = Conectar();
        await ValidarNegociosVisiveisAsync(conn, ids, massa: true, ct);
        var config = await CarregarConfiguracaoAsync(conn, ct);
        var estipulantes = FiltroEstipulantes.Normalizar(request.Estipulantes, request.Estipulante);
        var selecao = await SelecionarAsync(conn, config, ids, estipulantes, ct);
        var validos = selecao.Count(item => item.Motivo is null);
        return new SmsPreviaDto(
            selecao.Select(item => new SmsPreviaDestinatarioDto(
                item.NegocioPublicId, item.Nome, item.Telefone, item.Motivo)).ToArray(),
            validos, (validos + ComteleClient.MaxPorLote - 1) / ComteleClient.MaxPorLote, TemChave(config), Revisao(selecao));
    }

    public async Task<SmsDisparoDto> EnviarMassaAsync(SmsMassaRequest request, long usuario, CancellationToken ct)
    {
        var conteudo = ValidarMensagem(request.OperacaoId, request.Conteudo);
        var ids = ValidarSelecao(request.NegocioIds);
        await using var conn = Conectar();
        await ValidarNegociosVisiveisAsync(conn, ids, massa: true, ct);
        var anterior = await BuscarOperacaoAsync(conn, request.OperacaoId, "massa", usuario, ct);
        if (anterior is not null)
            return anterior;
        var config = await CarregarConfiguracaoAsync(conn, ct);
        var estipulantes = FiltroEstipulantes.Normalizar(request.Estipulantes, request.Estipulante);
        var selecao = await SelecionarAsync(conn, config, ids, estipulantes, ct);
        if (!string.Equals(request.RevisaoPrevia, Revisao(selecao), StringComparison.Ordinal))
            throw new ComteleFalha(409, "Os destinatários mudaram. Feche e revise o disparo novamente.");
        return await EnviarAsync(conn, config, request.OperacaoId, "massa", usuario, conteudo, selecao, ct);
    }

    public async Task<SmsDisparoDto> EnviarFichaAsync(Guid negocioId, SmsFichaRequest request, long usuario, CancellationToken ct)
    {
        var conteudo = ValidarMensagem(request.OperacaoId, request.Conteudo);
        await using var conn = Conectar();
        await ValidarNegociosVisiveisAsync(conn, [negocioId], massa: false, ct);
        var anterior = await BuscarOperacaoAsync(conn, request.OperacaoId, "ficha", usuario, ct);
        if (anterior is not null)
            return anterior;
        var config = await CarregarConfiguracaoAsync(conn, ct);
        var contatos = await BuscarContatosAsync(conn, [negocioId], ct);
        var negocio = contatos.FirstOrDefault() ?? throw new ComteleFalha(404, "Negócio não encontrado.");
        var telefone = Telefones(contatos, config).FirstOrDefault(t => t.Telefone == request.Telefone)
            ?? throw new ComteleFalha(400, "Selecione um telefone ativo do cliente. Atualize a ficha se o telefone mudou.");
        return await EnviarAsync(conn, config, request.OperacaoId, "ficha", usuario, conteudo,
            [Destinatario.DoNegocio(negocio, telefone.Telefone)], ct);
    }

    public async Task<IReadOnlyList<SmsDisparoDto>> ListarDisparosAsync(int pagina, CancellationToken ct)
    {
        await using var conn = Conectar();
        var (limite, pular) = Paginacao(pagina);
        var rows = await conn.QueryAsync<SmsDisparoDto>(new CommandDefinition(
            ResumoSql + " WHERE d.origem = 'massa' ORDER BY d.criado_em DESC, d.id DESC LIMIT @limite OFFSET @pular;",
            new { limite, pular }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<SmsDisparoDetalheDto> ObterDisparoAsync(Guid id, CancellationToken ct)
    {
        await using var conn = Conectar();
        var resumo = await conn.QuerySingleOrDefaultAsync<SmsDisparoDto>(new CommandDefinition(
            ResumoSql + " WHERE d.id = @id AND d.origem = 'massa';", new { id }, cancellationToken: ct))
            ?? throw new ComteleFalha(404, "Disparo não encontrado.");
        var rows = await conn.QueryAsync<SmsLogDto>(new CommandDefinition(
            LogSql + " WHERE r.disparo_id = @id ORDER BY r.id;", new { id }, cancellationToken: ct));
        return new SmsDisparoDetalheDto(resumo, rows.AsList());
    }

    public async Task<IReadOnlyList<SmsLogDto>> ListarHistoricoClienteAsync(Guid clienteId, int pagina, CancellationToken ct)
    {
        await using var conn = Conectar();
        var paginacao = Paginacao(pagina);
        var rows = await conn.QueryAsync<SmsLogDto>(new CommandDefinition(
            LogSql + """
                 JOIN cadastro.cliente cl ON cl.id = r.cliente_id
                 WHERE cl.public_id = @clienteId AND r.status <> 'ignorado'
                 ORDER BY r.criado_em DESC, r.id DESC LIMIT @limite OFFSET @pular;
                """,
            new { clienteId, paginacao.limite, paginacao.pular }, cancellationToken: ct));
        return rows.AsList();
    }

    private async Task<SmsDisparoDto> EnviarAsync(
        NpgsqlConnection conn, ComteleConfiguracao config, Guid id, string origem, long usuario, string conteudo,
        IReadOnlyList<Destinatario> selecao, CancellationToken ct)
    {
        var lotes = selecao.Where(item => item.Motivo is null).Chunk(ComteleClient.MaxPorLote).ToArray();
        if (lotes.Length == 0)
            throw new ComteleFalha(400, "Nenhum telefone válido para o envio.");
        var baseUri = ComteleClient.ValidarBase(config.BaseUrl);
        var chave = TemChave(config)
            ? segredo.Abrir(config.ChaveProtegida!)
            : throw new ComteleFalha(422, "A chave de API da Comtele ainda não foi configurada.");

        var falhas = new List<FalhaIntegracaoHttp>();
        var criado = await RegistrarAsync(conn, id, origem, usuario, conteudo, lotes, selecao, ct);
        if (criado)
        {
            // Libera a conexão enquanto aguarda o fornecedor.
            await conn.CloseAsync();
            const string atualizar = """
                UPDATE crm.sms_destinatario SET status = @Status, http_status = @HttpStatus,
                    request_unique_id = @RequestUniqueId, resposta = @Resposta
                WHERE disparo_id = @id AND lote = @lote;
                """;
            var interrompido = false;
            for (var i = 0; i < lotes.Length; i++)
            {
                var lote = i + 1;
                var resultado = interrompido || ct.IsCancellationRequested
                    ? new ComteleResultado("nao_enviado", null, null, "O disparo foi interrompido antes deste lote.")
                    : await client.EnviarAsync(baseUri, chave, config.Sender, conteudo,
                        lotes[i].Select(item => item.Telefone!).ToArray(), ct);
                interrompido |= resultado.Interromper;
                if (resultado.Falha is not null) falhas.Add(resultado.Falha);
                await conn.ExecuteAsync(new CommandDefinition(atualizar, new
                {
                    id, lote, resultado.Status, resultado.HttpStatus, resultado.RequestUniqueId, resultado.Resposta,
                }, cancellationToken: CancellationToken.None));
            }
        }

        var resumo = await BuscarOperacaoAsync(conn, id, origem, usuario, CancellationToken.None)
            ?? throw new ComteleFalha(409, "Este identificador já foi usado em outro envio.");
        return falhas.Count == 0 ? resumo : resumo with { Falhas = falhas };
    }

    private static async Task<bool> RegistrarAsync(
        NpgsqlConnection conn, Guid id, string origem, long usuario, string conteudo, Destinatario[][] lotes,
        IReadOnlyList<Destinatario> selecao, CancellationToken ct)
    {
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        var inseridos = await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm.sms_disparo (id, origem, usuario_id, conteudo)
            VALUES (@id, @origem, @usuario, @conteudo) ON CONFLICT (id) DO NOTHING;
            """, new { id, origem, usuario, conteudo }, tx, cancellationToken: ct));
        if (inseridos == 0)
            return false;

        var registros = lotes.SelectMany((lote, indice) =>
            lote.Select(item => (Item: item, Status: "pendente", Lote: (int?)(indice + 1))))
            .Concat(selecao.Where(item => item.Motivo is not null)
                .Select(item => (Item: item, Status: "ignorado", Lote: (int?)null)))
            .ToArray();

        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm.sms_destinatario (disparo_id, cliente_id, negocio_id, nome, telefone, status, lote, resposta)
            SELECT @id, r.cliente, r.negocio, r.nome, r.telefone, r.status, r.lote, r.motivo
            FROM unnest(@clientes::bigint[], @negocios::bigint[], @nomes::text[], @telefones::text[],
                        @status::text[], @lotes::integer[], @motivos::text[])
                AS r(cliente, negocio, nome, telefone, status, lote, motivo);
            """, new
        {
            id,
            clientes = registros.Select(r => r.Item.ClienteId).ToArray(),
            negocios = registros.Select(r => r.Item.NegocioId).ToArray(),
            nomes = registros.Select(r => r.Item.Nome).ToArray(),
            telefones = registros.Select(r => r.Item.Telefone).ToArray(),
            status = registros.Select(r => r.Status).ToArray(),
            lotes = registros.Select(r => r.Lote).ToArray(),
            motivos = registros.Select(r => r.Item.Motivo).ToArray(),
        }, tx, cancellationToken: ct));
        await tx.CommitAsync(ct);
        return true;
    }

    private static Task<SmsDisparoDto?> BuscarOperacaoAsync(
        NpgsqlConnection conn, Guid id, string origem, long usuario, CancellationToken ct) =>
        conn.QuerySingleOrDefaultAsync<SmsDisparoDto>(new CommandDefinition(
            ResumoSql + " WHERE d.id = @id AND d.usuario_id = @usuario AND d.origem = @origem;",
            new { id, usuario, origem }, cancellationToken: ct));

    private static async Task ValidarNegociosVisiveisAsync(
        NpgsqlConnection conn, Guid[] ids, bool massa, CancellationToken ct)
    {
        if (await NegociosConsulta.TemNegocioOcultoAsync(conn, ids, ct))
            throw new ComteleFalha(422, massa ? NegociosConsulta.MotivoSelecaoComOcultos : NegociosConsulta.MotivoNegocioOculto);
    }

    private static async Task<List<Destinatario>> SelecionarAsync(
        NpgsqlConnection conn, ComteleConfiguracao config, Guid[] ids, string[] estipulantes, CancellationToken ct)
    {
        var contatos = await BuscarContatosAsync(conn, ids, ct, estipulantes);
        var idsNoRecorte = FiltroEstipulantes.IdsDoRecorte(estipulantes, ids, contatos.Select(item => item.NegocioPublicId));
        var encontrados = new HashSet<Guid>();
        var numeros = new HashSet<string>(StringComparer.Ordinal);
        var resultado = new List<Destinatario>();
        foreach (var grupo in contatos.GroupBy(item => item.NegocioPublicId))
        {
            encontrados.Add(grupo.Key);
            var telefone = Telefones(grupo, config).FirstOrDefault()?.Telefone;
            var motivo = telefone is null ? "Sem telefone ativo e válido."
                : numeros.Add(telefone) ? null : "Telefone repetido no disparo.";
            resultado.Add(Destinatario.DoNegocio(grupo.First(), telefone, motivo));
        }
        resultado.AddRange(idsNoRecorte.Where(id => !encontrados.Contains(id)).Select(id =>
            new Destinatario(id, null, null, "Negócio indisponível", null, "Negócio não encontrado ou inativo.")));
        return resultado;
    }

    private static string Revisao(IReadOnlyList<Destinatario> selecao) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(selecao)));

    private static async Task<IReadOnlyList<ContatoNegocio>> BuscarContatosAsync(
        NpgsqlConnection conn, Guid[] ids, CancellationToken ct, string[]? estipulantes = null) =>
        (await conn.QueryAsync<ContatoNegocio>(new CommandDefinition(
            NegociosSql, new { ids, Estipulantes = estipulantes ?? [] }, cancellationToken: ct))).AsList();

    private static IEnumerable<SmsTelefoneDto> Telefones(IEnumerable<ContatoNegocio> contatos, ComteleConfiguracao config)
    {
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var contato in contatos)
        {
            var normalizado = TelefoneBrasileiro.Normalizar(contato.Valor);
            if (normalizado is null || !vistos.Add(normalizado))
                continue;
            yield return new SmsTelefoneDto(
                config.IncluirPrefixo55 ? normalizado : normalizado[2..], contato.Tipo!, contato.Principal);
        }
    }

    private NpgsqlConnection Conectar() => new(configuration.GetConnectionString("DefaultConnection"));

    private static async Task<ComteleConfiguracao> CarregarConfiguracaoAsync(NpgsqlConnection conn, CancellationToken ct) =>
        await conn.QuerySingleOrDefaultAsync<ComteleConfiguracao>(new CommandDefinition("""
            SELECT base_url AS BaseUrl, sender, incluir_prefixo_55 AS IncluirPrefixo55, chave_protegida AS ChaveProtegida
            FROM crm.comtele_configuracao WHERE id = 1;
            """, cancellationToken: ct)) ?? new ComteleConfiguracao(ComteleClient.BasePadrao, null, true, null);

    private static bool TemChave(ComteleConfiguracao config) => !string.IsNullOrWhiteSpace(config.ChaveProtegida);

    private static ComteleConfiguracaoDto Projetar(ComteleConfiguracao config) =>
        new(config.BaseUrl, config.Sender, config.IncluirPrefixo55, TemChave(config));

    private static (int limite, int pular) Paginacao(int pagina) =>
        (TamanhoPagina, (Math.Clamp(pagina, 1, 100_000) - 1) * TamanhoPagina);

    private static Guid[] ValidarSelecao(IReadOnlyList<Guid>? ids)
    {
        var validos = ids?.Where(id => id != Guid.Empty).Distinct().ToArray() ?? [];
        if (validos.Length is 0 or > MaxNegocios)
            throw new ComteleFalha(400, $"Selecione entre 1 e {MaxNegocios} negócios.");
        return validos;
    }

    private static string ValidarMensagem(Guid id, string? mensagem)
    {
        if (id == Guid.Empty)
            throw new ComteleFalha(400, "Identificador de envio inválido.");
        if (string.IsNullOrWhiteSpace(mensagem) || mensagem.Contains('\0'))
            throw new ComteleFalha(400, "Informe uma mensagem de SMS válida.");
        return mensagem.Trim();
    }

    private sealed record ContatoNegocio(
        long NegocioId, Guid NegocioPublicId, long ClienteId, string Nome, string? Valor, string? Tipo, bool Principal);

    private sealed record Destinatario(
        Guid NegocioPublicId, long? NegocioId, long? ClienteId, string Nome, string? Telefone, string? Motivo)
    {
        public static Destinatario DoNegocio(ContatoNegocio negocio, string? telefone, string? motivo = null) =>
            new(negocio.NegocioPublicId, negocio.NegocioId, negocio.ClienteId, negocio.Nome, telefone, motivo);
    }
}
