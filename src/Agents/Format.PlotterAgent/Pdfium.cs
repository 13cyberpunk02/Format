using System.Runtime.InteropServices;

namespace Format.PlotterAgent;

/// <summary>
/// Минимум из PDFium (pdfium.dll из пакета bblanchon.PDFium.Win32): открыть PDF и нарисовать страницу
/// прямо в контекст принтера. Линии уходят в драйвер векторами, а не картинкой.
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
