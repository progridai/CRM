namespace ProgridPlus.Api.Negocios;

public static class NegocioValor
{
    private const decimal ValorMaximo = 999_999_999_999.99m;

    public static decimal Normalizar(decimal valor)
    {
        var normalizado = decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
        if (normalizado <= 0)
            throw new ArgumentException("O valor do débito deve ser maior que zero.");
        if (normalizado > ValorMaximo)
            throw new ArgumentException("O valor do débito deve ser de até R$ 999.999.999.999,99.");

        return normalizado;
    }
}
