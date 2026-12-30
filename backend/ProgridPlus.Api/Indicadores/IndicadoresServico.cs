using System.Data;
using Dapper;
using Npgsql;
using ProgridPlus.Api.Negocios;
using ProgridPlus.Api.Seguranca;
using ProgridPlus.Api.Voip;

namespace ProgridPlus.Api.Indicadores;

public sealed class IndicadoresServico(IConfiguration configuration)
{
    private static string NegociosSql(bool incluirCliente)
    {
        const string colunasCliente = ", p.nome AS NomeCliente, n.referencia AS Referencia";
        const string vinculoCliente = """
            LEFT JOIN cadastro.cliente cl ON cl.id = n.cliente_id
            LEFT JOIN core.pessoa p ON p.id = cl.pessoa_id
            """;
        return $"""
        WITH meses_cobranca AS ({NegociosConsulta.ResumoVinculosMensaisSql})
        SELECT n.id, n.public_id AS PublicId, n.valor, n.origem, n.operador_id AS OperadorId,
               op.nome AS Operador, n.competencia_int AS Competencia, atual.nome AS Etapa, atual.codigo AS EtapaCodigo,
               etapa_corte.codigo AS CodigoNoCorte,
               historico.ocorrido_em AS QuitadoEm,
               (etapa_corte.codigo = 'quitado' AND etapa_corte.classificacao = 'fechada_positiva'
                   AND historico.ocorrido_em IS NOT NULL) AS QuitadoNoCorte,
               COALESCE(carga.data_hora, n.created_at) AS LiberadoEm,
               COALESCE(mc.meses, ARRAY[]::text[]) AS MesesCobranca,
               n.data_fim_cobranca::timestamp AS Prazo,
               etiqueta.public_id AS EtiquetaId, etiqueta.nome AS Etiqueta,
               COALESCE(etiqueta.nome_normalizado = 'boleto enviado', false) AS Boleto{(incluirCliente ? colunasCliente : "")}
        FROM crm.negocio n
        {(incluirCliente ? vinculoCliente : "")}
        JOIN crm.negocio_etapa atual ON atual.id = n.etapa_id
        LEFT JOIN seguranca.usuario op ON op.id = n.operador_id
        LEFT JOIN meses_cobranca mc ON mc.negocio_id = n.id
        LEFT JOIN crm.etiqueta_negocio etiqueta ON etiqueta.id = n.etiqueta_id
        LEFT JOIN LATERAL (
            SELECT MIN(o.data_hora) AS data_hora
            FROM crm.importacao_negocio i
            JOIN crm.importacao_operacao o ON o.id = i.importacao_operacao_id
            WHERE i.negocio_id = n.id AND o.resultado = 'SUCESSO' AND o.tipo_operacao = 'IMPORTACAO'
        ) carga ON true
        LEFT JOIN LATERAL (
            SELECT h.etapa_nova_id
            FROM crm.negocio_historico h
            WHERE h.negocio_id = n.id AND h.etapa_nova_id IS NOT NULL AND h.ocorrido_em < @Ate
            ORDER BY h.ocorrido_em DESC, h.id DESC LIMIT 1
        ) anterior ON true
        LEFT JOIN LATERAL (
            SELECT h.etapa_anterior_id
            FROM crm.negocio_historico h
            WHERE anterior.etapa_nova_id IS NULL AND h.negocio_id = n.id
                AND h.etapa_anterior_id IS NOT NULL AND h.ocorrido_em >= @Ate
            ORDER BY h.ocorrido_em, h.id LIMIT 1
        ) posterior ON true
        JOIN crm.negocio_etapa etapa_corte
            ON etapa_corte.id = COALESCE(anterior.etapa_nova_id, posterior.etapa_anterior_id, n.etapa_id)
        LEFT JOIN LATERAL (
            SELECT h.ocorrido_em
            FROM crm.negocio_historico h
            JOIN crm.negocio_etapa destino ON destino.id = h.etapa_nova_id
                AND destino.codigo = 'quitado' AND destino.classificacao = 'fechada_positiva'
            WHERE h.negocio_id = n.id AND h.ocorrido_em < @Ate
              AND h.etapa_anterior_id IS DISTINCT FROM h.etapa_nova_id
              AND h.tipo_evento IN ('criado', 'mudanca_etapa', 'etapa_alterada', 'encerrado')
            ORDER BY h.ocorrido_em DESC, h.id DESC LIMIT 1
        ) historico ON true
        WHERE n.ativo AND n.deleted_at IS NULL AND NOT {NegociosConsulta.OcultoNoResumoSql}
          AND (@Escopo IS NULL OR n.operador_id = @Escopo)
        """;
    }

