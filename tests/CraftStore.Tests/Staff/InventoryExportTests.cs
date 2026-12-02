using System.IO.Compression;
using System.Net;
using System.Text;
using System.Xml.Linq;
using CraftStore.Web.Services.Reporting.Export;
using Microsoft.EntityFrameworkCore;

namespace CraftStore.Tests;

/// <summary>
/// The Inventory report export (CSV, Excel, PDF): the writers on a small known document, then the endpoint over HTTP
/// as a signed-in Manager.
/// </summary>
public class InventoryExportTests : IClassFixture<CraftStoreWebApplicationFactory>
{
    private readonly CraftStoreWebApplicationFactory _factory;

    public InventoryExportTests(CraftStoreWebApplicationFactory factory) => _factory = factory;

    private static readonly ReportDocument Sample = new(
        "Inventory Report",
        "All Categories · stock as of November 15, 2026",
        new DateTime(2026, 11, 15, 18, 0, 0, DateTimeKind.Utc),
        [
            new ReportTable("Summary", ["Measure", "Value"], [["Total stock value", 1234.5m], ["Units on hand", 1200]]),
            new ReportTable("All Products", ["Product", "Aisle", "Price", "Units", "Last sold"],
            [
                ["Acrylic Paint, \"Red\"", "Aisle 5", 4.99m, 12, new DateOnly(2026, 11, 1)],
                ["=HYPERLINK(\"http://example.com\")", "Aisle 6", 1m, 0, null],
                ["Résumé paper (A4)", "Aisle 7", 10m, 3, "Never"]
            ])
        ]);

    // ---- writers ----

    [Fact]
    public void Csv_QuotesFieldsWritesPlainNumbersAndNeutralizesFormulas()
    {
        var bytes = new CsvReportWriter().Write(Sample);

        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n");
        Assert.Contains("Total stock value,1234.50", lines);
        Assert.Contains("\"Acrylic Paint, \"\"Red\"\"\",Aisle 5,4.99,12,2026-11-01", lines);
        Assert.Contains("\"'=HYPERLINK(\"\"http://example.com\"\")\",Aisle 6,1.00,0,", lines);
        Assert.Contains("Résumé paper (A4),Aisle 7,10.00,3,Never", lines);
    }

    [Fact]
    public void Xlsx_HasOneSheetPerTableWithTypedCellsAndAFrozenFilteredHeader()
    {
        using var zip = new ZipArchive(new MemoryStream(new XlsxReportWriter().Write(Sample)));
        XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XDocument Part(string path) => XDocument.Load(zip.GetEntry(path)!.Open());

        var sheets = Part("xl/workbook.xml").Descendants(main + "sheet").Select(s => (string)s.Attribute("name")!).ToList();
        Assert.Equal(["Summary", "All Products"], sheets);

        var products = Part("xl/worksheets/sheet2.xml");
        Assert.Equal("frozen", (string?)products.Descendants(main + "pane").Single().Attribute("state"));
        Assert.Equal("A1:E4", (string?)products.Descendants(main + "autoFilter").Single().Attribute("ref"));

        var cells = products.Descendants(main + "c").ToDictionary(c => (string)c.Attribute("r")!);
        Assert.Equal("Product", cells["A1"].Value);
        Assert.Equal("4.99", cells["C2"].Element(main + "v")!.Value);          // money is a number, not text
        Assert.Equal("12", cells["D2"].Element(main + "v")!.Value);
        Assert.Equal("46327", cells["E2"].Element(main + "v")!.Value);         // 2026-11-01 as an Excel date serial
        Assert.Equal("inlineStr", (string?)cells["A3"].Attribute("t"));         // a formula-looking name stays text
        Assert.False(cells.ContainsKey("E3"));                                  // null is an empty cell
    }

