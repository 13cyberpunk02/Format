using System.Runtime.InteropServices;

namespace Format.PlotterAgent;

/// <summary>
/// Минимум из PDFium (pdfium.dll из пакета bblanchon.PDFium.Win32): открыть PDF и нарисовать страницу
/// в контекст принтера: векторами или картинкой (растр полосами, см. <see cref="PdfDocument.RenderRaster"/>).
/// PDFium не потокобезопасен - служба печатает по одному листу.
/// </summary>
internal static partial class Pdfium
{
    private const string Library = "pdfium";

    public const int FlagAnnotations = 0x01;
    public const int FlagPrinting = 0x800;

    private static readonly Lock InitLock = new();
    private static bool _initialized;

    public static void EnsureInitialized()
    {
        lock (InitLock)
        {
            if (_initialized)
                return;

            FPDF_InitLibrary();
            _initialized = true;
        }
    }

    [LibraryImport(Library)]
    private static partial void FPDF_InitLibrary();

    [LibraryImport(Library)]
    public static partial IntPtr FPDF_LoadMemDocument(IntPtr data, int size, IntPtr password);

    [LibraryImport(Library)]
    public static partial void FPDF_CloseDocument(IntPtr document);

    [LibraryImport(Library)]
    public static partial int FPDF_GetPageCount(IntPtr document);

    [LibraryImport(Library)]
    public static partial IntPtr FPDF_LoadPage(IntPtr document, int index);

    [LibraryImport(Library)]
    public static partial void FPDF_ClosePage(IntPtr page);

    [LibraryImport(Library)]
    public static partial float FPDF_GetPageWidthF(IntPtr page);

    [LibraryImport(Library)]
    public static partial float FPDF_GetPageHeightF(IntPtr page);

    [LibraryImport(Library)]
    public static partial void FPDF_RenderPage(
        IntPtr dc, IntPtr page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);

    [LibraryImport(Library)]
    public static partial uint FPDF_GetLastError();

    public const int PageObjectForm = 5;

    [LibraryImport(Library)]
    public static partial int FPDFPage_CountObjects(IntPtr page);

    [LibraryImport(Library)]
    public static partial IntPtr FPDFPage_GetObject(IntPtr page, int index);

    [LibraryImport(Library)]
    public static partial int FPDFPageObj_GetType(IntPtr pageObject);

    [LibraryImport(Library)]
    public static partial int FPDFFormObj_CountObjects(IntPtr formObject);

    [LibraryImport(Library)]
    public static partial IntPtr FPDFFormObj_GetObject(IntPtr formObject, uint index);

    [LibraryImport(Library)]
    public static partial IntPtr FPDFBitmap_Create(int width, int height, int alpha);

    [LibraryImport(Library)]
    public static partial void FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);

    [LibraryImport(Library)]
    public static partial IntPtr FPDFBitmap_GetBuffer(IntPtr bitmap);

    [LibraryImport(Library)]
    public static partial int FPDFBitmap_GetStride(IntPtr bitmap);

    [LibraryImport(Library)]
    public static partial void FPDFBitmap_Destroy(IntPtr bitmap);

    [LibraryImport(Library)]
    public static partial void FPDF_RenderPageBitmap(
        IntPtr bitmap, IntPtr page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);
}

/// <summary>Открытый PDF: байты закреплены в памяти, пока документ не закрыт.</summary>
internal sealed class PdfDocument : IDisposable
{
    private GCHandle _bytes;
    private IntPtr _handle;

    public PdfDocument(byte[] data)
    {
        Pdfium.EnsureInitialized();

        _bytes = GCHandle.Alloc(data, GCHandleType.Pinned);
        _handle = Pdfium.FPDF_LoadMemDocument(_bytes.AddrOfPinnedObject(), data.Length, IntPtr.Zero);

        if (_handle == IntPtr.Zero)
        {
            var error = Pdfium.FPDF_GetLastError();
            _bytes.Free();
            throw new InvalidDataException($"PDFium не открыл PDF (код ошибки {error}).");
        }
    }

    public int PageCount => Pdfium.FPDF_GetPageCount(_handle);

    /// <summary>Размер страницы в миллиметрах.</summary>
    public (double WidthMm, double HeightMm) PageSize(int index)
    {
        var page = LoadPage(index);
        try
        {
            return (Pdfium.FPDF_GetPageWidthF(page) / 72.0 * 25.4, Pdfium.FPDF_GetPageHeightF(page) / 72.0 * 25.4);
        }
        finally
        {
            Pdfium.FPDF_ClosePage(page);
        }
    }

    /// <summary>Нарисовать страницу в контекст устройства: левый верхний угол и размер - в точках устройства.</summary>
    public void Render(int index, IntPtr dc, int x, int y, int width, int height)
    {
        var page = LoadPage(index);
        try
        {
            Pdfium.FPDF_RenderPage(dc, page, x, y, width, height, 0, Pdfium.FlagAnnotations | Pdfium.FlagPrinting);
        }
        finally
        {
            Pdfium.FPDF_ClosePage(page);
        }
    }

