using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace ProgridPlus.Api.Planilhas;

internal static partial class PlanilhaXlsx
{
    private const string Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    public static byte[] Gerar(string aba, IEnumerable<object?[]> linhas)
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
            AdicionarXml(zip, "xl/workbook.xml", $"""
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                    <sheets><sheet name="{System.Security.SecurityElement.Escape(aba)}" sheetId="1" r:id="rId1"/></sheets>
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
            var numero = 0;
            foreach (var linha in linhas)
                EscreverLinha(xml, ++numero, linha);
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

    private static void EscreverLinha(XmlWriter xml, int numero, object?[] valores)
    {
        var linha = numero.ToString(CultureInfo.InvariantCulture);
        xml.WriteStartElement("row", Spreadsheet);
        xml.WriteAttributeString("r", linha);
        for (var i = 0; i < valores.Length; i++)
        {
            xml.WriteStartElement("c", Spreadsheet);
            xml.WriteAttributeString("r", Coluna(i) + linha);
            if (valores[i] is int or long or decimal)
            {
                xml.WriteElementString("v", Spreadsheet, Convert.ToString(valores[i], CultureInfo.InvariantCulture));
                xml.WriteEndElement();
                continue;
            }
            var texto = valores[i] switch
            {
                DateOnly data => data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                { } valor => Convert.ToString(valor, CultureInfo.InvariantCulture) ?? "",
                null => "",
            };
            xml.WriteAttributeString("t", "inlineStr");
            xml.WriteStartElement("is", Spreadsheet);
            xml.WriteStartElement("t", Spreadsheet);
            xml.WriteAttributeString("xml", "space", null, "preserve");
            xml.WriteString(TextoEspecialRegex().Replace(texto, trecho => trecho.Length == 1
                ? FormattableString.Invariant($"_x{(int)trecho.Value[0]:X4}_")
                : "_x005F_" + trecho.Value[1..]));
            xml.WriteEndElement();
            xml.WriteEndElement();
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }

    private static string Coluna(int indice)
    {
        var nome = "";
        for (var numero = indice + 1; numero > 0; numero = (numero - 1) / 26)
            nome = (char)('A' + (numero - 1) % 26) + nome;
        return nome;
    }

    // O Excel interpreta _xNNNN_ como um caractere, inclusive em strings inline.
    [GeneratedRegex(@"_x[0-9a-fA-F]{4}_|[\u0000-\u0008\u000B\u000C\u000E-\u001F\uFFFE\uFFFF]")]
    private static partial Regex TextoEspecialRegex();
}