    private static readonly string ContatosSql = $"""
        WITH eventos AS (
            SELECT a.negocio_id, a.usuario_id, a.ocorrido_em, a.tipo AS canal,
                   (a.tipo = 'ligacao' AND a.titulo = @TituloAtividadeVoip) AS integracao
            FROM crm.atividade a
            WHERE a.deleted_at IS NULL AND a.tipo IN ('ligacao', 'whatsapp')
              AND (a.tipo <> 'whatsapp' OR a.titulo <> 'Mensagem inicial enviada'
                OR COALESCE(a.descricao, '') NOT LIKE 'Mensagem inicial aceita pela Sisnetsul%')
              -- O histórico VoIP conta o aceite. Sem ele, conta apenas uma atividade da chamada.
              AND (a.tipo <> 'ligacao' OR NOT EXISTS (
                  SELECT 1 FROM crm.voip_chamada v
                  WHERE v.id = COALESCE(a.voip_chamada_id, a.public_id) AND v.status = 'aceito'
              ))
              AND (a.voip_chamada_id IS NULL OR a.public_id = (
                  SELECT replica.public_id FROM crm.atividade replica
                  WHERE replica.voip_chamada_id = a.voip_chamada_id AND replica.deleted_at IS NULL
                  ORDER BY (replica.public_id = a.voip_chamada_id) DESC, replica.negocio_id
                  LIMIT 1
              ))
              AND a.ocorrido_em >= COALESCE(@Desde, '-infinity'::timestamptz) AND a.ocorrido_em < @Ate
            UNION ALL
            SELECT r.negocio_id, d.usuario_id, COALESCE(d.concluido_em, r.criado_em), 'whatsapp', true
            FROM crm.whatsapp_disparo_destinatario r JOIN crm.whatsapp_disparo d ON d.id = r.disparo_id
            WHERE r.status = 'aceito_fornecedor'
              AND COALESCE(d.concluido_em, r.criado_em) >= COALESCE(@Desde, '-infinity'::timestamptz) AND COALESCE(d.concluido_em, r.criado_em) < @Ate
            UNION ALL
            SELECT r.negocio_id, d.usuario_id, r.criado_em, 'sms', true
            FROM crm.sms_destinatario r JOIN crm.sms_disparo d ON d.id = r.disparo_id
            WHERE r.status = 'aceito' AND r.criado_em >= COALESCE(@Desde, '-infinity'::timestamptz) AND r.criado_em < @Ate
            UNION ALL
            SELECT v.negocio_id, v.usuario_id, v.criado_em, 'ligacao', true
            FROM crm.voip_chamada v
            WHERE v.status = 'aceito' AND v.criado_em >= COALESCE(@Desde, '-infinity'::timestamptz) AND v.criado_em < @Ate
        )
        SELECT e.negocio_id AS NegocioId, e.usuario_id AS UsuarioId,
               COALESCE(u.nome, 'Usuário indisponível') AS Usuario,
               e.ocorrido_em AS OcorridoEm, e.canal, e.integracao
        FROM eventos e
        JOIN crm.negocio n ON n.id = e.negocio_id
        LEFT JOIN seguranca.usuario u ON u.id = e.usuario_id
        WHERE e.usuario_id IS NOT NULL AND n.ativo AND n.deleted_at IS NULL
          AND (@Escopo IS NULL OR (n.operador_id = @Escopo AND e.usuario_id = @Escopo))
          AND (@Periodo IS NULL OR {CicloCobranca.NoPeriodo("n", "@Periodo")})
        """;

    private NpgsqlConnection Conectar() => new(configuration.GetConnectionString("DefaultConnection"));

    public async Task<RelatorioIndicadores> ConsultarAsync(string aba, IndicadoresFiltro filtro,
        UsuarioAcesso acesso, bool exportar, CancellationToken ct)
    {
        var selecionarRecente = filtro.MesCobranca == "recente";
        if (selecionarRecente)
            filtro = filtro with { MesCobranca = null };
        var periodo = IndicadoresCalculo.Validar(aba, filtro);
        long? escopo = acesso.AcessoTotal ? null : acesso.UsuarioId;
        var parametros = new
        {
            Escopo = escopo,
            Desde = periodo.Inicio is { } inicio ? IndicadoresCalculo.InicioUtc(inicio) : (DateTime?)null,
            Ate = IndicadoresCalculo.InicioUtc(periodo.Corte.AddDays(1)),
            TituloAtividadeVoip = VoipServico.TituloAtividade,
        };

        await using var db = Conectar();
        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var meta = await db.ExecuteScalarAsync<decimal?>(new CommandDefinition(
            "SELECT meta_percentual FROM crm.configuracao_indicador WHERE id = 1;", transaction: tx, cancellationToken: ct));
        var negocios = await db.QueryAsync<NegocioIndicadorLinha>(
            new CommandDefinition(NegociosSql(incluirCliente: aba == "etiquetas"), parametros, tx, cancellationToken: ct));
        var meses = (await db.QueryAsync<string>(new CommandDefinition(
            NegociosConsulta.QueryMesesCobranca, transaction: tx, cancellationToken: ct))).ToArray();
        if (selecionarRecente)
            filtro = filtro with { MesCobranca = meses.FirstOrDefault() ?? "Todos" };
        IEnumerable<ContatoIndicadorLinha> contatos = aba == "etiquetas"
            ? []
            : await db.QueryAsync<ContatoIndicadorLinha>(new CommandDefinition(ContatosSql, new
            {
                parametros.Escopo, parametros.Desde, parametros.Ate, parametros.TituloAtividadeVoip,
                Periodo = CicloCobranca.Numero(IndicadoresCalculo.MesCalendario(filtro.MesCobranca)),
            }, tx, cancellationToken: ct));
        IReadOnlyDictionary<string, MetaEstipulante>? metas = null;
        if (aba is "estipulantes" or "visao-geral" && IndicadoresCalculo.MesCalendario(filtro.MesCobranca) is not null)
        {
            var registros = await db.QueryAsync<(string Empresa, decimal? Valor, decimal? Percentual, DateTime? Prazo)>(
                new CommandDefinition("""
                    SELECT chave_empresa, valor, percentual, prazo::timestamp
                    FROM crm.meta_indicador_estipulante
                    WHERE mes_cobranca = @MesCobranca;
                    """, new { filtro.MesCobranca }, tx, cancellationToken: ct));
            metas = registros.ToDictionary(r => r.Empresa, r =>
                new MetaEstipulante(r.Valor, r.Percentual, r.Prazo is { } prazo ? DateOnly.FromDateTime(prazo) : null));
        }
        var fechamentos = await FechamentosCobranca.ListarAsync(db, tx, ct);
        await tx.CommitAsync(ct);

        var relatorio = IndicadoresCalculo.Gerar(aba, filtro, periodo, meta ?? IndicadoresCalculo.MetaPadrao,
            escopo, negocios, contatos, exportar, metas);
        return relatorio with { Opcoes = relatorio.Opcoes with { MesesCobranca = meses, Fechamentos = fechamentos } };
    }

