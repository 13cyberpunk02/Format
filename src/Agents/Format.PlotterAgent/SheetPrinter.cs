using System.Drawing.Printing;
using System.Printing;
using System.Printing.Interop;
using System.Runtime.InteropServices;
using System.Xml;
using Microsoft.Extensions.Options;

namespace Format.PlotterAgent;

/// <summary>
/// Печать листа через драйвер Canon. Как класть лист на рулон, проверено на плоттере:
/// размер бумаги - ровно размер страницы PDF (ширина = вся высота рулона 914 мм, высота = сколько размотать),
/// печать по центру, без поворота на 90° и без «экономии бумаги» драйвера. Если лист уже рулона,
/// плоттер сам разворачивает его длинной стороной вдоль рулона и тратит лишнюю бумагу.
/// </summary>
public sealed class SheetPrinter(IOptions<AgentOptions> options, ILogger<SheetPrinter> logger)
{
    private const string PrintSchemaFramework = "http://schemas.microsoft.com/windows/2003/08/printing/printschemaframework";

    // GetDeviceCaps
    private const int LogPixelsX = 88, LogPixelsY = 90, PhysicalOffsetX = 112, PhysicalOffsetY = 113;

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr hdc, int index);

    /// <summary>
    /// Отправить PDF в очередь Windows. Возвращает, когда задание целиком передано спулеру,
    /// и номер задания в очереди (null - не удалось его найти).
    /// </summary>
    public int? Print(string pdfPath, string documentName, int copies, bool monochrome)
    {
        var printerName = options.Value.PrinterName;

        using var pdf = new PdfDocument(File.ReadAllBytes(pdfPath));
        var pages = Enumerable.Range(0, pdf.PageCount).Select(pdf.PageSize).ToList();
        if (pages.Count == 0)
            throw new InvalidDataException("В PDF нет страниц.");

        using var document = new PrintDocument();
        document.PrinterSettings.PrinterName = printerName;
        if (!document.PrinterSettings.IsValid)
            throw new InvalidOperationException($"Принтер «{printerName}» не найден в Windows.");

        document.DocumentName = documentName;
        document.PrintController = new StandardPrintController();

        ApplyDriverSettings(document, printerName, monochrome);

        document.PrinterSettings.Copies = (short)Math.Clamp(copies, 1, short.MaxValue);
        document.PrinterSettings.Collate = true;
        document.DefaultPageSettings.Color = !monochrome;
        SetPage(document.DefaultPageSettings, pages[0]);

        var index = 0;
        int? jobId = null;
        var rasterDpi = options.Value.RasterDpi;
        var limit = options.Value.VectorObjectLimit;

        // Тяжёлые страницы (SHX-текст из AutoCAD - десятки тысяч линий) - картинкой, остальные - векторами
        var objects = pages.Select((_, i) => rasterDpi > 0 ? pdf.CountObjects(i, limit) : 0).ToList();
        var raster = objects.Select(count => rasterDpi > 0 && count > limit).ToList();
        var before = WindowsQueue.JobIds(printerName);

        document.QueryPageSettings += (_, e) => SetPage(e.PageSettings, pages[index]);

        document.PrintPage += (_, e) =>
        {
            // Документ уже начат (StartDoc), значит задание есть в очереди: запоминаем его номер
            if (index == 0)
            {
                var found = WindowsQueue.FindNew(printerName, before);
                jobId = found?.Id;
                if (found is null)
                    logger.LogWarning("Задание «{Name}» не найдено в очереди Windows", documentName);
                else if (found.Value.Name != documentName)
                    logger.LogInformation("Задание {JobId} в очереди Windows называется «{Name}»", found.Value.Id, found.Value.Name);
            }

            var dc = e.Graphics!.GetHdc();
            try
            {
                var dpiX = GetDeviceCaps(dc, LogPixelsX);
                var dpiY = GetDeviceCaps(dc, LogPixelsY);

                // Начало координат контекста - край печатной зоны, а не бумаги: сдвигаем страницу на поле,
                // чтобы чертёж встал на лист 1:1, как в PDF
                var x = -GetDeviceCaps(dc, PhysicalOffsetX);
                var y = -GetDeviceCaps(dc, PhysicalOffsetY);
                var (widthMm, heightMm) = pages[index];

                var width = (int)Math.Round(widthMm / 25.4 * dpiX);
                var height = (int)Math.Round(heightMm / 25.4 * dpiY);

                if (raster[index])
                    pdf.RenderRaster(index, dc, x, y, width, height, widthMm, heightMm, rasterDpi);
                else
                    pdf.Render(index, dc, x, y, width, height);
            }
            finally
            {
                e.Graphics.ReleaseHdc(dc);
            }

            index++;
            e.HasMorePages = index < pages.Count;
        };

        logger.LogInformation("Печать «{Name}»: страниц {Pages}, первая {Width:0}x{Height:0} мм, копий {Copies}, {Color}, {Mode}",
            documentName, pages.Count, pages[0].WidthMm, pages[0].HeightMm, copies, monochrome ? "ч/б" : "цвет",
            raster[0] ? $"картинкой {rasterDpi} dpi (объектов больше {limit})" : $"векторами (объектов {objects[0]})");

        document.Print();
        return jobId;
    }

    private static void SetPage(PageSettings settings, (double WidthMm, double HeightMm) page)
    {
        settings.PaperSize = new PaperSize("Format", Hundredths(page.WidthMm), Hundredths(page.HeightMm));
        settings.Landscape = false;
        settings.Margins = new Margins(0, 0, 0, 0);
    }

    private static int Hundredths(double mm) => (int)Math.Round(mm / 25.4 * 100);

    /// <summary>
    /// Настройки драйвера, которых нет в обычных настройках печати .NET: ширина рулона, поворот, центрирование,
    /// цвет. Берём настройки принтера по умолчанию, меняем нужные и передаём драйверу как DEVMODE.
    /// </summary>
    private void ApplyDriverSettings(PrintDocument document, string printerName, bool monochrome)
    {
        using var server = new LocalPrintServer();
        using var queue = server.GetPrintQueue(printerName);

        var xml = new XmlDocument();
        xml.Load(queue.DefaultPrintTicket.GetXmlStream());

        var vendor = xml.DocumentElement!.GetNamespaceOfPrefix("ns0000");
        var color = monochrome ? "Monochrome" : "Color";

        SetFeature(xml, "ns0000", vendor, "JobRollWidth", "ns0000", vendor, options.Value.RollWidth);
        SetFeature(xml, "ns0000", vendor, "JobRotate90", "ns0000", vendor, "OFF");
        SetFeature(xml, "ns0000", vendor, "JobConservePaper", "ns0000", vendor, "OFF");
        SetFeature(xml, "ns0000", vendor, "JobPrintCentered", "ns0000", vendor, "ON");
        SetFeature(xml, "psk", xml.DocumentElement.GetNamespaceOfPrefix("psk"), "PageOutputColor", "psk",
            xml.DocumentElement.GetNamespaceOfPrefix("psk"), color);
        SetFeature(xml, "ns0000", vendor, "PageOutputColorDetail", "ns0000", vendor, color);

        using var stream = new MemoryStream();
        xml.Save(stream);
        stream.Position = 0;

        var ticket = new PrintTicket(stream);
        using var converter = new PrintTicketConverter(printerName, PrintTicketConverter.MaxPrintSchemaVersion);
        var devmode = converter.ConvertPrintTicketToDevMode(ticket, BaseDevModeType.PrinterDefault);

        var handle = Marshal.AllocHGlobal(devmode.Length);
        try
        {
            Marshal.Copy(devmode, 0, handle, devmode.Length);
            document.PrinterSettings.SetHdevmode(handle);
            document.DefaultPageSettings.SetHdevmode(handle);
        }
        finally
        {
            Marshal.FreeHGlobal(handle);
        }
    }

    /// <summary>Выбрать вариант настройки. Если в настройках принтера её нет - добавить.</summary>
    private void SetFeature(
        XmlDocument xml, string featurePrefix, string featureNamespace, string feature,
        string optionPrefix, string optionNamespace, string option)
    {
        if (string.IsNullOrEmpty(featureNamespace) || string.IsNullOrEmpty(optionNamespace))
        {
            logger.LogWarning("В настройках драйвера нет пространства имён для {Feature}, пропускаем", feature);
            return;
        }

        var root = xml.DocumentElement!;
        var featureName = $"{featurePrefix}:{feature}";
        var optionName = $"{optionPrefix}:{option}";

        var element = root.ChildNodes.OfType<XmlElement>()
            .FirstOrDefault(e => e.LocalName == "Feature" && e.GetAttribute("name") == featureName);

        if (element is null)
        {
            element = xml.CreateElement("psf", "Feature", PrintSchemaFramework);
            element.SetAttribute("name", featureName);
            root.AppendChild(element);
        }

        // Старый вариант убираем целиком, вместе с его свойствами (у ширины рулона это сама ширина)
        foreach (var old in element.ChildNodes.OfType<XmlElement>().Where(e => e.LocalName == "Option").ToList())
            element.RemoveChild(old);

        var optionElement = xml.CreateElement("psf", "Option", PrintSchemaFramework);
        optionElement.SetAttribute("name", optionName);
        element.AppendChild(optionElement);
    }
}
