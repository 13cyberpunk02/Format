using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Format.Print.Api.Composition;

/// <summary>Склеивает одностраничные PDF в один документ - в том порядке, в каком они переданы.</summary>
public sealed class DocumentMerger
{
    public void Merge(IEnumerable<string> files, Stream output)
    {
        var sources = new List<PdfDocument>();

        try
        {
            using var document = new PdfDocument();

            foreach (var file in files)
            {
                var source = PdfReader.Open(file, PdfDocumentOpenMode.Import);
                sources.Add(source);

                foreach (var page in source.Pages)
                    document.AddPage(page);
            }

            document.Save(output, closeStream: false);
        }
        finally
        {
            // Исходники держим открытыми до Save: содержимое копируется в итоговый файл при сохранении
            foreach (var source in sources)
                source.Dispose();
        }
    }
}
