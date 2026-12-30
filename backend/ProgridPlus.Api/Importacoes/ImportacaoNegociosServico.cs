using ProgridPlus.Api.Negocios;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
using ProgridPlus.Api.Contatos;

namespace ProgridPlus.Api.Importacoes;

public sealed partial class ImportacaoNegociosServico(IConfiguration configuration)
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Missing DefaultConnection string");

    private const string QueryClientes = """
        SELECT cl.id AS Id, COALESCE(p.nome, '') AS Nome,
            REGEXP_REPLACE(COALESCE(NULLIF(p.documento_principal_limpo, ''), p.documento_principal, ''), '\D', '', 'g') AS Documento
        FROM cadastro.cliente cl
        INNER JOIN core.pessoa p ON p.id = cl.pessoa_id AND p.deleted_at IS NULL
        WHERE REGEXP_REPLACE(COALESCE(NULLIF(p.documento_principal_limpo, ''), p.documento_principal, ''), '\D', '', 'g')
            = ANY(@Documentos);
        """;

    private const string QueryCobradoras = """
        SELECT id AS Id, COALESCE(NULLIF(BTRIM(nome), ''), NULLIF(BTRIM(username), ''), id::text) AS Nome,
            username AS Username, ativo AS Ativo
        FROM seguranca.usuario ORDER BY id;
        """;

    private static readonly string QueryNegocios = $"""
        SELECT n.id AS Id, n.public_id AS PublicId, n.cliente_id AS ClienteId, n.operador_id AS OperadorId,
            n.competencia_mes::int AS Mes, n.competencia_ano::int AS Ano,
            n.referencia AS Referencia, n.origem AS Origem, n.valor AS Valor, n.data_fim_cobranca AS DataFimCobranca,
            {CicloCobranca.TemOutroPeriodo("n", "@Periodo")} AS Compartilhado
        FROM crm.negocio n
        WHERE n.ativo AND n.deleted_at IS NULL AND n.cliente_id = ANY(@Clientes)
          AND {CicloCobranca.NoPeriodo("n", "@Periodo", aberto: false, somenteImportacao: true)}
        ORDER BY n.id
        """;

    private const string QueryVinculos = """
        SELECT i.importacao_operacao_id AS OperacaoId, i.negocio_id AS NegocioId, n.origem AS Origem,
            CASE WHEN @Limpar THEN n.valor ELSE 0 END AS Valor,
            @Limpar AND COALESCE(e.classificacao = 'aberta', false) AS EmAberto
        FROM crm.importacao_negocio i
        JOIN crm.importacao_operacao o ON o.id = i.importacao_operacao_id
        JOIN crm.negocio n ON n.id = i.negocio_id
        LEFT JOIN crm.negocio_etapa e ON e.id = n.etapa_id
        WHERE o.ano_cobranca = @Ano AND o.mes_cobranca = @Mes
            AND o.tipo_operacao = 'IMPORTACAO' AND o.resultado = 'SUCESSO' AND i.encerrado_por_operacao_id IS NULL
        ORDER BY i.importacao_operacao_id, i.negocio_id
        """;

    public async Task<ImportacaoPlanilhaAnaliseDto> AnalisarAsync(
        Stream arquivo, string nome, int mes, int ano, string modo, long[] participantes,
        string? clientesSelecionadosJson, string? codigoPendencia, string? rebalanceamentoJson,
        string? escopoSubstituicaoJson, bool administrador, CancellationToken ct)
    {
        ValidarMesCobranca(mes, ano);
        ValidarModo(modo, codigoPendencia, administrador);
        var escopoSubstituicao = EscopoSubstituicao.Ler(modo, escopoSubstituicaoJson);
        var rebalanceamento = ImportacaoRebalanceamento.LerParametros(rebalanceamentoJson, administrador);
        nome = Path.GetFileName(nome);
        var planilha = modo == "pendencias" ? null : PlanilhaXlsxLeitor.Ler(arquivo);
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        await ImportacaoPendenciasStore.ValidarOperacaoAsync(conn, tx, modo, codigoPendencia, nome, mes, ano, bloquearLote: false, ct);
        planilha ??= PlanilhaXlsxLeitor.Ler(arquivo);
        var selecao = clientesSelecionadosJson is null ? null : LerSelecao(clientesSelecionadosJson, planilha.Linhas.Count);
        var plano = await PrepararAsync(conn, tx, planilha, nome, mes, ano, modo, participantes, selecao, codigoPendencia,
            rebalanceamento, escopoSubstituicao, confirmando: false, ct);
        return plano.Analise;
    }

    public async Task<ImportacaoNegociosResultadoDto> ImportarAsync(
        Stream arquivo, string nome, int mes, int ano, string modo, long[] participantes, string? clientesSelecionadosJson, string revisao,
        string? datasFimCobrancaJson, string? codigoPendencia, string? rebalanceamentoJson, string? escopoSubstituicaoJson,
        bool administrador, long usuarioId, string? usuarioNome, CancellationToken ct, string? mesFechamentoAceito = null,
        string? revisaoLimpezaAceita = null)
    {
        ValidarMesCobranca(mes, ano);
        ValidarModo(modo, codigoPendencia, administrador);
        var escopoSubstituicao = EscopoSubstituicao.Ler(modo, escopoSubstituicaoJson);
        var rebalanceamento = ImportacaoRebalanceamento.LerParametros(rebalanceamentoJson, administrador);
        nome = Path.GetFileName(nome);
        var planilha = modo == "pendencias" ? null : PlanilhaXlsxLeitor.Ler(arquivo);
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(
            CicloCobranca.BloquearViradaSql, transaction: tx, cancellationToken: ct));
        var loteAnterior = await ImportacaoPendenciasStore.ValidarOperacaoAsync(conn, tx, modo, codigoPendencia, nome, mes, ano, bloquearLote: true, ct);
        planilha ??= PlanilhaXlsxLeitor.Ler(arquivo);
        var selecao = LerSelecao(clientesSelecionadosJson, planilha.Linhas.Count);
        var plano = await PrepararAsync(conn, tx, planilha, nome, mes, ano, modo, participantes, selecao, codigoPendencia,
            rebalanceamento, escopoSubstituicao, confirmando: true, ct);
        var analise = plano.Analise;

        if (!string.Equals(revisao, analise.Revisao, StringComparison.Ordinal))
            throw new InvalidOperationException("A análise mudou. Revise o arquivo e a distribuição antes de confirmar.");
        if (modo == "limpar" && !string.Equals(revisaoLimpezaAceita, analise.Revisao, StringComparison.Ordinal))
            throw new ArgumentException("Confirme a exclusão dos negócios da cobrança antes de limpar e importar.");
        if (analise.MesAFechar is { } mesAFechar && !string.Equals(mesFechamentoAceito, mesAFechar, StringComparison.Ordinal))
            throw new ArgumentException("Marque Entendi para confirmar o fechamento do mês de cobrança anterior para importação.");
        if (plano.Registros.Length == 0 || analise.SemDistribuicao > 0)
            throw new InvalidOperationException("A carga precisa de negócios aptos e distribuição completa.");
        if (modo == "substituir" && analise.Rejeitados > 0)
            throw new InvalidOperationException("Corrija as linhas rejeitadas antes de substituir a carga do mês.");

        var datasFimCobranca = ValidarDatasFimCobranca(datasFimCobrancaJson, analise.Apolices);
        var etapa = analise.Novos == 0 ? null : await conn.QuerySingleOrDefaultAsync<long?>(new CommandDefinition("""
            SELECT id FROM crm.negocio_etapa WHERE codigo = 'nova_posicao' AND ativo = true;
            """, transaction: tx, cancellationToken: ct));
        if (analise.Novos > 0 && etapa is null)
            throw new InvalidOperationException("A etapa Nova Posição está indisponível.");

        var operacao = await ImportacaoOperacaoHistoricoStore.InserirAsync(conn, tx,
            new ImportacaoOperacaoRegistro(mes, ano, Limitar(nome, 255), usuarioId, Limitar(usuarioNome, 200),
                analise.TotalLinhas, analise.Novos, analise.Existentes, plano.Encerrar.Length, analise.ValorTotal,
                "SUCESSO", $"{selecao.Count} cliente(s) ({plano.Registros.Length} registro(s)) selecionados de " +
                    $"{plano.TotalClientesAptos} cliente(s) ({plano.TotalRegistrosAptos} registro(s) aptos). " +
                    $"{analise.Novos} novo(s), {analise.Existentes} vinculado(s), {analise.Rejeitados} rejeitado(s).",
                JsonSerializer.Serialize(new
                {
                    modo, analise.AbasLidas, analise.Rejeitados, analise.Distribuicao,
                    CodigoPendencia = codigoPendencia,
                    EscopoSubstituicao = escopoSubstituicao,
                    Rebalanceamento = rebalanceamento is null ? null : new { Parametros = rebalanceamento, Resumo = analise.Rebalanceamento },
                    NegociosReiniciados = plano.Registros.Count(r => r.Reiniciado),
                    ClientesSelecionados = selecao.Count,
                    RegistrosSelecionados = plano.Registros.Length,
                    plano.TotalClientesAptos,
                    plano.TotalRegistrosAptos,
                    analise.TotalLinhas,
                    DatasFimCobranca = analise.Apolices.Select(apolice => new
                    {
                        apolice.Chave, apolice.Rotulo, Data = datasFimCobranca[apolice.Chave],
                    }),
                })), ct);

        if (plano.Encerrar.Length > 0)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                UPDATE crm.importacao_negocio i SET encerrado_por_operacao_id = @Operacao
                FROM unnest(@Lotes::bigint[], @Negocios::bigint[]) AS anterior(lote, negocio)
                WHERE i.importacao_operacao_id = anterior.lote AND i.negocio_id = anterior.negocio
                    AND i.encerrado_por_operacao_id IS NULL;
                """, new
                {
                    Operacao = operacao,
                    Lotes = plano.Encerrar.Select(v => v.OperacaoId).ToArray(),
                    Negocios = plano.Encerrar.Select(v => v.NegocioId).ToArray(),
                }, tx, cancellationToken: ct));
        }

        await GravarAlteracoesResponsaveisAsync(conn, tx, plano.Alteracoes, usuarioId, ct);

        var ids = new List<long>(plano.Registros.Length);
        foreach (var registro in plano.Registros)
        {
            var linha = registro.Linha;
            var dataFimCobranca = datasFimCobranca[ChaveApolice(linha.Estipulante)];
            if (registro.Existente is { } existente)
            {
                await conn.ExecuteAsync(new CommandDefinition("""
                    UPDATE crm.negocio
                    SET data_fim_cobranca = @Data, updated_at = now()
                    WHERE id = @Id AND NOT @Compartilhado AND data_fim_cobranca IS DISTINCT FROM @Data;
                    """, new { Data = dataFimCobranca, existente.Id, existente.Compartilhado }, tx, cancellationToken: ct));
                ids.Add(existente.Id);
                continue;
            }

            var negocio = await conn.QuerySingleAsync<long>(new CommandDefinition("""
                INSERT INTO crm.negocio (cliente_id, etapa_id, operador_id, referencia, valor, competencia_ano,
                    competencia_mes, competencia_int, origem, notas, data_fim_cobranca)
                VALUES (@Cliente, @Etapa, @Operador, @Referencia, @Valor, @Ano, @Mes, @Periodo, @Origem, @Notas,
                    @DataFimCobranca)
                RETURNING id;
                """, new
                {
                    Cliente = registro.Cliente.Id,
                    Etapa = etapa,
                    Operador = registro.OperadorId,
                    Referencia = linha.Matricula.Length == 0 ? null : linha.Matricula,
                    registro.Valor,
                    Ano = linha.CompetenciaAno,
                    Mes = linha.CompetenciaMes,
                    Periodo = linha.CompetenciaAno * 100 + linha.CompetenciaMes,
                    Origem = linha.Estipulante,
                    Notas = string.IsNullOrWhiteSpace(linha.Situacao) ? null : linha.Situacao,
                    DataFimCobranca = dataFimCobranca,
                }, tx, cancellationToken: ct));
            ids.Add(negocio);
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, etapa_nova_id)
                VALUES (@Negocio, @Usuario, 'importado', @Descricao, @Etapa);
                """, new
                {
                    Negocio = negocio,
                    Usuario = usuarioId,
                    Descricao = $"Importado de {nome}, aba {linha.Aba}, linha {linha.Linha}.",
                    Etapa = etapa,
                }, tx, cancellationToken: ct));
        }

        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm.importacao_negocio (importacao_operacao_id, negocio_id, aba, linha)
            SELECT @Operacao, v.negocio, v.aba, v.linha
            FROM unnest(@Negocios::bigint[], @Abas::text[], @Linhas::int[]) AS v(negocio, aba, linha);
            """, new
            {
                Operacao = operacao,
                Negocios = ids.ToArray(),
                Abas = plano.Registros.Select(r => r.Linha.Aba).ToArray(),
                Linhas = plano.Registros.Select(r => r.Linha.Linha).ToArray(),
            }, tx, cancellationToken: ct));

        if (modo == "limpar")
            await ImportacaoPendenciasStore.CancelarAbertosAsync(conn, tx, mes, ano, operacao, usuarioId, ct);
        if (loteAnterior is long lote)
            await ImportacaoPendenciasStore.ConcluirAsync(conn, tx, lote, operacao, usuarioId, ct);
        var pendencia = plano.Pendencias.Length == 0 ? null : await ImportacaoPendenciasStore.CriarAsync(
            conn, tx, mes, ano, operacao, loteAnterior, usuarioId, plano.Pendencias, ct);

        if (plano.PeriodoAFechar is int periodoAnterior)
            await FechamentosCobranca.RegistrarAsync(conn, tx, periodoAnterior, usuarioId,
                Limitar(usuarioNome?.Trim(), 200) is { Length: > 0 } nomeFechamento ? nomeFechamento : $"Usuário {usuarioId}",
                operacao, ct);

        await tx.CommitAsync(ct);
        return new ImportacaoNegociosResultadoDto(nome, mes, ano, planilha.AbasLidas, analise.TotalLinhas,
            analise.Novos, analise.Existentes, analise.Rejeitados, analise.ValorTotal, analise.Logs, pendencia);
    }

    private static async Task<PlanoImportacao> PrepararAsync(
        NpgsqlConnection conn, NpgsqlTransaction tx, ImportacaoPlanilhaResultado planilha, string nome,
        int mes, int ano, string modo, long[] participantes, HashSet<long>? selecao, string? codigoPendencia,
        ImportacaoRebalanceamento.Parametros? rebalanceamento, EscopoSubstituicao? escopoSubstituicao,
        bool confirmando, CancellationToken ct)
    {
        var cicloAtual = await conn.QuerySingleAsync<int?>(new CommandDefinition(
            $"SELECT {CicloCobranca.AtualSql};", transaction: tx, cancellationToken: ct));
        var periodo = ano * 100 + mes;
        var fechamento = await FechamentosCobranca.ObterAsync(conn, tx, periodo, ct);
        if (fechamento is not null)
            throw new ArgumentException(FechamentosCobranca.MensagemMesFechado(fechamento));
        if (periodo < cicloAtual)
            throw new ArgumentException("Mês anterior fechado para importação. Não há registro de quem fechou este mês nem da data do fechamento.");

        int? periodoAFechar = periodo > cicloAtual ? cicloAtual : null;
        var mesAFechar = periodoAFechar is int anterior ? FechamentosCobranca.MesIso(anterior) : null;

        var estipulantes = escopoSubstituicao is null && modo != "limpar" ? [] :
            EscopoSubstituicao.Agrupar(planilha.Linhas.Select(linha => linha.Estipulante));
        escopoSubstituicao?.ValidarEstipulantesDoArquivo(estipulantes);

        var documentos = planilha.Linhas.Select(linha => NormalizarCpf(linha.Cpf)).OfType<string>().Distinct().ToArray();
        var clientes = (await conn.QueryAsync<Cliente>(new CommandDefinition(QueryClientes,
            new { Documentos = documentos }, tx, cancellationToken: ct))).ToLookup(c => c.Documento);
        var usuarios = (await conn.QueryAsync<Cobradora>(new CommandDefinition(QueryCobradoras,
            transaction: tx, cancellationToken: ct))).ToDictionary(u => u.Id);
        var ativos = usuarios.Values.Where(u => u.Ativo).ToArray();
        participantes = participantes.Distinct().Order().ToArray();
        if (participantes.Any(id => !usuarios.TryGetValue(id, out var usuario) || !usuario.Ativo))
            throw new ArgumentException("Uma das cobradoras selecionadas está inativa ou indisponível.");

        var bloquearNegocios = confirmando && (modo == "limpar" || rebalanceamento is not null);
        var existentePorCliente = (await conn.QueryAsync<Negocio>(new CommandDefinition(
            bloquearNegocios ? QueryNegocios + " FOR UPDATE" : QueryNegocios,
            new { Clientes = clientes.SelectMany(grupo => grupo).Select(c => c.Id).ToArray(), Periodo = ano * 100 + mes },
            tx, cancellationToken: ct))).ToLookup(n => n.ClienteId);
        // Preserve os vínculos, a origem, o valor e a etapa até o encerramento.
        var consultaVinculos = QueryVinculos;
        if (confirmando && modo == "limpar")
            consultaVinculos += " FOR NO KEY UPDATE OF n, i";
        else if (confirmando && escopoSubstituicao?.Limitado == true)
            consultaVinculos += " FOR NO KEY UPDATE OF n";
        var anteriores = modo is "substituir" or "limpar" ? (await conn.QueryAsync<Vinculo>(new CommandDefinition(
            consultaVinculos,
            new { Mes = mes, Ano = ano, Limpar = modo == "limpar" }, tx, cancellationToken: ct))).ToArray() : [];
        if (modo == "limpar" && escopoSubstituicao?.Limitado == true)
            anteriores = anteriores.Where(v => escopoSubstituicao.DeveEncerrar(v.Origem, constaNaCarga: false)).ToArray();
        var resetaveis = modo == "limpar" ? await ConsultarResetaveisAsync(conn, tx, anteriores,
            existentePorCliente.SelectMany(g => g).Select(n => n.Id).ToHashSet(), mes, ano, ct) : [];
        var candidatos = new List<Registro>();
        var logs = new List<ImportacaoNegociosLogDto>();
        var valorEncontrado = 0m;
        var repetidasSemMatricula = IdentificarLinhasRepetidasSemMatricula(planilha.Linhas);
        foreach (var linha in planilha.Linhas)
        {
            var cpf = NormalizarCpf(linha.Cpf);
            var localizados = cpf is null ? [] : clientes[cpf].ToArray();
            var erros = ValidarCampos(linha, cpf, localizados.Length, repetidasSemMatricula.Contains(linha.Ordem), out var valor);
            if (localizados.Length == 1 && MotivoNomeDivergente(linha.Nome, localizados[0].Nome) is { } divergencia)
                erros.Add(divergencia);
            valorEncontrado += valor ?? 0m;
            Negocio? existente = null;
            long? indicado = null;
            var reiniciado = false;
            var indicacaoInvalida = false;
            if (erros.Count == 0)
            {
                var negocios = existentePorCliente[localizados[0].Id];
                var mesmoPeriodo = negocios.Where(n => n.Mes == linha.CompetenciaMes && n.Ano == linha.CompetenciaAno
                    && ChaveTexto(n.Origem) == ChaveTexto(linha.Estipulante)).ToArray();
                var correspondencias = mesmoPeriodo.Where(n => ChaveTexto(n.Referencia) == ChaveTexto(linha.Matricula)).ToArray();
                if (linha.Matricula.Length == 0 && correspondencias.Length > 1)
                    erros.Add("Mais de um negócio já cadastrado tem o mesmo CPF, ESTIPULANTE e COMPETENCIA sem referência. Preencha a coluna MATRICULA para identificar o contrato.");
                else if (linha.NegocioPublicId.Length > 0)
                {
                    var id = Guid.Parse(linha.NegocioPublicId);
                    if ((existente = correspondencias.SingleOrDefault(n => n.PublicId == id)) is null)
                        erros.Add("ID NEGÓCIO CRM incompatível com as colunas CPF, ESTIPULANTE, COMPETENCIA ou matrícula/referência. Confira a identificação do contrato.");
                }
                else if (correspondencias.Length > 1)
                    erros.Add("Mais de um negócio já cadastrado tem o mesmo CPF, ESTIPULANTE, COMPETENCIA e matrícula/referência. Informe a coluna ID NEGÓCIO CRM para identificar o negócio.");
                else if (correspondencias.Length == 0 && linha.Matricula.Length > 0 && linha.Matricula.All(char.IsAsciiDigit) &&
                    mesmoPeriodo.Any(n => n.Referencia is { Length: > 0 } referencia && referencia.All(char.IsAsciiDigit)
                        && referencia.TrimStart('0') == linha.Matricula.TrimStart('0')))
                    erros.Add("A matrícula/referência da planilha difere da cadastrada apenas pelos zeros à esquerda. Confira a coluna MATRICULA, APOLICE, CONTRATO ou REFERENCIA.");
                else
                    existente = correspondencias.SingleOrDefault();

                if (existente is not null && existente.Valor != valor)
                    erros.Add($"Prêmio (coluna PREMIO: {ValorExibido(linha.Premio)}) diferente do valor cadastrado para a parcela ({existente.Valor.ToString("N2", CultureInfo.GetCultureInfo("pt-BR"))}). Confira o valor antes de importar.");
                reiniciado = existente is { Compartilhado: false } && resetaveis.Contains(existente.Id);
                if (erros.Count == 0 && (existente is null || reiniciado) && linha.Cobrador.Length > 0)
                {
                    var cobradoras = ativos.Where(u => NormalizarNome(u.Nome) == NormalizarNome(linha.Cobrador)
                        || NormalizarNome(u.Username) == NormalizarNome(linha.Cobrador)).ToArray();
                    if (cobradoras.Length == 1) indicado = cobradoras[0].Id;
                    else if (existente is null)
                    {
                        indicacaoInvalida = modo == "limpar";
                        if (!indicacaoInvalida && !negocios.Any(n => n.OperadorId.HasValue))
                            erros.Add(CobradorInvalido);
                    }
                }
            }
            if (erros.Count > 0)
                logs.Add(Log(linha, "nao_importado", string.Join("; ", erros), valor, localizados.Length == 1 ? localizados[0].Id : null,
                    CpfParaCadastro(cpf, localizados.Length)));
            else
                candidatos.Add(new Registro(linha, localizados[0], valor!.Value, existente, indicado,
                    reiniciado ? null : existente?.OperadorId,
                    !reiniciado && existente?.OperadorId is not null ? OrigemAtribuicao.Existente : null,
                    reiniciado, indicacaoInvalida));
        }

        var registros = new List<Registro>();
        foreach (var grupo in candidatos.GroupBy(Chave))
        {
            if (grupo.Count() == 1)
                registros.Add(grupo.First());
            else
                logs.AddRange(grupo.Select(r => Log(r.Linha, "nao_importado",
                    "A planilha repete a mesma combinação de CPF, ESTIPULANTE, COMPETENCIA e matrícula/referência. Remova a repetição ou corrija os dados do contrato.", r.Valor, r.Cliente.Id)));
        }

        var registrosAptos = ResolverResponsaveis(registros, existentePorCliente, usuarios, logs);
        var clientesAptos = registrosAptos.Select(r => r.Cliente.Id).ToHashSet();
        var totalRegistrosAptos = registrosAptos.Count;
        if (selecao is not null)
            AplicarSelecao(registrosAptos, selecao, clientesAptos, modo);

        var aptos = Distribuir(registrosAptos, participantes).OrderBy(r => r.Linha.Ordem).ToArray();
        var planoRebalanceamento = rebalanceamento is null ? null : await RebalancearAsync(conn, tx, rebalanceamento,
            aptos, participantes, existentePorCliente, usuarios, ano * 100 + mes, ct);
        var alteracoes = (planoRebalanceamento?.OutrosNegocios ?? []).Concat(aptos
            .Where(r => r.Existente is not null && r.OperadorId is long && r.Existente.OperadorId != r.OperadorId)
            .Select(r => new AlteracaoResponsavel(r.Existente!.Id, r.Existente.OperadorId, r.OperadorId!.Value,
                r.Origem == OrigemAtribuicao.Rebalanceamento))).OrderBy(a => a.Id).ToArray();
        foreach (var r in aptos)
            logs.Add(Log(r.Linha, r.Existente is null ? "sucesso" : "vinculado",
                r.Reiniciado || r.Origem == OrigemAtribuicao.Rebalanceamento
                    ? r.OperadorId is null ? "Negócio aguardando distribuição." : "Responsável definido para esta carga."
                : r.Existente is not null ? "Negócio existente. Histórico, valor e responsável preservados."
                    : r.OperadorId is null ? "Novo negócio. Aguardando distribuição." : "Novo negócio.", r.Valor, r.Cliente.Id));
        var idsMantidos = aptos.Where(r => r.Existente is not null).Select(r => r.Existente!.Id).ToHashSet();
        var encerrar = modo == "limpar" ? anteriores : anteriores
            .Where(v => escopoSubstituicao?.DeveEncerrar(v.Origem, idsMantidos.Contains(v.NegocioId)) == true)
            .ToArray();
        AlertaLimpezaDto? alertaLimpeza = null;
        if (modo == "limpar")
        {
            // Um negócio pode ter vários vínculos abertos no mesmo mês.
            var negocios = encerrar.DistinctBy(v => v.NegocioId).ToArray();
            alertaLimpeza = new(negocios.Length, negocios.Sum(v => v.Valor), negocios.Where(v => v.EmAberto).Sum(v => v.Valor));
        }
        var operadores = ativos.Select(u => new ImportacaoCobradoraDto(u.Id, u.Nome))
            .OrderBy(u => u.Nome).ThenBy(u => u.Id).ToArray();
        var totais = ResumirDistribuicao(aptos, participantes, usuarios);
        var competencias = planilha.Linhas.Where(l => l.CompetenciaMes != 0)
            .Select(l => new PeriodoCompetenciaDto(l.CompetenciaMes, l.CompetenciaAno))
            .Distinct().OrderBy(p => p.Ano).ThenBy(p => p.Mes).ToArray();
        var ordenados = logs.OrderBy(l => l.Ordem).ToArray();
        // O leitor numera todas as linhas de dados em sequência, começando em 1.
        var pendencias = ordenados.Where(log => log.Status == "nao_importado")
            .Select(log => new ImportacaoPendenciaLinha(planilha.Linhas[log.Ordem - 1].Original, log.Mensagem)).ToArray();
        var apolices = aptos.GroupBy(r => ChaveApolice(r.Linha.Estipulante))
            .OrderBy(grupo => grupo.Key, StringComparer.Ordinal)
            .Select(grupo => new ImportacaoApoliceDto(
                grupo.Key, grupo.Key,
                grupo.Select(r => r.Linha.Estipulante).Distinct().Order(StringComparer.Ordinal).ToArray(),
                grupo.Count(),
                grupo.Select(r => r.Existente?.DataFimCobranca).OfType<DateOnly>().Distinct().Order().ToArray()))
            .ToArray();
        var revisao = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { nome, mes, ano, modo, codigoPendencia, participantes, aptos, encerrar, ordenados, totais, pendencias,
                rebalanceamento, planoRebalanceamento, alteracoes, escopoSubstituicao, mesAFechar })));
        return new PlanoImportacao(new ImportacaoPlanilhaAnaliseDto(nome, competencias, planilha.AbasLidas,
            planilha.Linhas.Count, valorEncontrado, aptos.Sum(r => r.Valor), aptos.Count(r => r.Existente is null),
            idsMantidos.Count, ordenados.Count(l => l.Status == "nao_importado"),
            aptos.Count(r => r.Distribuivel && r.OperadorId is null), encerrar.Length, ordenados,
            operadores, totais, apolices, estipulantes, planoRebalanceamento?.Resumo, revisao, mesAFechar, alertaLimpeza), aptos, encerrar, clientesAptos.Count,
            totalRegistrosAptos, pendencias, alteracoes, periodoAFechar);
    }

    private static List<Registro> ResolverResponsaveis(List<Registro> registros, ILookup<long, Negocio> existentes,
        Dictionary<long, Cobradora> usuarios, List<ImportacaoNegociosLogDto> logs)
    {
        var reiniciados = registros.Where(r => r.Reiniciado).Select(r => r.Existente!.Id).ToHashSet();
        var aptos = registros.Where(r => !r.Distribuivel).ToList();
        foreach (var grupo in registros.Where(r => r.Distribuivel).GroupBy(r => r.Cliente.Id))
        {
            var fixos = existentes[grupo.Key].Where(n => !reiniciados.Contains(n.Id))
                .Select(n => n.OperadorId).OfType<long>().Distinct().ToArray();
            var elegiveis = grupo.Where(r => !r.IndicacaoInvalida || fixos.Length > 0).ToArray();
            foreach (var r in grupo.Where(r => r.IndicacaoInvalida && fixos.Length == 0))
                logs.Add(Log(r.Linha, "nao_importado", CobradorInvalido, r.Valor, r.Cliente.Id));
            var indicados = elegiveis.Select(r => r.Indicado).OfType<long>().Distinct().ToArray();
            var preferidos = fixos.Length > 0 ? fixos : indicados;
            var problemaResponsavel = preferidos.Length > 1
                ? fixos.Length > 0
                    ? "O cliente da coluna CPF tem mais de uma cobradora no CRM. Revise os responsáveis no cadastro."
                    : "Linhas do mesmo CPF indicam cobradoras diferentes na coluna COBRADOR. Informe uma única cobradora para esse cliente."
                : preferidos is [var responsavel] && (!usuarios.TryGetValue(responsavel, out var u) || !u.Ativo)
                    ? "A cobradora cadastrada para o cliente da coluna CPF está inativa ou indisponível. Revise o responsável no CRM."
                    : null;
            if (problemaResponsavel is not null)
            {
                logs.AddRange(elegiveis.Select(r => Log(r.Linha, "nao_importado", problemaResponsavel, r.Valor, r.Cliente.Id)));
                continue;
            }

            if (preferidos is [var id])
            {
                var origem = fixos.Length > 0 ? OrigemAtribuicao.Existente : OrigemAtribuicao.Planilha;
                aptos.AddRange(elegiveis.Select(r => r with { OperadorId = id, Origem = origem }));
            }
            else
                aptos.AddRange(elegiveis);
        }
        return aptos;
    }

    private static IEnumerable<Registro> Distribuir(List<Registro> registros, long[] participantes)
    {
        if (participantes.Length == 0) return registros;

        var atribuidos = registros.Where(r => !r.Distribuivel || r.OperadorId is not null).ToList();
        var pendentes = registros.Where(r => r.Distribuivel && r.OperadorId is null).GroupBy(r => r.Cliente.Id);
        var cargas = participantes.ToDictionary(id => id, id => atribuidos.Where(r => r.OperadorId == id).Sum(r => r.Valor));
        foreach (var grupo in pendentes.OrderByDescending(g => g.Sum(r => r.Valor)).ThenBy(g => g.Key))
        {
            var id = cargas.MinBy(item => (item.Value, item.Key)).Key;
            cargas[id] += grupo.Sum(r => r.Valor);
            atribuidos.AddRange(grupo.Select(r => r with { OperadorId = id, Origem = OrigemAtribuicao.Distribuicao }));
        }
        return atribuidos;
    }

    private static ImportacaoDistribuicaoDto[] ResumirDistribuicao(
        Registro[] registros, long[] participantes, Dictionary<long, Cobradora> usuarios)
    {
        var porOperador = registros.ToLookup(r => r.OperadorId);
        return porOperador.Select(grupo => grupo.Key).Union(participantes.Select(id => (long?)id)).Select(id =>
        {
            var grupo = porOperador[id];
            var nome = id is long operadorId
                ? usuarios.GetValueOrDefault(operadorId)?.Nome ?? operadorId.ToString(CultureInfo.InvariantCulture)
                : "Sem responsável";
            return new ImportacaoDistribuicaoDto(id, nome, grupo.Select(r => r.Cliente.Id).Distinct().Count(),
                grupo.Count(), grupo.Sum(r => r.Valor), grupo.Count(r => r.Origem == OrigemAtribuicao.Existente),
                grupo.Count(r => r.Origem == OrigemAtribuicao.Planilha), grupo.Count(r => r.Origem == OrigemAtribuicao.Distribuicao),
                grupo.Count(r => r.Origem == OrigemAtribuicao.Rebalanceamento));
        }).OrderBy(g => g.Nome).ThenBy(g => g.CobradoraId).ToArray();
    }

    private static HashSet<long> LerSelecao(string? json, int totalLinhas)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("Selecione ao menos um cliente apto da planilha.");

        string[]? chaves;
        try
        {
            chaves = JsonSerializer.Deserialize<string[]>(json);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("A seleção de clientes da planilha é inválida.", ex);
        }

        if (chaves is null || chaves.Length == 0)
            throw new ArgumentException("Selecione ao menos um cliente apto da planilha.");
        if (chaves.Length > totalLinhas)
            throw new ArgumentException("A seleção tem mais clientes que registros da planilha.");

        var selecao = new HashSet<long>();
        foreach (var chave in chaves)
        {
            if (!long.TryParse(chave, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id < 1)
                throw new ArgumentException("A seleção contém uma chave de cliente inválida.");
            if (!selecao.Add(id))
                throw new ArgumentException("A seleção contém um cliente repetido.");
        }
        return selecao;
    }

    private static void AplicarSelecao(List<Registro> registros, HashSet<long> selecao, HashSet<long> clientesAptos, string modo)
    {
        if (!selecao.IsSubsetOf(clientesAptos))
            throw new ArgumentException("A seleção contém um cliente sem registros aptos nesta planilha. Analise a planilha novamente e revise a seleção.");

        if ((modo is "substituir" or "limpar") && selecao.Count < clientesAptos.Count)
            throw new ArgumentException("Substituir e Limpar encerram vínculos do mês que ficam fora da carga. " +
                "Uma seleção parcial poderia encerrar negócios de clientes apenas desmarcados. Para testar poucos clientes, use Adicionar. " +
                "Para Substituir ou Limpar, selecione todos os clientes aptos.");

        registros.RemoveAll(r => !selecao.Contains(r.Cliente.Id));
    }

    internal static void ValidarMesCobranca(int mes, int ano)
    {
        if (mes is < 1 or > 12 || ano is < 2000 or > 2100)
            throw new ArgumentException("Informe um mês de cobrança válido entre janeiro de 2000 e dezembro de 2100.");
    }

    private static void ValidarModo(string modo, string? codigoPendencia, bool administrador)
    {
        if (modo is not ("adicionar" or "substituir" or "limpar" or "pendencias"))
            throw new ArgumentException("Modo de importação inválido.");
        if (modo == "limpar" && !administrador)
            throw new UnauthorizedAccessException("Somente administradores podem limpar a carga do mês.");
        if (modo == "pendencias" && string.IsNullOrWhiteSpace(codigoPendencia))
            throw new ArgumentException("Selecione um lote de pendências para reimportar.");
        if (modo != "pendencias" && codigoPendencia is not null)
            throw new ArgumentException("Use a operação Importação de pendências para enviar um lote.");
    }

    private static (long Cliente, string Origem, string Referencia, int Mes, int Ano) Chave(Registro r) =>
        (r.Cliente.Id, ChaveTexto(r.Linha.Estipulante), ChaveTexto(r.Linha.Matricula),
            r.Linha.CompetenciaMes, r.Linha.CompetenciaAno);

    private static string ChaveTexto(string? valor) => (valor ?? string.Empty).Trim().ToUpperInvariant();

    internal static string ChaveApolice(string origem)
    {
        var numero = NumeroApoliceRegex().Match(origem);
        return numero.Success ? numero.Value : ChaveTexto(origem);
    }

    [GeneratedRegex(@"\d{2}\.\d{3}\.\d{3}", RegexOptions.CultureInvariant)]
    private static partial Regex NumeroApoliceRegex();

    private static Dictionary<string, DateOnly> ValidarDatasFimCobranca(
        string? json, IReadOnlyList<ImportacaoApoliceDto> apolices)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("Informe a data fim da cobrança para todas as apólices da carga.");

        var esperadas = apolices.ToDictionary(apolice => apolice.Chave, StringComparer.Ordinal);
        var datas = new Dictionary<string, DateOnly>(StringComparer.Ordinal);
        try
        {
            using var documento = JsonDocument.Parse(json);
            if (documento.RootElement.ValueKind != JsonValueKind.Object)
                throw new ArgumentException("Envie as datas fim da cobrança por apólice.");

            foreach (var campo in documento.RootElement.EnumerateObject())
            {
                if (!esperadas.TryGetValue(campo.Name, out var apolice))
                    throw new ArgumentException($"A apólice '{campo.Name}' não faz parte dos negócios aptos da carga.");
                if (campo.Value.ValueKind != JsonValueKind.String ||
                    !DateOnly.TryParseExact(campo.Value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var data) || data.Year is < 2000 or > 2100)
                    throw new ArgumentException($"Informe uma data fim da cobrança válida para a apólice '{apolice.Rotulo}', entre 2000 e 2100.");
                if (!datas.TryAdd(campo.Name, data))
                    throw new ArgumentException($"Envie uma única data fim da cobrança para a apólice '{apolice.Rotulo}'.");
            }
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("O formato das datas fim da cobrança é inválido.", ex);
        }

        var faltante = apolices.FirstOrDefault(apolice => !datas.ContainsKey(apolice.Chave));
        if (faltante is not null)
            throw new ArgumentException($"Informe a data fim da cobrança para a apólice '{faltante.Rotulo}'.");

        return datas;
    }

    internal static ImportacaoNegociosLogDto Log(ImportacaoPlanilhaLinha linha, string status, string mensagem, decimal? valor, long? clienteId,
        string? cpfParaCadastro = null)
    {
        var cpf = NormalizarCpf(linha.Cpf);
        return new ImportacaoNegociosLogDto(linha.Ordem, linha.Aba, linha.Linha, status, mensagem,
            linha.Nome, cpf is null ? null : $"***.***.{cpf[6..9]}-{cpf[9..]}", linha.Matricula, valor,
            linha.CompetenciaMes == 0 ? null : new PeriodoCompetenciaDto(linha.CompetenciaMes, linha.CompetenciaAno),
            clienteId?.ToString(CultureInfo.InvariantCulture), linha.Original.CompetenciaTexto,
            status != "nao_importado" && linha.Matricula.Length == 0 ? [AlertaMatricula] : [],
            cpfParaCadastro is not null, cpfParaCadastro);
    }

    internal static string? CpfParaCadastro(string? cpfNormalizado, int clientesEncontrados) =>
        clientesEncontrados == 0 && DocumentoCadastro.Valido(cpfNormalizado, 1) ? cpfNormalizado : null;

    private static string? NormalizarCpf(string raw)
    {
        if (raw.Any(c => !char.IsAsciiDigit(c) && c is not ('.' or '-' or ' '))) return null;
        var digitos = DocumentoCadastro.ApenasDigitos(raw);
        return digitos.Length is > 0 and <= 11 && digitos.Any(c => c != '0') ? digitos.PadLeft(11, '0') : null;
    }

    private static string NormalizarNome(string? valor) => Regex.Replace(
        string.Concat((valor ?? string.Empty).Normalize(NormalizationForm.FormD).Where(c =>
            CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToUpperInvariant(), @"\s+", " ").Trim();

    private static string? Limitar(string? valor, int tamanho) =>
        valor is null ? null : valor[..Math.Min(valor.Length, tamanho)];

    private sealed record PlanoImportacao(ImportacaoPlanilhaAnaliseDto Analise, Registro[] Registros, Vinculo[] Encerrar,
        int TotalClientesAptos, int TotalRegistrosAptos, ImportacaoPendenciaLinha[] Pendencias, AlteracaoResponsavel[] Alteracoes, int? PeriodoAFechar);
    private sealed record Registro(ImportacaoPlanilhaLinha Linha, Cliente Cliente, decimal Valor, Negocio? Existente,
        long? Indicado, long? OperadorId, OrigemAtribuicao? Origem, bool Reiniciado, bool IndicacaoInvalida)
    {
        public bool Distribuivel => Existente is null || Reiniciado;
    }
    private enum OrigemAtribuicao { Existente, Planilha, Distribuicao, Rebalanceamento }
    private sealed record Cliente(long Id, string Nome, string Documento);
    private sealed record Cobradora(long Id, string Nome, string? Username, bool Ativo);
    private sealed record Negocio(long Id, Guid PublicId, long ClienteId, long? OperadorId, int Mes, int Ano,
        string? Referencia, string? Origem, decimal Valor, DateOnly? DataFimCobranca, bool Compartilhado);
    // Os campos exclusivos da limpeza não alteram a revisão de Substituir.
    private sealed record Vinculo(long OperacaoId, long NegocioId, string? Origem,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal Valor,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool EmAberto);
}
