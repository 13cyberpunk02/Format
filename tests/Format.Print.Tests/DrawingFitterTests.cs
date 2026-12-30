using Format.Print.Api.Composition;
using PdfSharp.Pdf.IO;

namespace Format.Print.Tests;

public class DrawingFitterTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("format-fitter-").FullName;
    private readonly DrawingFitter _fitter = new();

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private (double WidthMm, double HeightMm, int Rotate) Fit(string source, double widthMm, double heightMm)
    {
        using var stream = new MemoryStream();
        _fitter.Fit(source, widthMm, heightMm, stream);

        stream.Position = 0;
        using var result = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        var page = Assert.Single(result.Pages.Cast<PdfSharp.Pdf.PdfPage>());

        return (page.Width.Millimeter, page.Height.Millimeter, page.Elements.GetInteger("/Rotate"));
    }

    [Fact]
    public void A1_fitted_into_A3_gives_A3_page()
    {
        var (width, height, rotate) = Fit(TestPdf.Create(_dir, "a1.pdf", 841, 594), 420, 297);

        Assert.Equal(420, width, tolerance: 0.1);
        Assert.Equal(297, height, tolerance: 0.1);
        Assert.Equal(0, rotate);
    }

    [Fact]
    public void Rotate_attribute_is_applied_and_removed()
    {
        // Хранится книжным 594×841 с /Rotate 90 - в просмотрщике альбомный
        var (width, height, rotate) = Fit(TestPdf.Create(_dir, "a1-rot.pdf", 594, 841, rotate: 90), 420, 297);

        Assert.Equal(420, width, tolerance: 0.1);
        Assert.Equal(297, height, tolerance: 0.1);
        Assert.Equal(0, rotate);
    }

    [Fact]
    public void Scan_is_fitted_into_exact_format()
    {
        var (width, height, _) = Fit(TestPdf.Create(_dir, "scan.pdf", 620, 880), 594, 841);

        Assert.Equal(594, width, tolerance: 0.1);
        Assert.Equal(841, height, tolerance: 0.1);
    }

    [Fact]
    public void Old_drawing_with_swapped_sides_still_fills_the_print_size()
    {
        // Альбомная полоса 1184×297, хранится как 297×1184 с /Rotate 90. До исправления замера /Rotate такой
        // чертёж записан книжным, и вызывающий просит книжную страницу 297×1261 - а нужна альбомная 1261×297
        var (width, height, _) = Fit(TestPdf.Create(_dir, "strip-rot.pdf", 297, 1184, rotate: 90), 297, 1261);

        Assert.Equal(1261, width, tolerance: 0.1);
        Assert.Equal(297, height, tolerance: 0.1);
    }
}
