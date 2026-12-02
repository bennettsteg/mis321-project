using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace CraftStore.Web.Services.Reporting.Export;

/// <summary>
/// An Excel workbook (.xlsx), written directly as Office Open XML so the project needs no spreadsheet library. One
/// worksheet per table: a bold header row that stays frozen while scrolling, an AutoFilter on every column, real number
/// cells (money as "$#,##0.00", counts as "#,##0", dates as dates) and column widths fitted to the content. Text goes in
/// as inline strings, which Excel never evaluates as a formula.
/// </summary>
public class XlsxReportWriter : IReportWriter
{
    public ReportFormat Format => ReportFormat.Xlsx;
    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public string Extension => "xlsx";

    // Cell style indexes into styles.xml's cellXfs, below.
    private const int HeaderStyle = 1, MoneyStyle = 2, CountStyle = 3, DateStyle = 4;

    private static readonly DateOnly ExcelEpoch = new(1899, 12, 30);

    public byte[] Write(ReportDocument document)
    {
        var sheets = document.Tables.Select((t, i) => (Table: t, Name: SheetName(t.Name, i, document.Tables))).ToList();

        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "[Content_Types].xml", ContentTypes(sheets.Count));
            Add(zip, "_rels/.rels",
                Xml("""<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="docProps/core.xml"/></Relationships>"""));
            Add(zip, "docProps/core.xml", CoreProperties(document));
            Add(zip, "xl/workbook.xml", Workbook(sheets.Select(s => (s.Name, s.Table)).ToList()));
            Add(zip, "xl/_rels/workbook.xml.rels", WorkbookRels(sheets.Count));
            Add(zip, "xl/styles.xml", Styles());
            for (var i = 0; i < sheets.Count; i++)
                Add(zip, $"xl/worksheets/sheet{i + 1}.xml", Worksheet(sheets[i].Table));
        }
        return buffer.ToArray();
    }

    private static void Add(ZipArchive zip, string path, string content)
    {
        using var stream = zip.CreateEntry(path, CompressionLevel.Optimal).Open();
        var bytes = new UTF8Encoding(false).GetBytes(content);
        stream.Write(bytes);
    }

    private static string Xml(string body) => """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""" + "\n" + body;

    private static string ContentTypes(int sheetCount)
    {
        var xml = new StringBuilder("""<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/><Override PartName="/docProps/core.xml" ContentType="application/vnd.openxmlformats-package.core-properties+xml"/>""");
        for (var i = 1; i <= sheetCount; i++)
            xml.Append($"""<Override PartName="/xl/worksheets/sheet{i}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>""");
        return Xml(xml.Append("</Types>").ToString());
    }

    private static string CoreProperties(ReportDocument document)
    {
        var created = document.GeneratedAtUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        return Xml($"""<cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dcterms="http://purl.org/dc/terms/" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><dc:title>{Escape(document.Title)}</dc:title><dc:description>{Escape(document.Subtitle)}</dc:description><dcterms:created xsi:type="dcterms:W3CDTF">{created}</dcterms:created></cp:coreProperties>""");
    }

    private static string Workbook(IReadOnlyList<(string Name, ReportTable Table)> sheets)
    {
        var xml = new StringBuilder("""<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>""");
        for (var i = 0; i < sheets.Count; i++)
            xml.Append($"""<sheet name="{Escape(sheets[i].Name)}" sheetId="{i + 1}" r:id="rId{i + 1}"/>""");
        xml.Append("</sheets><definedNames>");
        // Excel keeps each sheet's AutoFilter range in this hidden name; without it some versions repair the file.
        for (var i = 0; i < sheets.Count; i++)
        {
            var quoted = "'" + sheets[i].Name.Replace("'", "''") + "'";
            xml.Append($"""<definedName name="_xlnm._FilterDatabase" localSheetId="{i}" hidden="1">{Escape(quoted)}!{FilterRange(sheets[i].Table, absolute: true)}</definedName>""");
        }
        return Xml(xml.Append("</definedNames></workbook>").ToString());
    }

    private static string WorkbookRels(int sheetCount)
    {
        var xml = new StringBuilder("""<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""");
        for (var i = 1; i <= sheetCount; i++)
            xml.Append($"""<Relationship Id="rId{i}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{i}.xml"/>""");
        xml.Append($"""<Relationship Id="rId{sheetCount + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>""");
        return Xml(xml.Append("</Relationships>").ToString());
    }

    /// <summary>cellXfs: 0 default, 1 header (bold on a light fill, bottom rule), 2 money, 3 count, 4 date.</summary>
    private static string Styles() => Xml("""
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
        <numFmts count="1"><numFmt numFmtId="164" formatCode="&quot;$&quot;#,##0.00"/></numFmts>
        <fonts count="2"><font><sz val="11"/><name val="Calibri"/><family val="2"/></font><font><b/><sz val="11"/><name val="Calibri"/><family val="2"/></font></fonts>
        <fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor indexed="22"/><bgColor indexed="64"/></patternFill></fill></fills>
        <borders count="2"><border><left/><right/><top/><bottom/><diagonal/></border><border><left/><right/><top/><bottom style="thin"><color indexed="64"/></bottom><diagonal/></border></borders>
        <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
        <cellXfs count="5">
        <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
        <xf numFmtId="0" fontId="1" fillId="2" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1"/>
        <xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
        <xf numFmtId="3" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
        <xf numFmtId="14" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
        </cellXfs>
        <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
        </styleSheet>
        """);

    private static string Worksheet(ReportTable table)
    {
        var xml = new StringBuilder("""<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetViews><sheetView workbookViewId="0"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews><cols>""");
        for (var c = 0; c < table.Headers.Count; c++)
        {
            var widest = table.Rows.Select(r => c < r.Count ? ReportCell.Display(r[c]).Length : 0).Prepend(table.Headers[c].Length).Max();
            var width = Math.Clamp(widest + 3, 10, 60);
            xml.Append($"""<col min="{c + 1}" max="{c + 1}" width="{width}" customWidth="1"/>""");
        }
        xml.Append("</cols><sheetData>");

        xml.Append("""<row r="1">""");
        for (var c = 0; c < table.Headers.Count; c++)
            xml.Append(TextCell(CellRef(c, 1), table.Headers[c], HeaderStyle));
        xml.Append("</row>");

        for (var r = 0; r < table.Rows.Count; r++)
        {
            var rowNumber = r + 2;
            xml.Append($"""<row r="{rowNumber}">""");
            var row = table.Rows[r];
            for (var c = 0; c < row.Count; c++)
            {
                var at = CellRef(c, rowNumber);
                xml.Append(row[c] switch
                {
                    null => "",
                    decimal money => $"""<c r="{at}" s="{MoneyStyle}"><v>{money.ToString(CultureInfo.InvariantCulture)}</v></c>""",
                    int number => $"""<c r="{at}" s="{CountStyle}"><v>{number.ToString(CultureInfo.InvariantCulture)}</v></c>""",
                    DateOnly date => $"""<c r="{at}" s="{DateStyle}"><v>{date.DayNumber - ExcelEpoch.DayNumber}</v></c>""",
                    var other => TextCell(at, other.ToString() ?? "", 0)
                });
            }
            xml.Append("</row>");
        }

        xml.Append($"""</sheetData><autoFilter ref="{FilterRange(table, absolute: false)}"/></worksheet>""");
        return Xml(xml.ToString());
    }

    private static string TextCell(string at, string text, int style) =>
        $"""<c r="{at}" t="inlineStr"{(style == 0 ? "" : $" s=\"{style}\"")}><is><t xml:space="preserve">{Escape(text)}</t></is></c>""";

    private static string FilterRange(ReportTable table, bool absolute)
    {
        var lastColumn = ColumnName(Math.Max(table.Headers.Count - 1, 0));
        var lastRow = table.Rows.Count + 1;
        return absolute ? $"$A$1:${lastColumn}${lastRow}" : $"A1:{lastColumn}{lastRow}";
    }

    private static string CellRef(int column, int row) => ColumnName(column) + row.ToString(CultureInfo.InvariantCulture);

    /// <summary>0 → A, 25 → Z, 26 → AA.</summary>
    private static string ColumnName(int index)
    {
        var name = "";
        for (index++; index > 0; index = (index - 1) / 26)
            name = (char)('A' + (index - 1) % 26) + name;
        return name;
    }

    /// <summary>A valid, unique worksheet name: at most 31 characters, none of []:*?/\ .</summary>
    private static string SheetName(string name, int index, IReadOnlyList<ReportTable> all)
    {
        var clean = new string(name.Where(ch => !"[]:*?/\\".Contains(ch)).ToArray()).Trim().Trim('\'');
        if (clean.Length == 0) clean = $"Sheet{index + 1}";
        if (clean.Length > 31) clean = clean[..31];
        var earlier = all.Take(index).Select((t, i) => SheetName(t.Name, i, all));
        return earlier.Contains(clean, StringComparer.OrdinalIgnoreCase) ? $"{clean[..Math.Min(clean.Length, 28)]} {index + 1}" : clean;
    }

    /// <summary>XML-escapes text and drops characters XML 1.0 cannot hold (control characters other than tab and newlines).</summary>
    private static string Escape(string text)
    {
        var xml = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '&': xml.Append("&amp;"); break;
                case '<': xml.Append("&lt;"); break;
                case '>': xml.Append("&gt;"); break;
                case '"': xml.Append("&quot;"); break;
                case '\t' or '\n' or '\r': xml.Append(ch); break;
                case < ' ': break;
                case '￾' or '￿': break;
                default: xml.Append(ch); break;
            }
        }
        return xml.ToString();
    }
}
