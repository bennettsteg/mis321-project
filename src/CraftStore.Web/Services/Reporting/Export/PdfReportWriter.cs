using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace CraftStore.Web.Services.Reporting.Export;

/// <summary>
/// A printable PDF, written directly (PDF 1.4, the built-in Helvetica fonts) so the project needs no PDF library.
/// US Letter, landscape so wide tables fit: the title and filter line, then each table under its name with a shaded
/// header row that repeats on every page it runs onto. Numbers are right-aligned; text too long for its column is cut
/// with "...". Every page carries "Page n of N" and the time the report was generated.
///
/// Grayscale only: DESIGN.md's tokens are CSS variables a PDF cannot read, and a report meant for printing reads best
/// in black and gray.
/// </summary>
public class PdfReportWriter : IReportWriter
{
    public ReportFormat Format => ReportFormat.Pdf;
    public string ContentType => "application/pdf";
    public string Extension => "pdf";

    public byte[] Write(ReportDocument document) => new Renderer().Render(document);

    /// <summary>One export's pages and pen position; a new one per call, so the writer itself holds no state.</summary>
    private sealed class Renderer
    {
        private const float PageWidth = 792, PageHeight = 612, Margin = 40;
        private const float TitleSize = 18, SubtitleSize = 10, TableTitleSize = 12, CellSize = 9, FooterSize = 8;
        private const float RowHeight = 15, CellPadding = 4;
        private const float ContentWidth = PageWidth - 2 * Margin;
        private const float Bottom = Margin + 20;   // room for the footer

        private sealed class Page
        {
            public readonly StringBuilder Content = new();
        }

        private readonly List<Page> _pages = [];
        private float _y;

        private Page Current => _pages[^1];

        public byte[] Render(ReportDocument document)
        {
            _pages.Clear();
            NewPage();

            Text(Margin, _y - TitleSize, document.Title, TitleSize, bold: true);
            _y -= TitleSize + 8;
            Text(Margin, _y - SubtitleSize, document.Subtitle, SubtitleSize, bold: false, gray: 0.35f);
            _y -= SubtitleSize + 14;

            foreach (var table in document.Tables) WriteTable(table);

            var generated = $"Generated {document.GeneratedAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC";
            for (var i = 0; i < _pages.Count; i++)
            {
                var page = _pages[i].Content;
                AppendText(page, Margin, Margin, Fit(document.Title + " · " + generated, FooterSize, false, ContentWidth * 0.75f), FooterSize, false, 0.45f);
                var number = $"Page {i + 1} of {_pages.Count}";
                AppendText(page, PageWidth - Margin - Width(number, FooterSize, false), Margin, number, FooterSize, false, 0.45f);
            }

            return Assemble();
        }

        private void NewPage()
        {
            _pages.Add(new Page());
            _y = PageHeight - Margin;
        }

        private void WriteTable(ReportTable table)
        {
            var widths = ColumnWidths(table);
            var numeric = Enumerable.Range(0, table.Headers.Count)
                .Select(c => table.Rows.Count > 0 && table.Rows.All(r => c >= r.Count || r[c] is null || ReportCell.IsNumeric(r[c])) && table.Rows.Any(r => c < r.Count && ReportCell.IsNumeric(r[c])))
                .ToArray();

            // Keep the table's name with its header and at least one row.
            if (_y - (TableTitleSize + 8 + RowHeight * 2) < Bottom) NewPage();
            Text(Margin, _y - TableTitleSize, table.Name, TableTitleSize, bold: true);
            _y -= TableTitleSize + 8;
            HeaderRow(table, widths, numeric);

            if (table.Rows.Count == 0)
            {
                Text(Margin + CellPadding, _y - RowHeight + 4.5f, "None.", CellSize, bold: false, gray: 0.35f);
                _y -= RowHeight;
            }

            foreach (var row in table.Rows)
            {
                if (_y - RowHeight < Bottom)
                {
                    NewPage();
                    HeaderRow(table, widths, numeric);
                }
                var x = Margin;
                for (var c = 0; c < widths.Length; c++)
                {
                    var text = Fit(ReportCell.Display(c < row.Count ? row[c] : null), CellSize, false, widths[c] - 2 * CellPadding);
                    var left = numeric[c] ? x + widths[c] - CellPadding - Width(text, CellSize, false) : x + CellPadding;
                    Text(left, _y - RowHeight + 4.5f, text, CellSize, bold: false);
                    x += widths[c];
                }
                _y -= RowHeight;
                Rule(_y, 0.85f);
            }
            _y -= 18;
        }

        private void HeaderRow(ReportTable table, float[] widths, bool[] numeric)
        {
            Current.Content.Append(CultureInfo.InvariantCulture, $"0.92 g {N(Margin)} {N(_y - RowHeight)} {N(ContentWidth)} {N(RowHeight)} re f 0 g\n");
            var x = Margin;
            for (var c = 0; c < widths.Length; c++)
            {
                var text = Fit(table.Headers[c], CellSize, true, widths[c] - 2 * CellPadding);
                var left = numeric[c] ? x + widths[c] - CellPadding - Width(text, CellSize, true) : x + CellPadding;
                Text(left, _y - RowHeight + 4.5f, text, CellSize, bold: true);
                x += widths[c];
            }
            _y -= RowHeight;
            Rule(_y, 0.55f);
        }

