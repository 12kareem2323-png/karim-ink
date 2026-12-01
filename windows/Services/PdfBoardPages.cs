using System.Windows;

namespace KarimEldamatyWindows;

internal static class PdfBoardPages
{
    internal const int MaximumPages = 24;

    internal static Task<PdfRasterDocument> OpenAsync(string path) => PdfRasterDocument.OpenAsync(path, 100L * 1024 * 1024);

    internal static async Task<List<DrawingElement>> RenderAsync(PdfRasterDocument pdf, IReadOnlyList<int> pages, Point origin)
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
            var page = await pdf.RenderAsync(number, 1800);
            double scale = Math.Min(900 / page.Width, 30000 / page.Height);
            double displayWidth = page.Width * scale;
            double displayHeight = page.Height * scale;
            total += page.Bytes.LongLength;
            if (total > 72L * 1024 * 1024)
                throw new InvalidDataException("The selected pages are too large. Choose a smaller range.");
            elements.Add(new DrawingElement
            {
                Kind = "image",
                Points = [new(origin.X, y), new(origin.X + displayWidth, y + displayHeight)],
                ImageData = page.Bytes,
                Locked = true
            });
            y += displayHeight + 216;
        }
        return elements;
    }
}
