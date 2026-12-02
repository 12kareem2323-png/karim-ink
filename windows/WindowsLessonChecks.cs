using System.Security.Cryptography;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using PdfSharp.Pdf.IO;

namespace KarimEldamatyWindows;

internal static class WindowsLessonChecks
{
    internal static async Task PointerAsync(MainWindow window)
    {
        await window.NewBoardAsync();
        var canvas = window.Canvas;
        var session = window.Session;
        session.Tool = "Draw";
        session.ShapeMode = InkShapeMode.Off;
        canvas.Focus();
        try
        {
            canvas.BeginInput(new Point(70, 80), stylus: false);
            canvas.CaptureMouseContact(MouseButton.Left);
            Require(canvas.Cursor == Cursors.None, "The pointer remained visible while drawing.");
            canvas.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, Environment.TickCount, canvas, window)
            {
                RoutedEvent = Keyboard.LostKeyboardFocusEvent
            });
            // A routed down can be valid even when the driver reports a released mouse state on later moves.
            for (int i = 1; i <= 12; ++i) canvas.RouteMouseMove(new Point(70 + i * 12, 80 + i * i));
            canvas.FinishStroke();
            Require(session.Board.Elements is [{ Kind: "stroke", Points.Count: 13 }],
                "The held mouse contact stopped after the first point.");
            Require(canvas.Cursor != Cursors.None && !canvas.IsMouseCaptured,
                "The pointer or capture did not reset after the stroke.");
        }
        finally { canvas.FinishStroke(); }
    }

    internal static async Task RecordingAsync(MainWindow window, string output, Action<Window, string> capture)
    {
        const string folder = "Lesson test";
        var first = new Board { Title = "Warm-up whiteboard", Folder = folder, Background = "Dot grid", Width = 950, Height = 610 };
        var last = new Board { Title = "Work the example", Folder = folder, Background = "Square grid", Width = 950, Height = 610 };
        first.Elements.Add(new() { Kind = "text", Text = "1. Begin with a whiteboard", FontSize = 43, Points = [new(100, 140)] });
        last.Elements.Add(new() { Kind = "text", Text = "3. Work the example", FontSize = 43, Points = [new(100, 140)] });
        Require(await window.Store.SaveAsync(first) && await window.Store.SaveAsync(last), "Could not prepare the lesson boards.");
        var slidePdf = Path.Combine(output, "lesson-synthetic-slides.pdf");
        using (var fixture = PdfReader.Open(Path.Combine(output, "base-fixture.pdf"), PdfDocumentOpenMode.Modify))
        {
            fixture.Info.Title = "Lesson slide test";
            fixture.Save(slidePdf);
        }
        var book = new PdfBook(window.Store);
        var imported = await book.ImportAsync(slidePdf, "Example slides.pptx");
        var slide = await book.GetPageAsync(imported, 1, folder);
        var page2 = await book.GetPageAsync(imported, 2);
        Require(slide.Folder == folder && page2.Folder == folder && PdfSheet.Read(slide)?.Name == "Example slides.pptx",
            "The annotated slides did not stay in the lesson folder.");

        await window.HomeAsync();
        var path = Path.Combine(output, "velin-lesson-test.velinreplay");
        await window.StartLessonRecordingAsync(path, folder, withAudio: false);
        try
        {
            await SettleAsync();
            await window.OpenBoardAsync(first);
            await SettleAsync();
            await window.OpenBoardAsync(slide);
            await SettleAsync();
            await window.OpenBoardAsync(page2);
            await SettleAsync();
            await window.HomeAsync();
            await SettleAsync();
            await window.OpenBoardAsync(last);
            window.Session.Commit(new()
            {
                Kind = "line", Color = InkColor.Blue, Width = 5, Points = [new(100, 235), new(665, 335)]
            });
            await SettleAsync();
            capture(window, Path.Combine(output, "lesson-tabs.png"));
            Require(!File.Exists(path), "Switching files or visiting the library ended the lesson early.");
        }
        finally
        {
            Require(await window.StopRecordingAsync(), "The lesson recording could not be saved.");
        }

        using var replay = new ReplayProject(path);
        Require(replay.HasVideo && replay.ReadBoard().Title == last.Title, "The lesson video or final editable board is missing.");
        var distinct = Enumerable.Range(0, replay.Index.FrameTimesMs.Length)
            .Select(frame => Convert.ToHexString(SHA256.HashData(replay.ReadFrame(frame)))).Distinct().Count();
        Require(distinct >= 5, "The lesson did not capture the opening, both boards, and the slide pages.");
        var metadata = new LibraryOrganization(window.Store.DirectoryPath);
        metadata.Load();
        Require(metadata.Recordings.Any(item => item.Path == path && item.Folder == folder), "Saved lesson is missing from its folder.");
    }

    private static async Task SettleAsync()
    {
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(400);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
