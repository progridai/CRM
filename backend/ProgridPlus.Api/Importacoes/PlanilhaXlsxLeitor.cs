using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using ExcelDataReader;

namespace ProgridPlus.Api.Importacoes;

internal static partial class PlanilhaXlsxLeitor
{
    private const int MaximoLinhas = 20_000;
    private const long MaximoConteudoDescompactado = 100 * 1024 * 1024;
    private static readonly string[] ColunasObrigatorias = ["ESTIPULANTE", "CPF", "REFERENCIA", "COMPETENCIA", "PREMIO"];
    private static readonly string[] FormatosData = ["d/M/yyyy", "d-M-yyyy", "d.M.yyyy", "yyyy-M-d", "yyyy/M/d",
        "d/M/yyyy H:mm:ss", "yyyy-M-d H:mm:ss", "yyyy-M-d'T'H:mm:ss"];
    private static readonly double PrimeiraDataExcel = new DateTime(2000, 1, 1).ToOADate();
    private static readonly double LimiteDataExcel = new DateTime(2101, 1, 1).ToOADate();

    static PlanilhaXlsxLeitor() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static ImportacaoPlanilhaResultado Ler(Stream stream)
    {
        try
        {
            if (stream.ReadByte() == 'P' && stream.ReadByte() == 'K')
            {
                stream.Position = 0;
                using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
                if (zip.Entries.Sum(entry => entry.Length) > MaximoConteudoDescompactado)
                    throw new InvalidDataException("A planilha excede o limite de 100 MB de conteúdo descompactado. Divida o arquivo e tente novamente.");
            }
            stream.Position = 0;
            using var excel = ExcelReaderFactory.CreateReader(stream, new ExcelReaderConfiguration { LeaveOpen = true });
            var linhas = new List<ImportacaoPlanilhaLinha>();
            var abas = new List<string>();
            string[]? colunasFaltantes = null;

            do
            {
                Dictionary<string, int>? colunas = null;
                var numeroLinha = 0;
                while (excel.Read())
                {
                    numeroLinha++;
                    if (numeroLinha > MaximoLinhas + 30)
                        throw new InvalidDataException($"A aba “{excel.Name}” ultrapassa o limite de linhas. Divida o arquivo e tente novamente.");
                    if (colunas is null)
                    {
                        if (numeroLinha > 30) break;
                        var cabecalho = LerCabecalho(excel);
                        var faltantes = ColunasObrigatorias.Where(c => !cabecalho.ContainsKey(c)).ToArray();
                        if (faltantes.Length == 0)
                        {
                            colunas = cabecalho;
                            abas.Add(excel.Name);
                        }
                        else if (colunasFaltantes is null || faltantes.Length < colunasFaltantes.Length)
                            colunasFaltantes = faltantes;
                        continue;
                    }

                    string Original(string coluna) => colunas.TryGetValue(coluna, out var indice)
                        ? TextoCelula(excel.GetValue(indice))
                        : string.Empty;
                    if (colunas.Values.All(indice => string.IsNullOrWhiteSpace(FormatarCelula(excel.GetValue(indice)))))
                        continue;
                    if (linhas.Count >= MaximoLinhas)
                        throw new InvalidDataException("A planilha excede o limite de 20.000 linhas de dados.");

                    var original = new ImportacaoLinhaOriginal(Original("ESTIPULANTE"), Original("REFERENCIA"),
                        Original("NOME"), Original("CPF"), Original("COMPETENCIA"), Original("ANO"),
                        Original("SITUACAO"), Original("PREMIO"), Original("COBRADOR"), Original("IDNEGOCIOCRM"));
                    TentarLerCompetencia(original.CompetenciaTexto.Trim(), original.AnoTexto.Trim(), out var mes, out var ano);
                    linhas.Add(new ImportacaoPlanilhaLinha(linhas.Count + 1, excel.Name, numeroLinha,
                        original.Estipulante.Trim(), original.Matricula.Trim(), original.Nome.Trim(), original.Cpf.Trim(), mes, ano,
                        original.Situacao.Trim(), original.Premio.Trim(), original.Cobrador.Trim(), original.NegocioPublicId.Trim(), original));
                }
            } while (excel.NextResult());

            if (abas.Count == 0)
            {
                var faltantes = string.Join(", ", (colunasFaltantes ?? ColunasObrigatorias).Select(c =>
                    c == "REFERENCIA" ? "MATRICULA (ou APOLICE, CONTRATO ou REFERENCIA)" : c));
                throw new InvalidDataException($"Cabeçalho incompleto. Confira as colunas {faltantes}. Os cabeçalhos obrigatórios devem estar na mesma linha, entre as primeiras 30 linhas da aba.");
            }
            if (linhas.Count == 0)
                throw new InvalidDataException("As abas com os cabeçalhos obrigatórios não têm linhas de dados.");
            return new ImportacaoPlanilhaResultado(abas, linhas);
        }
        catch (Exception ex) when (ex is ExcelDataReader.Exceptions.ExcelReaderException or IOException or FormatException or ArgumentException)
        {
            throw new InvalidDataException("Não foi possível ler a planilha. Confira se o arquivo abre no Excel e se está sem senha.", ex);
        }
    }

