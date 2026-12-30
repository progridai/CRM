using Dapper;
using Npgsql;
using ProgridPlus.Api.Negocios;

namespace ProgridPlus.Api.WhatsApp;

public sealed class SisnetsulProcessadorWebhook(IConfiguration config, ILogger<SisnetsulProcessadorWebhook> logger)
{
    internal static readonly string RegistrarEvento = $"""
        WITH negocios AS (
            SELECT n.id
            FROM crm.negocio n
            JOIN cadastro.cliente cl ON cl.id = n.cliente_id
            WHERE n.ativo AND n.deleted_at IS NULL AND NOT n.ocultado_manualmente
              AND {CicloCobranca.Operavel("n")}
              AND EXISTS (
                  SELECT 1 FROM core.pessoa_contato pc
                  WHERE pc.pessoa_id = cl.pessoa_id AND pc.ativo
                    AND UPPER(pc.tipo_contato) IN ('CELULAR', 'TELEFONE')
                    AND COALESCE(NULLIF(pc.valor_normalizado, ''),
                                 regexp_replace(pc.valor, '[^0-9]', '', 'g')) = ANY(@Numeros)
              )
        ), operador AS (
            SELECT CASE WHEN COUNT(*) = 1 THEN MIN(o.operador_id) END AS id
            FROM crm.sisnetsul_operador o
            WHERE lower(btrim(o.agente_nome)) = lower(@Agente)
        ), disparo AS (
            SELECT MAX(d.criado_em) AS enviado_em
            FROM crm.whatsapp_disparo d
            JOIN crm.whatsapp_disparo_destinatario dest ON dest.disparo_id = d.id
            WHERE @Atendimento AND EXISTS (SELECT 1 FROM negocios)
              AND d.criado_em BETWEEN @OcorridoEm - INTERVAL '72 hours' AND @OcorridoEm
              AND dest.numero = ANY(@Numeros) AND dest.status = 'aceito_fornecedor'
        ), historico AS (
            INSERT INTO crm.negocio_historico (negocio_id, usuario_id, tipo_evento, descricao, ocorrido_em)
            SELECT n.id, o.id, @Tipo,
                concat_ws(' · ', @Descricao,
                    CASE WHEN @Agente IS NOT NULL THEN 'Agente: ' || @Agente END,
                    CASE WHEN @Fila IS NOT NULL THEN 'Fila: ' || @Fila END,
                    CASE WHEN @Protocolo IS NOT NULL THEN 'Protocolo: ' || @Protocolo END,
                    'resposta ao disparo de ' || to_char(d.enviado_em AT TIME ZONE 'America/Sao_Paulo', 'DD/MM HH24:MI')),
                @OcorridoEm
            FROM negocios n CROSS JOIN operador o CROSS JOIN disparo d
            RETURNING negocio_id
        )
        INSERT INTO crm.whatsapp_resposta_alerta
            (webhook_evento_id, negocio_id, operador_id, ocorrido_em, numero, canal, agente, fila, protocolo, disparo_em, respondido_em)
        SELECT @Id, h.negocio_id, o.id, @OcorridoEm, @Numero, @Canal, @Agente, @Fila, @Protocolo, d.enviado_em, envio.enviado_em
        FROM historico h CROSS JOIN operador o CROSS JOIN disparo d
        LEFT JOIN crm.whatsapp_resposta_envio envio ON envio.canal = @Canal AND envio.numero = @NumeroConversa
            AND envio.enviado_em > @OcorridoEm
        WHERE @Atendimento;
        """;

    internal async Task<bool> TentarProcessarAsync(long id, string traceId, CancellationToken ct)
    {
        try
        {
            return await ProcessarAsync(id, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Processamento do webhook Sisnetsul pendente. Evento {EventoId}, tipo {Tipo}, TraceId {TraceId}.",
                id, ex.GetType().Name, traceId);
            return false;
        }
    }

    internal async Task<bool> ProcessarAsync(long id, CancellationToken ct)
    {
        await using var conn = Conectar();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(CicloCobranca.BloquearViradaSql, transaction: tx, cancellationToken: ct));
        var bruto = await conn.QuerySingleOrDefaultAsync<EventoBruto>(new CommandDefinition("""
            SELECT payload::text AS Payload, recebido_em AS RecebidoEm FROM crm.sisnetsul_webhook_evento
            WHERE id = @id AND NOT processado FOR UPDATE SKIP LOCKED;
            """, new { id }, tx, cancellationToken: ct));
        if (bruto is null)
            return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT processado FROM crm.sisnetsul_webhook_evento WHERE id = @id;",
                new { id }, tx, cancellationToken: ct));

        var evento = SisnetsulEventoConversa.Ler(bruto.Payload);
        string? chaveEvento = null;
        if (evento is not null && (!evento.MensagemEnviada || evento.OcorridoEm <= bruto.RecebidoEm))
        {
            // Atendimento e encerramento podem compartilhar o identificador da conversa.
            var chave = evento.Tipo + ":" + evento.Id;
            await conn.ExecuteAsync(new CommandDefinition(
                "SELECT pg_advisory_xact_lock(hashtextextended('crm.sisnetsul.webhook:' || @chave, 0));",
                new { chave }, tx, cancellationToken: ct));
            var duplicado = await conn.ExecuteScalarAsync<bool>(new CommandDefinition("""
                SELECT EXISTS (SELECT 1 FROM crm.sisnetsul_webhook_evento WHERE chave_evento = @chave);
                """, new { chave }, tx, cancellationToken: ct));
            if (!duplicado)
            {
                chaveEvento = chave;
                if (evento.MensagemEnviada)
                {
                    await SisnetsulAlertas.RegistrarEnviosAsync(conn, tx, evento.Canal, [evento.Numero], evento.OcorridoEm, ct);
                }
                else
                {
                    var numeros = SisnetsulEventoConversa.VariantesTelefone(evento.Numero);
                    var numeroConversa = SisnetsulAlertas.NumeroDaConversa(numeros);
                    if (evento.Atendimento)
                        await SisnetsulAlertas.BloquearConversaAsync(conn, tx, evento.Canal, numeroConversa, ct);

                    await conn.ExecuteAsync(new CommandDefinition(RegistrarEvento, new
                    {
                        Id = id,
                        evento.Atendimento, evento.OcorridoEm, evento.Numero, evento.Canal, evento.Agente, evento.Fila, evento.Protocolo,
                        Numeros = numeros,
                        NumeroConversa = numeroConversa,
                        Tipo = evento.Atendimento ? "whatsapp_resposta" : "whatsapp_encerramento",
                        Descricao = evento.Atendimento ? "Cliente respondeu no WhatsApp" : "Conversa encerrada na Sisnetsul",
                    }, tx, cancellationToken: ct));
                }
            }
        }

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE crm.sisnetsul_webhook_evento SET processado = true, chave_evento = @chaveEvento WHERE id = @id;
            """, new { id, chaveEvento }, tx, cancellationToken: ct));
        await tx.CommitAsync(ct);
        return true;
    }

    internal async Task<long[]> ListarPendentesAsync(long depoisDe, CancellationToken ct)
    {
        await using var conn = Conectar();
        var ids = await conn.QueryAsync<long>(new CommandDefinition("""
            SELECT id FROM crm.sisnetsul_webhook_evento
            WHERE NOT processado AND id > @depoisDe ORDER BY id LIMIT 100;
            """, new { depoisDe }, cancellationToken: ct));
        return ids.ToArray();
    }

    private sealed record EventoBruto(string Payload, DateTime RecebidoEm);

    private NpgsqlConnection Conectar() => new(config.GetConnectionString("DefaultConnection"));
}
