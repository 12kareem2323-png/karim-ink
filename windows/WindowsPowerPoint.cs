namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private bool openingSlides;

    private async Task OpenPowerPointAsync(string path)
    {
        if (openingSlides || pdfBusy) return;
        openingSlides = true;
        var openedFrom = editing ? Session.Board.Id : (Guid?)null;
        string? scratch = null;
        try
        {
            Canvas.FinishStroke();
            SetStatus("Preparing PowerPoint slides…");
            scratch = Directory.CreateTempSubdirectory("VelinSlides-").FullName;
            var pdf = Path.Combine(scratch, UI.Safe(Path.GetFileNameWithoutExtension(path)) + ".pdf");
            await PowerPointPdf.ExportAsync(path, Path.Combine(scratch, "Presentation copy.pptx"), pdf);
            if ((editing ? Session.Board.Id : (Guid?)null) != openedFrom)
            {
                SetStatus("Reopen the PowerPoint file when you are ready to add it to this lesson.");
                return;
            }
            await OpenPdfAsync(pdf);
        }
        finally
        {
            openingSlides = false;
            if (scratch != null)
            {
                try { Directory.Delete(scratch, true); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