    /// <summary>
    /// Сколько объектов (линий, текстов, картинок) на странице, считая вложенные в формы - собранный лист
    /// рулона держит каждый чертёж формой. Считаем до <paramref name="limit"/> + 1 и останавливаемся.
    /// </summary>
    public int CountObjects(int index, int limit)
    {
        var page = LoadPage(index);
        try
        {
            var count = 0;
            var top = Pdfium.FPDFPage_CountObjects(page);
            for (var i = 0; i < top && count <= limit; i++)
                count += Count(Pdfium.FPDFPage_GetObject(page, i), limit - count, depth: 0);

            return count;
        }
        finally
        {
            Pdfium.FPDF_ClosePage(page);
        }

        static int Count(IntPtr pageObject, int left, int depth)
        {
            if (pageObject == IntPtr.Zero)
                return 0;

            if (Pdfium.FPDFPageObj_GetType(pageObject) != Pdfium.PageObjectForm || depth > 16)
                return 1;

            var count = 0;
            var inner = Pdfium.FPDFFormObj_CountObjects(pageObject);
            for (var i = 0; i < inner && count <= left; i++)
                count += Count(Pdfium.FPDFFormObj_GetObject(pageObject, (uint)i), left - count, depth + 1);

            return count;
        }
    }

    /// <summary>Высота полосы растра в точках: полоса рисуется в памяти и сразу уходит в принтер.</summary>
    private const int BandHeight = 512;

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ClrUsed;
        public int ClrImportant;
    }

    [DllImport("gdi32.dll")]
    private static extern int StretchDIBits(
        IntPtr dc, int xDest, int yDest, int destWidth, int destHeight, int xSrc, int ySrc, int srcWidth, int srcHeight,
        IntPtr bits, ref BitmapInfoHeader info, uint usage, uint rop);

    /// <summary>
    /// Нарисовать страницу картинкой: PDFium растрирует её с разрешением <paramref name="dpi"/> полосами
    /// по <see cref="BandHeight"/> точек, каждая полоса растягивается на своё место в контексте устройства.
    /// Драйвер получает несколько картинок вместо сотен тысяч векторов (SHX-текст из AutoCAD), на которых
    /// он может обрабатывать задание часами.
    /// </summary>
    public void RenderRaster(int index, IntPtr dc, int x, int y, int width, int height, double widthMm, double heightMm, int dpi)
    {
        var page = LoadPage(index);
        var bitmapWidth = Math.Max(1, (int)Math.Round(widthMm / 25.4 * dpi));
        var bitmapHeight = Math.Max(1, (int)Math.Round(heightMm / 25.4 * dpi));
        var band = Pdfium.FPDFBitmap_Create(bitmapWidth, BandHeight, 0);
        if (band == IntPtr.Zero)
        {
            Pdfium.FPDF_ClosePage(page);
            throw new OutOfMemoryException($"PDFium не выделил полосу {bitmapWidth}x{BandHeight}.");
        }

        try
        {
            var stride = Pdfium.FPDFBitmap_GetStride(band);
            var buffer = Pdfium.FPDFBitmap_GetBuffer(band);

            for (var top = 0; top < bitmapHeight; top += BandHeight)
            {
                var rows = Math.Min(BandHeight, bitmapHeight - top);

                Pdfium.FPDFBitmap_FillRect(band, 0, 0, bitmapWidth, BandHeight, 0xFFFFFFFF);
                Pdfium.FPDF_RenderPageBitmap(band, page, 0, -top, bitmapWidth, bitmapHeight, 0,
                    Pdfium.FlagAnnotations | Pdfium.FlagPrinting);

                // Полоса в точках устройства: края считаем от начала страницы, чтобы полосы стыковались без щелей
                var destTop = y + (int)Math.Round((double)top * height / bitmapHeight);
                var destBottom = y + (int)Math.Round((double)(top + rows) * height / bitmapHeight);

                var info = new BitmapInfoHeader
                {
                    Size = Marshal.SizeOf<BitmapInfoHeader>(),
                    Width = stride / 4,
                    Height = -BandHeight, // сверху вниз, как в буфере PDFium
                    Planes = 1,
                    BitCount = 32,
                };

                if (StretchDIBits(dc, x, destTop, width, destBottom - destTop, 0, 0, bitmapWidth, rows,
                        buffer, ref info, 0 /* DIB_RGB_COLORS */, 0x00CC0020 /* SRCCOPY */) == 0)
                    throw new InvalidOperationException($"Драйвер не принял полосу растра (ошибка {Marshal.GetLastPInvokeError()}).");
            }
        }
        finally
        {
            Pdfium.FPDFBitmap_Destroy(band);
            Pdfium.FPDF_ClosePage(page);
        }
    }

    private IntPtr LoadPage(int index)
    {
        var page = Pdfium.FPDF_LoadPage(_handle, index);
        return page != IntPtr.Zero
            ? page
            : throw new InvalidDataException($"PDFium не открыл страницу {index + 1} (код ошибки {Pdfium.FPDF_GetLastError()}).");
    }

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            Pdfium.FPDF_CloseDocument(_handle);
            _handle = IntPtr.Zero;
            _bytes.Free();
        }
    }
}
