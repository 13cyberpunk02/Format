using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Format.Print.Api.Composition;

/// <summary>
/// Размер печати, выбранный вручную: чертёж вписывается в страницу нужного размера целиком,
/// с сохранением пропорций, по центру. Дальше такая страница печатается как обычный лист 1:1.
/// </summary>
public sealed class DrawingFitter
{
    /// <summary>
    /// Записать в output страницу widthMm × heightMm с вписанным чертежом.
    /// Ориентацию страницы выбирает вызывающий - обычно ту же, что у чертежа.
    /// </summary>
    public void Fit(string drawingPath, double widthMm, double heightMm, Stream output)
    {
        using var source = SourceDrawing.Open(drawingPath);
        using var document = new PdfDocument();

        // Размер хранимой страницы (без /Rotate) и как чертёж выглядит с учётом /Rotate, в пунктах
        var rawW = source.Form.PointWidth;
        var rawH = source.Form.PointHeight;
        var shownW = source.Rotate is 90 or 270 ? rawH : rawW;
        var shownH = source.Rotate is 90 or 270 ? rawW : rawH;

        // Страница - в ориентации самого чертежа. Чертежи, загруженные до исправления замера /Rotate,
        // хранятся с перепутанными сторонами, и ориентация от вызывающего у них неверная
        if (shownW > shownH != widthMm > heightMm && shownW != shownH)
            (widthMm, heightMm) = (heightMm, widthMm);

        var page = document.AddPage();
        page.Width = XUnit.FromMillimeter(widthMm);
        page.Height = XUnit.FromMillimeter(heightMm);

        var pageW = page.Width.Point;
        var pageH = page.Height.Point;
        var scale = Math.Min(pageW / shownW, pageH / shownH);

        var drawnW = shownW * scale;
        var drawnH = shownH * scale;
        var x = (pageW - drawnW) / 2;
        var y = (pageH - drawnH) / 2;

        using (var gfx = XGraphics.FromPdfPage(page))
        {
            // Сдвигаем начало координат в тот угол, откуда после поворота начнётся чертёж
            switch (source.Rotate)
            {
                case 0: gfx.TranslateTransform(x, y); break;
                case 90: gfx.TranslateTransform(x + drawnW, y); break;
                case 180: gfx.TranslateTransform(x + drawnW, y + drawnH); break;
                case 270: gfx.TranslateTransform(x, y + drawnH); break;
            }

            gfx.RotateTransform(source.Rotate);
            gfx.ScaleTransform(scale);
            gfx.DrawImage(source.Form, 0, 0, rawW, rawH);
        }

        document.Save(output, closeStream: false);
    }
}
