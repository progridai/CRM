using Dapper;
using Npgsql;
using ProgridPlus.Api.Contatos;

namespace ProgridPlus.Api.WhatsApp;

public sealed partial class WhatsAppServico
{
    internal static void ValidarSelecaoTelefones(CriarDisparoWhatsAppRequest request, Guid[] negocios, bool paraEnvio)
    {
        if (request.Telefones is not { } telefones) return;
        if (!EhIndividual(request) || negocios.Length != 1)
            throw new ArgumentException("Escolha telefones apenas no envio individual de um negócio.");
        if (paraEnvio && telefones.Count == 0)
            throw new ArgumentException("Marque pelo menos um número para enviar.");
        if (telefones.Count > 10)
            throw new ArgumentException("Selecione no máximo 10 números.");
        if (telefones.Any(item => item is null || item.Id <= 0)
            || telefones.Select(item => item.Id).Distinct().Count() != telefones.Count)
            throw new ArgumentException("A seleção contém telefones inválidos ou repetidos.");
    }

    private static async Task<IReadOnlyList<WhatsAppTelefoneDto>> ListarTelefonesAsync(
        NpgsqlConnection connection, long clienteId, CancellationToken ct)
    {
        const string sql = """
            SELECT pc.id AS Id, UPPER(pc.tipo_contato) AS Tipo, pc.valor AS Valor,
                   LEFT(pc.observacao, 500) AS Observacao
            FROM cadastro.cliente cl
            INNER JOIN core.pessoa_contato pc ON pc.pessoa_id = cl.pessoa_id
            WHERE cl.id = @ClienteId
              AND UPPER(pc.tipo_contato) IN ('CELULAR', 'TELEFONE')
              AND pc.ativo = true
              AND NULLIF(BTRIM(pc.valor), '') IS NOT NULL
            ORDER BY COALESCE(pc.principal, false) DESC,
                     CASE UPPER(pc.tipo_contato) WHEN 'CELULAR' THEN 0 ELSE 1 END, pc.id;
            """;
        var rows = await connection.QueryAsync<TelefoneWhatsAppRow>(new CommandDefinition(
            sql, new { ClienteId = clienteId }, cancellationToken: ct));
        return MontarTelefones(rows);
    }

    internal static IReadOnlyList<WhatsAppTelefoneDto> MontarTelefones(IEnumerable<TelefoneWhatsAppRow> rows)
    {
        var numeros = new HashSet<string>(StringComparer.Ordinal);
        return rows.Select((row, indice) =>
        {
            var numero = TelefoneBrasileiro.Normalizar(row.Valor);
            var motivo = numero is null ? "Este número não é válido para WhatsApp."
                : !numeros.Add(numero) ? "Já aparece nesta lista." : null;
            return new WhatsAppTelefoneDto(row.Id, row.Tipo, row.Valor, indice == 0, row.Observacao, numero, motivo);
        }).ToArray();
    }

    internal static IReadOnlyList<string> ResolverTelefonesSelecionados(
        IReadOnlyList<WhatsAppTelefoneDto> telefones, IReadOnlyList<WhatsAppTelefoneSelecionadoDto> selecao)
    {
        if (selecao.Count == 0)
            return telefones.Where(item => item.Motivo is null).Select(item => item.Numero!).ToArray();

        var disponiveis = telefones.ToDictionary(item => item.Id);
        var numeros = new HashSet<string>(StringComparer.Ordinal);
        var selecionados = new List<string>(selecao.Count);
        foreach (var item in selecao)
        {
            if (!disponiveis.TryGetValue(item.Id, out var telefone) || telefone.Motivo is not null
                || telefone.Numero is not { } numero || numero != item.Numero || !numeros.Add(numero))
                throw new ArgumentException("Um dos telefones selecionados mudou ou não está disponível para este cliente. Reabra a janela e confira os números.");
            selecionados.Add(numero);
        }
        return selecionados;
    }

    internal static IReadOnlyList<PreparacaoDestinatarios> SepararCampanhas(
        PreparacaoDestinatarios preparacao, bool individualComTelefones) =>
        individualComTelefones
            ? preparacao.Destinatarios.Select(destinatario =>
                new PreparacaoDestinatarios(1, [destinatario], [], [])).ToArray()
            : [preparacao];

    internal static WhatsAppDisparoResumoDto ResumirNumeros(
        WhatsAppDisparoResumoDto resumo, IReadOnlyList<WhatsAppResultadoNumeroDto> resultados)
    {
        if (resultados.Count == 1) return resumo with { ResultadosPorNumero = resultados };

        var status = resultados.Any(item => item.Status == "aceito_fornecedor") ? "aceito_fornecedor"
            : resultados.Any(item => item.Status == "resultado_incerto") ? "resultado_incerto" : "rejeitado";
        return resumo with
        {
            Status = status,
            TotalSelecionados = resultados.Count,
            TotalDestinatarios = resultados.Count,
            CampanhaIdExterno = null,
            HttpStatusFornecedor = null,
            MensagemRetorno = null,
            Erro = null,
            ResultadosPorNumero = resultados,
        };
    }

    internal sealed record TelefoneWhatsAppRow(long Id, string Tipo, string Valor, string? Observacao);
}
