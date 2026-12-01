using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace KarimEldamatyWindows;

internal static class WindowsDeliveryChecks
{
    internal static async Task CompactAsync(MainWindow window, string output, Action<Window, string> capture)
    {
        double previousWidth = window.Width, previousHeight = window.Height;
        var board = new Board
        {
            Title = "Velin pen and angle test", Background = "Dot grid", Width = 1000, Height = 630
        };
        if (!await window.Store.SaveAsync(board)) throw new IOException(window.Store.Error);
        await window.OpenBoardAsync(board);
        try
        {
            window.Width = 640;
            window.Height = 420;
            await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.Loaded);
            if (window.ActualWidth > 665 || window.ActualHeight > 450 ||
                window.Canvas.ActualWidth < 450 || window.Canvas.ActualHeight < 180)
                throw new InvalidOperationException("Velin could not keep the canvas accessible in a small window.");
            var start = new Point(100, 100);
            var end = BoardCanvas.SnapAngle(start, new Point(450, 427), 45);
            if (Math.Abs((end.X - start.X) - (end.Y - start.Y)) > .001)
                throw new InvalidOperationException("The 45° line was not snapped.");
            window.Session.Commit(new()
            {
                Kind = "line", Points = [new(start.X, start.Y), new(end.X, end.Y)], Color = InkColor.Blue, Width = 4
            });
            window.Session.AddText("45° · compact laptop layout", 115, 80, 25);
            window.Canvas.FitBoard();
            await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.Loaded);
            capture(window, Path.Combine(output, "compact-drawing.png"));
        }
        finally
        {
            window.Width = previousWidth;
            window.Height = previousHeight;
        }
    }

    internal static async Task WhiteboardPdfAsync(string output)
    {
        var document = await PdfBoardPages.OpenAsync(Path.Combine(output, "base-fixture.pdf"));
        var pages = await PdfBoardPages.RenderAsync(document, [1, 2, 3], new Point(30, 50));
        if (pages.Count != 3 || pages.Any(page => !page.Locked || page.ImageData is not { Length: > 100 }))
            throw new InvalidOperationException("Whiteboard PDF import did not return three locked pages.");

        for (int i = 1; i < pages.Count; i++)
            if (pages[i].Bounds.Top <= pages[i - 1].Bounds.Bottom)
                throw new InvalidOperationException("Imported pages overlap the next writing area.");

        var board = new Board { Title = "PDF whiteboard test", Elements = pages };
        BoardCodec.Validate(board);
        BoardExport.ExportImage(board, Path.Combine(output, "pdf-whiteboard.png"));
    }

    internal static async Task ReplayAsync(MainWindow window, string output)
    {
        var recording = new CanvasRecording(window.Canvas, () => window.Canvas.VisualRevision);
        var projectPath = Path.Combine(output, "velin-replay-test.velinreplay");
        var before = Process.GetCurrentProcess().TotalProcessorTime;
        var started = Stopwatch.StartNew();
        await recording.StartAsync(audio: false);
        try
        {
            await Task.Delay(700);
            window.Session.AddText("The next step", 420, 230, 42);
            await Task.Delay(900);
            window.Session.Commit(new() { Kind = "line", Points = [new(415, 281), new(680, 281)], Width = 3, Color = InkColor.Blue });
            await Task.Delay(1000);
            var saved = await recording.StopAsync(projectPath, BoardCodec.Clone(window.Session.Board));
            using var replay = new ReplayProject(projectPath);
            if (replay.Index.HasAudio || replay.Index.FrameTimesMs.Length < 2 ||
                !replay.ReadBoard().Elements.Any(e => e.Text == "The next step"))
                throw new InvalidOperationException("The replay did not retain the frames and editable drawing.");
            if (saved.Video is null || !replay.HasVideo)
                throw new InvalidOperationException("The Windows MP4 encoder did not create an export.");
            var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(saved.Video);
            var properties = await file.Properties.GetVideoPropertiesAsync();
            if (properties.Width != 1280 || properties.Height != 720 || properties.Duration.TotalMilliseconds < 500)
                throw new InvalidOperationException("The video is missing its 720p format or playback duration.");
            var after = Process.GetCurrentProcess().TotalProcessorTime;
            File.WriteAllText(Path.Combine(output, "recording-performance.json"), JsonSerializer.Serialize(new
            {
                frames = replay.Index.FrameTimesMs.Length, durationMs = replay.Index.DurationMs,
                width = properties.Width, height = properties.Height,
                elapsedMs = started.ElapsedMilliseconds, cpuMs = (after - before).TotalMilliseconds
            }));
        }
        finally { await recording.CancelAsync(); }
    }

    internal static async Task AudioMuxAsync(string output)
    {
        using var replay = new ReplayProject(Path.Combine(output, "velin-replay-test.velinreplay"));
        var folder = Path.Combine(output, "synthetic-mux");
        Directory.CreateDirectory(Path.Combine(folder, "frames"));
        try
        {
            for (int frame = 0; frame < replay.Index.FrameTimesMs.Length; frame++)
                File.WriteAllBytes(Path.Combine(folder, ReplayProject.FrameName(frame)), replay.ReadFrame(frame));

            // A synthetic PCM tone tests the same WAV path as microphone capture.
            const int rate = 48000;
            int samples = (int)Math.Min(rate / 2, replay.Index.DurationMs * rate / 1000);
            int bytes = samples * sizeof(short);
            using (var writer = new BinaryWriter(File.Create(Path.Combine(folder, ReplayProject.AudioName))))
            {
                writer.Write("RIFF"u8); writer.Write(36 + bytes);
                writer.Write("WAVEfmt "u8); writer.Write(16);
                writer.Write((short)1); writer.Write((short)1);
                writer.Write(rate); writer.Write(rate * sizeof(short));
                writer.Write((short)sizeof(short)); writer.Write((short)16);
                writer.Write("data"u8); writer.Write(bytes);
                for (int sample = 0; sample < samples; sample++)
                    writer.Write((short)(Math.Sin(sample * (2 * Math.PI * 440 / rate)) * 1200));
            }
            await ReplayVideo.EncodeAsync(folder, replay.Index with { HasAudio = true });
            var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(Path.Combine(folder, ReplayProject.VideoName));
            var clip = await Windows.Media.Editing.MediaClip.CreateFromFileAsync(file);
            if (clip.EmbeddedAudioTracks.Count != 1)
                throw new InvalidOperationException("The recorded MP4 did not preserve its WAV audio track.");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    internal static void WritePerformance(MainWindow window, string output)
    {
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        File.WriteAllText(Path.Combine(output, "performance.json"), JsonSerializer.Serialize(new
        {
            processCpuMs = process.TotalProcessorTime.TotalMilliseconds,
            residentMiB = process.WorkingSet64 / 1048576d,
            peakResidentMiB = process.PeakWorkingSet64 / 1048576d,
            privateMiB = process.PrivateMemorySize64 / 1048576d,
            logicalProcessors = Environment.ProcessorCount,
            renderingTier = RenderCapability.Tier >> 16,
            dpiScale = VisualTreeHelper.GetDpi(window).DpiScaleX,
            processor = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER")
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
