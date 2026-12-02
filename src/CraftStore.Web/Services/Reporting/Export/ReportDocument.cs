namespace CraftStore.Web.Services.Reporting.Export;

/// <summary>
/// A format-independent report (title, coverage line, tables), so the CSV, Excel and PDF writers show the same
/// numbers. Cells are typed by runtime value: <see cref="decimal"/> is money (no other decimals appear),
/// <see cref="int"/> a count, <see cref="DateOnly"/> a store date, <see cref="string"/> text, null empty.
/// </summary>
public record ReportDocument(string Title, string Subtitle, DateTime GeneratedAtUtc, IReadOnlyList<ReportTable> Tables);

public record ReportTable(string Name, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<object?>> Rows);

/// <summary>An export file format offered by the Reporting page.</summary>
public enum ReportFormat
{
    Csv,
    Xlsx,
    Pdf
}

public interface IReportWriter
{
    ReportFormat Format { get; }
    string ContentType { get; }
    string Extension { get; }
    byte[] Write(ReportDocument document);
}

/// <summary>The text each writer shows for a cell, so money and dates read the same in every format.</summary>
public static class ReportCell
{
    private static readonly System.Globalization.CultureInfo Us = System.Globalization.CultureInfo.GetCultureInfo("en-US");

    public static string Display(object? value) => value switch
    {
        null => "",
        decimal money => money.ToString("C2", Us),
        int number => number.ToString("N0", Us),
        DateOnly date => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString() ?? ""
    };

    public static bool IsNumeric(object? value) => value is decimal or int;
}
