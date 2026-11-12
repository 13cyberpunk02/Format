using Format.Layout;
using Format.Print.Api.Composition;
using Format.Print.Api.Data;
using Format.Print.Api.Printing;
using PdfSharp.Pdf.IO;

namespace Format.Print.Tests;

public class OfficeBatchTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("format-office-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static OfficeJob Page(string format, int copies = 1) =>
        new(Guid.NewGuid(), FormatCatalog.Get(format), copies);

    [Fact]
    public void Pages_of_one_format_become_one_document_in_original_order()
    {
        var pages = Enumerable.Range(0, 16).Select(_ => Page("A4")).ToList();

        var batch = Assert.Single(OfficeBatch.Group(pages));

        Assert.Equal(pages.Select(p => p.DrawingId), batch.Pages.Select(p => p.DrawingId));
        Assert.Equal("A4", batch.Format.Name);
        Assert.Equal(1, batch.Copies);
    }

    [Fact]
    public void Format_change_starts_new_document_and_keeps_order()
    {
        var pages = new[] { Page("A4"), Page("A4"), Page("A3"), Page("A4") };

        var batches = OfficeBatch.Group(pages);

        // Не «все A4, потом A3»: порядок листов важнее, чем число заданий
        Assert.Equal(["A4", "A3", "A4"], batches.Select(b => b.Format.Name));
        Assert.Equal([2, 1, 1], batches.Select(b => b.Pages.Count));
    }

    [Fact]
    public void Different_copies_are_not_mixed_in_one_document()
    {
        var batches = OfficeBatch.Group([Page("A4", 2), Page("A4", 2), Page("A4", 5)]);

        Assert.Equal([2, 5], batches.Select(b => b.Copies));
        Assert.Equal([2, 1], batches.Select(b => b.Pages.Count));
    }

    [Fact]
    public void Single_page_keeps_old_style_key()
    {
        var page = Page("A4");

        Assert.Equal($"office:{page.DrawingId}", Assert.Single(OfficeBatch.Group([page])).Key);
    }

    [Fact]
    public void Document_key_depends_on_pages_and_their_order()
    {
        var a = Page("A4");
        var b = Page("A4");

        var forward = Assert.Single(OfficeBatch.Group([a, b])).Key;
        var same = Assert.Single(OfficeBatch.Group([a, b])).Key;
        var reversed = Assert.Single(OfficeBatch.Group([b, a])).Key;

        Assert.Equal(forward, same);
        Assert.NotEqual(forward, reversed);
        Assert.True(forward.Length <= 500);
    }

    [Fact]
    public void Key_stays_short_for_large_document()
    {
        var batch = Assert.Single(OfficeBatch.Group(Enumerable.Range(0, 500).Select(_ => Page("A4"))));

        Assert.True(batch.Key.Length <= 100, batch.Key);
    }

    [Fact]
    public void Pages_already_printed_one_by_one_are_skipped_on_retry()
    {
        var pages = new[] { Page("A4"), Page("A4"), Page("A4") };
        var printed = new HashSet<string> { OfficeBatch.PageKey(pages[1].DrawingId) };

        var batch = Assert.Single(OfficeBatch.Group(pages, printed));

        Assert.Equal([pages[0].DrawingId, pages[2].DrawingId], batch.Pages.Select(p => p.DrawingId));
    }

    [Fact]
    public void Nothing_to_print_gives_no_documents()
    {
        Assert.Empty(OfficeBatch.Group([]));
    }

    [Theory]
    [InlineData(new[] { 1, 2, 3, 4 }, "1-4")]
    [InlineData(new[] { 1, 2, 3, 7, 9, 10 }, "1-3, 7, 9-10")]
    [InlineData(new[] { 5 }, "5")]
    [InlineData(new[] { 3, 1, 2 }, "3, 1-2")]
    public void Page_ranges_are_compact_and_keep_order(int[] pages, string expected)
    {
        Assert.Equal(expected, OrderProcessor.PageRanges(pages));
    }

    [Fact]
    public void Description_names_file_and_page_range()
    {
        var pages = Enumerable.Range(1, 16).Select(_ => Page("A4")).ToList();
        var items = pages
            .Select((p, i) => new PrintOrderItem { DrawingId = p.DrawingId, FileName = "Проект.pdf", PageNumber = i + 1, Format = "A4" })
            .ToDictionary(i => i.DrawingId);

        var description = OrderProcessor.DescribeOffice(Assert.Single(OfficeBatch.Group(pages)), items);

        Assert.Equal("Проект.pdf, листы 1-16 (A4)", description);
    }

    [Fact]
    public void Description_of_pages_from_several_files_counts_them()
    {
        var pages = new[] { Page("A4"), Page("A4"), Page("A4") };
        var names = new[] { "Один.pdf", "Один.pdf", "Другой.pdf" };
        var items = pages
            .Select((p, i) => new PrintOrderItem { DrawingId = p.DrawingId, FileName = names[i], PageNumber = 1, Format = "A4" })
            .ToDictionary(i => i.DrawingId);

        var description = OrderProcessor.DescribeOffice(Assert.Single(OfficeBatch.Group(pages)), items);

        Assert.Equal("3 листов из 2 файлов (A4)", description);
    }

    [Fact]
    public void Merged_document_has_pages_in_given_order()
    {
        // Листы разной ширины - чтобы по размеру страницы было видно, какой где оказался
        var widths = new[] { 210, 205, 200, 195, 190 };
        var files = widths.Select((w, i) => TestPdf.Create(_directory, $"page-{i}.pdf", w, 297)).ToList();

        using var output = new MemoryStream();
        new DocumentMerger().Merge(files, output);
        output.Position = 0;

        using var merged = PdfReader.Open(output, PdfDocumentOpenMode.Import);

        Assert.Equal(widths.Length, merged.PageCount);
        Assert.Equal(widths, merged.Pages.Cast<PdfSharp.Pdf.PdfPage>().Select(p => (int)Math.Round(p.Width.Millimeter)));
    }
}
