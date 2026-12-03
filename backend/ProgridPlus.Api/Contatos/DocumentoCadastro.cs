namespace ProgridPlus.Api.Contatos;

internal static class DocumentoCadastro
{
    public static string ApenasDigitos(string? documento) => string.Concat((documento ?? "").Where(char.IsAsciiDigit));

    public static bool Valido(string? documento, short tipoPessoa)
    {
        var digitos = ApenasDigitos(documento);
        return tipoPessoa switch
        {
            1 when digitos.Length == 11 => !Repetido(digitos) && Verificador(digitos, 9, false) && Verificador(digitos, 10, false),
            2 when digitos.Length == 14 => !Repetido(digitos) && Verificador(digitos, 12, true) && Verificador(digitos, 13, true),
            _ => false,
        };
    }

    private static bool Repetido(string digitos) => digitos.All(d => d == digitos[0]);

    private static bool Verificador(string digitos, int posicao, bool cnpj)
    {
        var soma = 0;
        for (var i = 0; i < posicao; i++)
        {
            var distancia = posicao - i - 1;
            var peso = 2 + (cnpj ? distancia % 8 : distancia);
            soma += (digitos[i] - '0') * peso;
        }
        var resto = soma % 11;
        return digitos[posicao] - '0' == (resto < 2 ? 0 : 11 - resto);
    }
}
