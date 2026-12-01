using System.Windows;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace KarimEldamatyWindows;

internal static class PdfBoardPages
{
    internal const int MaximumPages = 24;

    internal static async Task<PdfDocument> OpenAsync(string path)
    {
        if (new FileInfo(path).Length > 100L * 1024 * 1024)
            throw new InvalidDataException("Choose a PDF under 100 MB.");
        return await PdfDocument.LoadFromFileAsync(await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path)));
    }

    internal static async Task<List<DrawingElement>> RenderAsync(PdfDocument pdf, IReadOnlyList<int> pages, Point origin)
    {
        if (pages.Count == 0 || pages.Count > MaximumPages)
            throw new ArgumentException($"Choose 1 to {MaximumPages} pages at a time.");
        if (pages.Any(number => number < 1 || number > pdf.PageCount))
            throw new ArgumentException("The PDF does not have a requested page.");

        var elements = new List<DrawingElement>(pages.Count);
        var y = origin.Y;
        long total = 0;
        foreach (var number in pages)
        {
            using var page = pdf.GetPage((uint)(number - 1));
            double ratio = page.Size.Width / page.Size.Height;
            if (!double.IsFinite(ratio) || ratio <= 0)
                throw new InvalidDataException("The PDF has an invalid page size.");

            const double pixelLimit = 1800;
            const double targetWidth = 900;
            double height = targetWidth / ratio;
            double pageScale = Math.Min(1, 30000 / height);
            double displayWidth = targetWidth * pageScale;
            double displayHeight = height * pageScale;
            var options = new PdfPageRenderOptions();
            if (ratio >= 1) options.DestinationWidth = (uint)pixelLimit;
            else options.DestinationHeight = (uint)pixelLimit;

            using var rendered = new InMemoryRandomAccessStream();
            await page.RenderToStreamAsync(rendered, options);
            total += (long)rendered.Size;
            if (rendered.Size == 0 || rendered.Size > 24L * 1024 * 1024 || total > 72L * 1024 * 1024)
                throw new InvalidDataException("The selected pages are too large. Choose a smaller range.");
            using var reader = new DataReader(rendered.GetInputStreamAt(0));
            var length = (uint)rendered.Size;
            if (await reader.LoadAsync(length) != length) throw new IOException("A PDF page did not finish rendering.");
            var bytes = new byte[length];
            reader.ReadBytes(bytes);
            elements.Add(new DrawingElement
            {
                Kind = "image",
                Points = [new(origin.X, y), new(origin.X + displayWidth, y + displayHeight)],
                ImageData = bytes,
                Locked = true
            });
            y += displayHeight + 216;
        }
        return elements;
    }
}
