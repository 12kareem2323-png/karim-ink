namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private bool convertingSlides;

    private async Task OpenPowerPointAsync(string path)
    {
        if (convertingSlides || pdfBusy) return;
        convertingSlides = true;
        var origin = editing ? Session.Board.Id : (Guid?)null;
        var directory = Path.Combine(Path.GetTempPath(), $"Velin-Slides-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(directory);
            var pdf = Path.Combine(directory, "slides.pdf");
            SetStatus("Preparing PowerPoint slides…");
            await PowerPointSlides.ConvertAsync(Path.GetFullPath(path), pdf);
            if ((editing ? Session.Board.Id : (Guid?)null) == origin)
                await OpenPdfAsync(pdf, Path.GetFileName(path));
        }
        finally
        {
            convertingSlides = false;
            try { Directory.Delete(directory, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