        /// <summary>Each column as wide as its widest cell, then all scaled to fill (or fit) the page width.</summary>
        private static float[] ColumnWidths(ReportTable table)
        {
            var natural = Enumerable.Range(0, table.Headers.Count).Select(c =>
            {
                var widest = table.Rows.Select(r => c < r.Count ? Width(ReportCell.Display(r[c]), CellSize, false) : 0)
                    .Prepend(Width(table.Headers[c], CellSize, true)).Max();
                return Math.Min(widest + 2 * CellPadding, ContentWidth * 0.45f);
            }).ToArray();
            var total = natural.Sum();
            if (total <= 0) return natural;
            return natural.Select(w => w * ContentWidth / total).ToArray();
        }

        private void Text(float x, float y, string text, float size, bool bold, float gray = 0) =>
            AppendText(Current.Content, x, y, text, size, bold, gray);

        private static void AppendText(StringBuilder page, float x, float y, string text, float size, bool bold, float gray)
        {
            if (text.Length == 0) return;
            page.Append(CultureInfo.InvariantCulture,
                $"BT {N(gray)} g /{(bold ? "F2" : "F1")} {N(size)} Tf {N(x)} {N(y)} Td ({EscapeText(text)}) Tj ET 0 g\n");
        }

        private void Rule(float y, float gray) =>
            Current.Content.Append(CultureInfo.InvariantCulture, $"{N(gray)} G 0.5 w {N(Margin)} {N(y)} m {N(Margin + ContentWidth)} {N(y)} l S 0 G\n");

        /// <summary>The text, cut with "..." if it is wider than <paramref name="max"/> points.</summary>
        private static string Fit(string text, float size, bool bold, float max)
        {
            if (Width(text, size, bold) <= max) return text;
            const string more = "...";
            var room = max - Width(more, size, bold);
            var end = text.Length;
            while (end > 0 && Width(text[..end], size, bold) > room) end--;
            return end == 0 ? "" : text[..end].TrimEnd() + more;
        }

        /// <summary>Helvetica advance widths (per 1000 em) for ASCII 32-126; Helvetica-Bold is close enough at +5%.</summary>
        private static readonly int[] HelveticaWidths =
        [
            278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
            556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
            1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
            667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
            333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
            556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584
        ];

        private static float Width(string text, float size, bool bold)
        {
            var units = 0;
            foreach (var ch in text)
                units += ch is >= ' ' and <= '~' ? HelveticaWidths[ch - ' '] : 556;
            return units * size / 1000f * (bold ? 1.05f : 1f);
        }

        /// <summary>
        /// A PDF string literal in WinAnsiEncoding: escapes \ ( ), maps the common typographic characters to their WinAnsi
        /// bytes and replaces anything else outside Latin-1 with "?".
        /// </summary>
        private static string EscapeText(string text)
        {
            var pdf = new StringBuilder(text.Length);
            foreach (var ch in text)
            {
                var mapped = ch switch
                {
                    '–' => '\x96', '—' => '\x97', '‘' => '\x91', '’' => '\x92',
                    '“' => '\x93', '”' => '\x94', '•' => '\x95', '…' => '\x85', '·' => '\xB7',
                    < ' ' => ' ',
                    > '\xFF' => '?',
                    _ => ch
                };
                if (mapped is '\\' or '(' or ')') pdf.Append('\\');
                pdf.Append(mapped);
            }
            return pdf.ToString();
        }

        private static string N(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>Writes the objects and cross-reference table. Each page's content stream is Flate-compressed.</summary>
        private byte[] Assemble()
        {
            var latin1 = Encoding.Latin1;
            using var pdf = new MemoryStream();
            var offsets = new List<long>();

            void Raw(string s) { var b = latin1.GetBytes(s); pdf.Write(b); }
            void BeginObject(int id) { while (offsets.Count < id) offsets.Add(0); offsets[id - 1] = pdf.Position; Raw($"{id} 0 obj\n"); }

            Raw("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");

            // 1 catalog, 2 page tree, 3 Helvetica, 4 Helvetica-Bold, then a page and its content stream per page.
            var pageIds = Enumerable.Range(0, _pages.Count).Select(i => 5 + i * 2).ToList();

            BeginObject(1); Raw("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            BeginObject(2); Raw($"<< /Type /Pages /Kids [{string.Join(' ', pageIds.Select(id => $"{id} 0 R"))}] /Count {_pages.Count} >>\nendobj\n");
            BeginObject(3); Raw("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n");
            BeginObject(4); Raw("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n");

            for (var i = 0; i < _pages.Count; i++)
            {
                var pageId = pageIds[i];
                BeginObject(pageId);
                Raw($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(PageWidth)} {N(PageHeight)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {pageId + 1} 0 R >>\nendobj\n");

                byte[] compressed;
                using (var packed = new MemoryStream())
                {
                    using (var z = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
                        z.Write(latin1.GetBytes(_pages[i].Content.ToString()));
                    compressed = packed.ToArray();
                }
                BeginObject(pageId + 1);
                Raw($"<< /Length {compressed.Length} /Filter /FlateDecode >>\nstream\n");
                pdf.Write(compressed);
                Raw("\nendstream\nendobj\n");
            }

            var xref = pdf.Position;
            var xrefTable = new StringBuilder($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
            foreach (var offset in offsets) xrefTable.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
            Raw(xrefTable.ToString());
            Raw($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
            return pdf.ToArray();
        }
    }
}
