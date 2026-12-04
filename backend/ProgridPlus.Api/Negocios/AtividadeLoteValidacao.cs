namespace ProgridPlus.Api.Negocios;

public static class AtividadeLoteValidacao
{
    public static Guid[] ValidarEntrada(IReadOnlyList<Guid>? negocioIds, string? tipo, string? titulo)
    {
        if (string.IsNullOrWhiteSpace(tipo) || string.IsNullOrWhiteSpace(titulo))
            throw new ArgumentException("Tipo e Título são obrigatórios.");

        if (negocioIds is null || negocioIds.Count == 0)
            throw new ArgumentException("Selecione ao menos um negócio.");

        if (negocioIds.Count > 50)
            throw new ArgumentException("Selecione no máximo 50 negócios por atividade.");

        return negocioIds.Distinct().ToArray();
    }

    public static void ValidarDestinos(int quantidadeSolicitada, IReadOnlyCollection<long> clientesDosNegocios)
    {
        if (clientesDosNegocios.Count != quantidadeSolicitada)
            throw new InvalidOperationException("Um ou mais negócios selecionados não existem ou estão inativos.");

        if (clientesDosNegocios.Distinct().Skip(1).Any())
            throw new InvalidOperationException("Os negócios selecionados precisam ser do mesmo cliente.");
    }
}
