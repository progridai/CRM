using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace ProgridPlus.Api.Importacoes;

internal static partial class PlanilhaPendenciasXlsx
{
    private const string Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    public static byte[] Gerar(IReadOnlyList<ImportacaoPendenciaLinha> linhas)
    {
        using var arquivo = new MemoryStream();
        using (var zip = new ZipArchive(arquivo, ZipArchiveMode.Create, leaveOpen: true))
        {
            AdicionarXml(zip, "[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                    <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                    <Default Extension="xml" ContentType="application/xml"/>
                    <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                    <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """);
            AdicionarXml(zip, "_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                    <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            AdicionarXml(zip, "xl/workbook.xml", """
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                    <sheets><sheet name="Pendências" sheetId="1" r:id="rId1"/></sheets>
                </workbook>
                """);
            AdicionarXml(zip, "xl/_rels/workbook.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                    <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                </Relationships>
                """);

            using var stream = zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
            using var xml = XmlWriter.Create(stream, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize });
            xml.WriteStartElement("worksheet", Spreadsheet);
            xml.WriteStartElement("sheetData", Spreadsheet);
            EscreverLinha(xml, 1, ["Estipulante", "Matrícula", "Nome", "CPF", "Competência", "Ano", "Situação", "Prêmio",
                "Cobrador", "ID Negócio CRM", "Motivo"]);
            for (var i = 0; i < linhas.Count; i++)
            {
                var (original, motivo) = linhas[i];
                EscreverLinha(xml, i + 2, [original.Estipulante, original.Matricula, original.Nome, original.Cpf,
                    original.CompetenciaTexto, original.AnoTexto, original.Situacao, original.Premio, original.Cobrador,
                    original.NegocioPublicId, motivo]);
            }
            xml.WriteEndElement();
            xml.WriteEndElement();
        }
        return arquivo.ToArray();
    }

    private static void AdicionarXml(ZipArchive zip, string caminho, string conteudo)
    {
        using var writer = new StreamWriter(zip.CreateEntry(caminho).Open(), new UTF8Encoding(false));
        writer.Write(conteudo);
    }

    private static void EscreverLinha(XmlWriter xml, int numero, string[] valores)
    {
        var linha = numero.ToString(CultureInfo.InvariantCulture);
        xml.WriteStartElement("row", Spreadsheet);
        xml.WriteAttributeString("r", linha);
        for (var i = 0; i < valores.Length; i++)
        {
            xml.WriteStartElement("c", Spreadsheet);
            xml.WriteAttributeString("r", (char)('A' + i) + linha);
            xml.WriteAttributeString("t", "inlineStr");
            xml.WriteStartElement("is", Spreadsheet);
            xml.WriteStartElement("t", Spreadsheet);
            xml.WriteAttributeString("xml", "space", null, "preserve");
            xml.WriteString(TextoEspecialRegex().Replace(valores[i], trecho => trecho.Length == 1
                ? FormattableString.Invariant($"_x{(int)trecho.Value[0]:X4}_")
                : "_x005F_" + trecho.Value[1..]));
            xml.WriteEndElement();
            xml.WriteEndElement();
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }

    // O Excel interpreta _xNNNN_ como um caractere, inclusive em strings inline.
    [GeneratedRegex(@"_x[0-9a-fA-F]{4}_|[\u0000-\u0008\u000B\u000C\u000E-\u001F\uFFFE\uFFFF]")]
    private static partial Regex TextoEspecialRegex();
}
