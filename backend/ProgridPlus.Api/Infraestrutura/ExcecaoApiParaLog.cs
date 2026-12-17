using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ProgridPlus.Api.Infraestrutura;

internal sealed partial class ExcecaoApiParaLog : Exception
{
    private readonly string? _tipoOriginal;

    internal ExcecaoApiParaLog(Exception original) : base(MensagemSegura(original))
    {
        _tipoOriginal = original.GetType().FullName;
        StackTrace = new StackTrace(original, fNeedFileInfo: false).ToString().TrimEnd();
    }

    public override string StackTrace { get; }

    public override string ToString() => $"{_tipoOriginal}: {Message}{Environment.NewLine}{StackTrace}";

    private static string MensagemSegura(Exception excecao)
    {
        // Mensagens de bancos e de integrações podem trazer credenciais ou dados externos.
        // Preserve apenas diagnósticos conhecidos cujo formato contém tipos e nomes de campos.
        if (excecao is InvalidOperationException)
        {
            var mensagem = excecao.Message;
            if (mensagem is "Missing DefaultConnection string"
                or "The ConnectionString property has not been initialized."
                or "Sequence contains no elements"
                or "Sequence contains more than one element"
                or "Sequence contains more than one matching element")
                return mensagem;

            if (mensagem.Length <= 2048 && DiagnosticoMapeamentoOuDi().IsMatch(mensagem))
                return mensagem;
        }

        return "Mensagem interna omitida para proteger dados sensíveis.";
    }

    [GeneratedRegex("""
        \A(?:A parameterless default constructor or one matching signature \([A-Za-z0-9_.,+\x60\[\] ]*\) is required for [A-Za-z0-9_.+\x60]+ materialization|Unable to resolve service for type '[A-Za-z0-9_.+\x60]+' while attempting to activate '[A-Za-z0-9_.+\x60]+'\.|Cannot (?:consume scoped service '[A-Za-z0-9_.+\x60]+' from singleton '[A-Za-z0-9_.+\x60]+'|resolve scoped service '[A-Za-z0-9_.+\x60]+' from root provider)\.)\z
        """, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DiagnosticoMapeamentoOuDi();
}
