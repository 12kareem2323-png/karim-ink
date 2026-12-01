using System.Windows;
using Microsoft.Win32;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private async Task PlacePdfOnWhiteboardAsync(string? path = null)
    {
        if (pdfBusy) return;
        if (path is null)
        {
            var file = new OpenFileDialog { Filter = "PDF documents|*.pdf" };
            if (file.ShowDialog(this) != true) return;
            path = file.FileName;
        }

        if (!editing || Session.Board.IsNotebook || PdfSheet.Read(Session.Board) is not null)
        {
            await NewBoardAsync("Plain");
            if (!editing || Session.Board.IsNotebook || PdfSheet.Read(Session.Board) is not null) return;
        }

        var boardId = Session.Board.Id;
        var origin = Canvas.WorldPoint(new Point(Math.Max(28, Canvas.ActualWidth * .08), Math.Max(24, Canvas.ActualHeight * .08)));
        pdfBusy = true;
        try
        {
            var pdf = await PdfBoardPages.OpenAsync(path);
            var defaultRange = pdf.PageCount > 1 ? $"1–{Math.Min(pdf.PageCount, 4)}" : "1";
            var range = UI.Prompt(this, "Add pages to the whiteboard",
                $"Choose pages from 1 to {pdf.PageCount}, up to {PdfBoardPages.MaximumPages} at a time.", defaultRange);
            if (range is null) return;
            var pages = PdfBook.ParsePages(range.Replace('–', '-'), checked((int)pdf.PageCount));
            SetStatus("Rendering PDF pages…");
            var elements = await PdfBoardPages.RenderAsync(pdf, pages, origin);
            if (!editing || Session.Board.Id != boardId)
            {
                SetStatus("PDF import ended because the active drawing changed.");
                return;
            }

            Canvas.FinishStroke();
            Session.Checkpoint();
            Session.Board.Elements.AddRange(elements);
            Session.NotifyChanged();
            SetStatus($"Added {pages.Length} PDF page(s). Write anywhere around the pages, then pan to continue.");
        }
        catch (Exception error) { UI.Error(this, error); }
        finally { pdfBusy = false; }
    }
}
