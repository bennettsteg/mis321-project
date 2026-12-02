using System.Globalization;
using System.Text;

namespace CraftStore.Web.Services.Reporting.Export;

/// <summary>
/// CSV for spreadsheets and other tools: every table in turn, each under a line naming it and separated by a blank
/// line. Numbers are written plain (no currency sign or thousands separator) so they stay numbers when opened. UTF-8
/// with a byte-order mark, so Excel reads non-ASCII Product names correctly.
/// </summary>
public class CsvReportWriter : IReportWriter
{
    public ReportFormat Format => ReportFormat.Csv;
    public string ContentType => "text/csv";
    public string Extension => "csv";

    public byte[] Write(ReportDocument document)
    {
        var csv = new StringBuilder();
        Line(csv, [document.Title]);
        Line(csv, [document.Subtitle]);

        foreach (var table in document.Tables)
        {
            csv.Append("\r\n");
            Line(csv, [table.Name]);
            Line(csv, table.Headers.Cast<object?>().ToList());
            foreach (var row in table.Rows) Line(csv, row);
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static void Line(StringBuilder csv, IReadOnlyList<object?> cells)
    {
        csv.AppendJoin(',', cells.Select(Field));
        csv.Append("\r\n");
    }

    private static string Field(object? value)
    {
        var text = value switch
        {
            null => "",
            decimal money => money.ToString("0.00", CultureInfo.InvariantCulture),
            int number => number.ToString(CultureInfo.InvariantCulture),
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => Neutralize(value.ToString() ?? "")
        };
        return text.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }

    /// <summary>
    /// Text that a spreadsheet would run as a formula (it starts with =, +, -, @ or a control character) gets a leading
    /// apostrophe, so a Product name typed by staff can never become a formula in someone's spreadsheet.
    /// </summary>
    private static string Neutralize(string text) =>
        text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + text : text;
}