    private static Dictionary<string, int> LerCabecalho(IExcelDataReader excel)
    {
        var colunas = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < excel.FieldCount; i++)
        {
            var texto = FormatarCelula(excel.GetValue(i)).Normalize(NormalizationForm.FormD);
            var nome = string.Concat(texto.Where(char.IsLetterOrDigit)).ToUpperInvariant();
            nome = nome switch
            {
                "CLIENTE" or "SEGURADO" => "NOME",
                "MATRCULA" => "MATRICULA",
                "COMPETNCIA" => "COMPETENCIA",
                "SITUAO" => "SITUACAO",
                "COBRADORA" or "RESPONSAVEL" => "COBRADOR",
                _ => nome,
            };
            if (nome is not ("" or "MOTIVO")) colunas.TryAdd(nome, i);
        }

        foreach (var nome in new[] { "APOLICE", "CONTRATO", "MATRICULA" })
        {
            if (!colunas.TryGetValue(nome, out var indice)) continue;
            colunas["REFERENCIA"] = indice;
            break;
        }

        return colunas;
    }

    private static string FormatarCelula(object? valor) => TextoCelula(valor).Trim();

    private static string TextoCelula(object? valor) => valor switch
    {
        DateTime data => data.ToString("MM/yyyy", CultureInfo.InvariantCulture),
        IFormattable numero => numero.ToString(null, CultureInfo.InvariantCulture),
        _ => valor?.ToString() ?? string.Empty,
    };

    private static void TentarLerCompetencia(string texto, string anoTexto, out int mes, out int ano)
    {
        var periodo = PeriodoRegex().Match(texto);
        if (!periodo.Success) periodo = PeriodoInvertidoRegex().Match(texto);
        if (periodo.Success)
        {
            mes = int.Parse(periodo.Groups["mes"].Value, CultureInfo.InvariantCulture);
            ano = int.Parse(periodo.Groups["ano"].Value, CultureInfo.InvariantCulture);
        }
        else if (DateTime.TryParseExact(texto, FormatosData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
            (mes, ano) = (data.Month, data.Year);
        else if (texto.Length == 6 && int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var periodoInt))
        {
            mes = periodoInt % 100;
            ano = periodoInt / 100;
        }
        else
        {
            int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out mes);
            int.TryParse(anoTexto, NumberStyles.None, CultureInfo.InvariantCulture, out ano);
            if (mes is < 1 or > 12 && double.TryParse(texto.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var serial) && serial >= PrimeiraDataExcel && serial < LimiteDataExcel)
            {
                var dataExcel = DateTime.FromOADate(serial);
                (mes, ano) = (dataExcel.Month, dataExcel.Year);
            }
        }
        if (mes is < 1 or > 12 || ano is < 2000 or > 2100)
            (mes, ano) = (0, 0);
    }

    [GeneratedRegex(@"^(?<mes>[0-9]{1,2})\s*[/\-.]\s*(?<ano>[0-9]{4})$", RegexOptions.CultureInvariant)]
    private static partial Regex PeriodoRegex();

    [GeneratedRegex(@"^(?<ano>[0-9]{4})\s*[/\-.]\s*(?<mes>[0-9]{1,2})$", RegexOptions.CultureInvariant)]
    private static partial Regex PeriodoInvertidoRegex();
}