    public async Task<MetaIndicadores> SalvarMetaAsync(MetaIndicadores meta, CancellationToken ct)
    {
        if (meta.Percentual <= 0 || meta.Percentual > 100 || decimal.Round(meta.Percentual, 2) != meta.Percentual)
            throw new ArgumentException("Informe uma meta maior que zero e de até 100%, com até duas casas decimais.");

        await using var db = Conectar();
        await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm.configuracao_indicador (id, meta_percentual) VALUES (1, @Percentual)
            ON CONFLICT (id) DO UPDATE SET meta_percentual = excluded.meta_percentual;
            """, meta, cancellationToken: ct));
        return meta;
    }

    public async Task SalvarMetaEstipulanteAsync(SalvarMetaEstipulante meta, CancellationToken ct)
    {
        ValidarChaveMeta(meta.ChaveEmpresa, meta.MesCobranca);
        if (meta.Valor is null && meta.Percentual is null)
            throw new ArgumentException("Informe a meta em reais ou em porcentagem.");
        if (meta.Valor is { } valor && (valor <= 0 || valor > 99_999_999_999_999.99m || decimal.Round(valor, 2) != valor))
            throw new ArgumentException("Informe um valor em reais positivo com até duas casas decimais.");
        if (meta.Percentual is { } percentual && (percentual <= 0 || percentual > 100 || decimal.Round(percentual, 2) != percentual))
            throw new ArgumentException("Informe um percentual maior que zero e de até 100, com até duas casas decimais.");

        await using var db = Conectar();
        await db.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm.meta_indicador_estipulante (chave_empresa, mes_cobranca, valor, percentual, prazo)
            VALUES (@ChaveEmpresa, @MesCobranca, @Valor, @Percentual, CAST(@Prazo AS date))
            ON CONFLICT (mes_cobranca, chave_empresa) DO UPDATE
            SET valor = excluded.valor, percentual = excluded.percentual, prazo = excluded.prazo;
            """, new { meta.ChaveEmpresa, meta.MesCobranca, meta.Valor, meta.Percentual,
                Prazo = meta.Prazo?.ToDateTime(TimeOnly.MinValue) }, cancellationToken: ct));
    }

    public async Task RemoverMetaEstipulanteAsync(string chaveEmpresa, string mesCobranca, CancellationToken ct)
    {
        ValidarChaveMeta(chaveEmpresa, mesCobranca);
        await using var db = Conectar();
        await db.ExecuteAsync(new CommandDefinition("""
            DELETE FROM crm.meta_indicador_estipulante WHERE chave_empresa = @chaveEmpresa AND mes_cobranca = @mesCobranca;
            """, new { chaveEmpresa, mesCobranca }, cancellationToken: ct));
    }

    private static void ValidarChaveMeta(string chaveEmpresa, string mesCobranca)
    {
        if (IndicadoresCalculo.MesCalendario(mesCobranca) is null)
            throw new ArgumentException("Escolha um mês de cobrança para configurar a meta.");
        var chaveNormalizada = OrigemIndicadores.Ler(chaveEmpresa).ChaveEmpresa;
        if (chaveEmpresa != chaveNormalizada || chaveEmpresa == OrigemIndicadores.SemVinculo)
            throw new ArgumentException("Escolha um estipulante válido para configurar a meta.");
    }
}