    [Fact]
    public void Pdf_IsAWellFormedDocumentWithOnePagePerScreenful()
    {
        var bytes = new PdfReportWriter().Write(Sample);
        var text = Encoding.Latin1.GetString(bytes);

        Assert.StartsWith("%PDF-1.4", text);
        Assert.EndsWith("%%EOF\n", text);
        Assert.Contains("/Count 1", text);

        // The cross-reference table points at each object exactly.
        var startxref = long.Parse(text[(text.LastIndexOf("startxref\n", StringComparison.Ordinal) + 10)..].Split('\n')[0]);
        Assert.StartsWith("xref", text[(int)startxref..]);
        var offsets = text[(int)startxref..].Split('\n').Skip(3).TakeWhile(l => l.EndsWith(" n ")).Select(l => int.Parse(l[..10])).ToList();
        for (var i = 0; i < offsets.Count; i++)
            Assert.StartsWith($"{i + 1} 0 obj", text[offsets[i]..]);
    }

    [Fact]
    public void Pdf_RunsOntoMorePagesWhenATableIsLong()
    {
        var rows = Enumerable.Range(1, 120).Select(i => (IReadOnlyList<object?>)[$"Product {i}", i]).ToList();
        var long_ = new ReportDocument("Inventory Report", "Long", DateTime.UtcNow, [new ReportTable("All Products", ["Product", "Units"], rows)]);

        var text = Encoding.Latin1.GetString(new PdfReportWriter().Write(long_));

        Assert.Matches(@"/Count [3-9]", text);
    }

    // ---- endpoint ----

    private async Task<HttpClient> ManagerAsync()
    {
        var client = _factory.CreateBrowser();
        await client.LoginStaffAsync(StaffAuthTests.SeededManagerEmail, StaffAuthTests.SeededManagerPassword);
        return client;
    }

    [Theory]
    [InlineData("csv", "text/csv", ".csv")]
    [InlineData("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ".xlsx")]
    [InlineData("PDF", "application/pdf", ".pdf")]
    public async Task Export_DownloadsTheFileAsAnUncachedAttachment(string format, string contentType, string extension)
    {
        var response = await (await ManagerAsync()).GetAsync($"/api/admin/reports/inventory/export?format={format}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
        var disposition = response.Content.Headers.ContentDisposition!;
        Assert.Equal("attachment", disposition.DispositionType);
        Assert.StartsWith("inventory-report-all-", disposition.FileName?.Trim('"') ?? disposition.FileNameStar);
        Assert.EndsWith(extension, disposition.FileName?.Trim('"') ?? disposition.FileNameStar);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        Assert.NotEmpty(await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Export_ListsEveryProductAndHonorsTheCategory()
    {
        var client = await ManagerAsync();
        var (productCount, categoryId, categoryName, inCategory) = (0, 0, "", 0);
        await _factory.SeedAsync(async db =>
        {
            productCount = await db.Products.CountAsync();
            var category = await db.Categories.OrderBy(c => c.Id).FirstAsync();
            (categoryId, categoryName) = (category.Id, category.Name);
            inCategory = await db.Products.CountAsync(p => p.CategoryId == category.Id);
        });

        var all = await client.GetStringAsync("/api/admin/reports/inventory/export?format=csv");
        var one = await client.GetStringAsync($"/api/admin/reports/inventory/export?format=csv&categoryId={categoryId}");

        Assert.Equal(productCount, RowsOf(all, "All Products"));
        Assert.Equal(inCategory, RowsOf(one, "All Products"));
        Assert.Contains($"Category: {categoryName}", one);
    }

    /// <summary>How many data rows follow the named table's header in a CSV export.</summary>
    private static int RowsOf(string csv, string table)
    {
        var lines = csv.Split("\r\n");
        var start = Array.IndexOf(lines, table);
        return lines.Skip(start + 2).TakeWhile(l => l.Length > 0).Count();
    }

    [Theory]
    [InlineData("format=docx")]
    [InlineData("format=1")]
    [InlineData("format=csv&categoryId=0")]
    public async Task Export_InvalidRequestsAre400(string query)
    {
        var response = await (await ManagerAsync()).GetAsync($"/api/admin/reports/inventory/export?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Export_AnUnknownCategoryIs404()
    {
        var response = await (await ManagerAsync()).GetAsync("/api/admin/reports/inventory/export?format=csv&categoryId=999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
