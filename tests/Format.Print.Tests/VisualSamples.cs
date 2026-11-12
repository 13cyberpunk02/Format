using Format.Layout;
using Format.Print.Api.Composition;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using Xunit.Abstractions;

namespace Format.Print.Tests;

/// <summary>
/// Не автоматические проверки, а генерация листов, которые нужно открыть и посмотреть.
/// Запуск: dotnet test --filter "FullyQualifiedName~VisualSamples" --logger "console;verbosity=detailed"
/// </summary>
public class VisualSamples(ITestOutputHelper output)
{
    private readonly LayoutPlanner _planner = new(new PlotterSettings());
    private readonly SheetComposer _composer = new();

    [Fact]
    public void Synthetic_drawings()
    {
        var dir = Path.Combine(Path.GetTempPath(), "format-samples");
        Directory.CreateDirectory(dir);

        var a1 = Guid.NewGuid();
        var a2 = Guid.NewGuid();
        var a2Rotated = Guid.NewGuid();
        var a3x4 = Guid.NewGuid();

        var files = new Dictionary<Guid, string>
        {
            [a1] = TestPdf.Create(dir, "src-A1.pdf", 841, 594),
            [a2] = TestPdf.Create(dir, "src-A2.pdf", 594, 420),
            [a2Rotated] = TestPdf.Create(dir, "src-A2-rotate90.pdf", 420, 594, rotate: 90),
            [a3x4] = TestPdf.Create(dir, "src-A3x4.pdf", 420, 1189),
        };

        var plan = _planner.Plan(
        [
            new(a1, FormatCatalog.Get("A1"), 1), // одиночный, повёрнут
            new(a2, FormatCatalog.Get("A2"), 2), // пара дублей
            new(a2Rotated, FormatCatalog.Get("A2"), 1), // /Rotate=90, уйдёт в nesting
            new(a3x4, FormatCatalog.Get("A3x4"), 1), // nesting с A2
        ]);

        ComposeAll(plan, files, dir);
    }

    /// <summary>
    /// Калибровочный лист 914 × 300 мм для проверки плоттера:
    /// линейки и полосы у переднего и заднего края, линии разной толщины, окружности.
    /// </summary>
    [Fact]
    public void Calibration_sheet()
    {
        var dir = Path.Combine(Path.GetTempPath(), "format-samples");
        Directory.CreateDirectory(dir);

        const double width = 914;
        const double length = 210;
        static double Mm(double millimeters) => XUnit.FromMillimeter(millimeters).Point;

        using var document = new PdfDocument();
        var page = document.AddPage();
        page.Width = XUnit.FromMillimeter(width);
        page.Height = XUnit.FromMillimeter(length);

        using (var gfx = XGraphics.FromPdfPage(page))
        {
            var rulerPen = new XPen(XColors.Black, Mm(0.25));

            foreach (var x in new[] { 100.0, 450.0, 800.0 })
            {
                for (var mm = 0; mm <= 30; mm++)
                {
                    var tick = mm % 10 == 0 ? 30 : mm % 5 == 0 ? 20 : 10;
                    gfx.DrawLine(rulerPen, Mm(x), Mm(mm), Mm(x + tick), Mm(mm));
                    gfx.DrawLine(rulerPen, Mm(x), Mm(length - mm), Mm(x + tick), Mm(length - mm));
                }
            }

            gfx.DrawRectangle(XBrushes.Black, 0, 0, Mm(width), Mm(1));
            gfx.DrawRectangle(XBrushes.Black, 0, Mm(length - 1), Mm(width), Mm(1));

            var widths = new[] { 0.05, 0.08, 0.1, 0.13, 0.18, 0.25, 0.35, 0.5 };
            for (var i = 0; i < widths.Length; i++)
            {
                var linePen = new XPen(XColors.Black, Mm(widths[i]));

                gfx.DrawLine(linePen, Mm(250), Mm(55 + i * 10), Mm(450), Mm(55 + i * 10));

                gfx.DrawLine(linePen, Mm(480 + i * 20), Mm(50), Mm(495 + i * 20), Mm(125));
            }

            gfx.DrawEllipse(new XPen(XColors.Black, Mm(0.05)), Mm(670), Mm(55), Mm(70), Mm(70));
            gfx.DrawEllipse(new XPen(XColors.Black, Mm(0.13)), Mm(760), Mm(55), Mm(70), Mm(70));
            
            var hairColors = new[]
            {
                XColors.Black,
                XColor.FromArgb(255, 220, 0),
                XColor.FromArgb(0, 180, 255),
                XColor.FromArgb(170, 170, 170),
                XColor.FromArgb(220, 0, 0),
                XColor.FromArgb(0, 160, 0),
                XColor.FromArgb(0, 0, 220),
                XColor.FromArgb(200, 0, 200),
            };

            for (var i = 0; i < hairColors.Length; i++)
            {
                var y = 45 + i * 15;

                var thinPen = new XPen(hairColors[i], Mm(0.025));
                gfx.DrawLine(thinPen, Mm(40), Mm(y), Mm(110), Mm(y));
                gfx.DrawLine(thinPen, Mm(112), Mm(y - 5), Mm(120), Mm(y + 5));

                var hairPen = new XPen(hairColors[i], 0);
                gfx.DrawLine(hairPen, Mm(130), Mm(y), Mm(200), Mm(y));
                gfx.DrawLine(hairPen, Mm(202), Mm(y - 5), Mm(210), Mm(y + 5));
            }
        }

        var path = Path.Combine(dir, "calibration-914x210.pdf");
        document.Save(path);
        output.WriteLine($"Калибровочный лист: {path}");
    }

    [Fact]
    public void Real_drawings()
    {
        var dir = Path.Combine(Path.GetTempPath(), "format-real");
        if (!Directory.Exists(dir))
        {
            output.WriteLine($"Положите реальные PDF в {dir} и запустите снова.");
            return;
        }

        var files = new Dictionary<Guid, string>();
        var items = new List<PrintItem>();

        foreach (var path in Directory.GetFiles(dir, "*.pdf").Where(p => !Path.GetFileName(p).StartsWith("sheet-")))
        {
            using var doc = PdfReader.Open(path, PdfDocumentOpenMode.Import);
            var page = doc.Pages[0];
            var format = FormatCatalog.DetectFromPoints(page.Width.Point, page.Height.Point);

            output.WriteLine(
                $"{Path.GetFileName(path)}: страниц {doc.PageCount}, " +
                $"{page.Width.Millimeter:0.0}×{page.Height.Millimeter:0.0} мм, " +
                $"/Rotate={page.Rotate}, формат {format?.Name ?? "НЕ РАСПОЗНАН"}");

            if (format is null || format.IsOffice || format.Name == "A0x2")
                continue;

            var id = Guid.NewGuid();
            files[id] = path;
            items.Add(new PrintItem(id, format, 2)); // по 2 копии, чтобы увидеть и пары
        }

        ComposeAll(_planner.Plan(items), files, dir);
    }

    private void ComposeAll(PrintPlan plan, IReadOnlyDictionary<Guid, string> files, string dir)
    {
        var n = 0;
        foreach (var sheet in plan.Sheets)
        {
            var path = Path.Combine(dir, $"sheet-{++n:00}-{sheet.Kind}-{sheet.Length:0}mm.pdf");
            using var stream = File.Create(path);
            _composer.Compose(sheet, files, stream);
            output.WriteLine($"Создан {path}");
        }

        output.WriteLine($"Всего листов: {plan.Sheets.Count}, расход рулона: {plan.TotalRollLength:0} мм");
    }
}