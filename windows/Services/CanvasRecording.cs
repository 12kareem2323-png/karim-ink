using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage;

namespace KarimEldamatyWindows;

internal sealed class CanvasRecording
{
    private const int Width = 1280, Height = 720;
    private readonly Func<FrameworkElement?> captureTarget;
    private readonly DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly Stopwatch clock = new();
    private readonly List<long> frameTimes = [];
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"Velin-Replay-{Guid.NewGuid():N}");
    private Task? pending;
    private long frameBytes;
    private long lastRevision = -1;
    private MediaCapture? microphone;
    private Exception? captureError;
    private readonly Func<long> visualRevision;
    private readonly Func<BitmapSource, string, long> writeFrame;
    private StoppedLessonCapture? stopped;
    private byte[]? stoppedDocument;

    internal TimeSpan Elapsed => clock.Elapsed;
    internal bool AudioActive => microphone is not null;
    internal bool IsStopped { get; private set; }
    internal bool HasNoUsableFrames => IsStopped && frameTimes.Count == 0;
    internal string CaptureDirectory => directory;
    internal event Action? LimitReached;

    internal CanvasRecording(Func<FrameworkElement?> captureTarget, Func<long> visualRevision,
        Func<BitmapSource, string, long>? writeFrame = null)
    {
        this.captureTarget = captureTarget;
        this.visualRevision = visualRevision;
        this.writeFrame = writeFrame ?? WriteFrame;
        timer.Tick += (_, _) => Capture();
    }

    internal async Task StartAsync(bool audio)
    {
        Directory.CreateDirectory(Path.Combine(directory, "frames"));
        try
        {
            if (audio)
            {
                microphone = new MediaCapture();
                await microphone.InitializeAsync(new MediaCaptureInitializationSettings
                    { StreamingCaptureMode = StreamingCaptureMode.Audio });
                var folder = await StorageFolder.GetFolderFromPathAsync(directory);
                var file = await folder.CreateFileAsync(ReplayProject.AudioName, CreationCollisionOption.FailIfExists);
                await microphone.StartRecordToStorageFileAsync(MediaEncodingProfile.CreateWav(AudioEncodingQuality.Medium), file);
            }
            clock.Start();
            Capture(force: true, when: 0);
            if (captureError is not null) throw captureError;
            timer.Start();
        }
        catch
        {
            await ReleaseMicrophoneAsync();
            DeleteTemporaryFiles();
            throw;
        }
    }

    internal async Task<(string? Video, string? Audio, ReplayEncoderProcess.Result? VideoInfo, string? VideoError)> StopAsync(string destination, Board? board)
    {
        if (stopped is null)
        {
            // Freeze the board before yielding: retries must never capture later edits.
            stoppedDocument ??= BoardCodec.SerializeBytes(board ?? throw new InvalidOperationException("The lesson board is missing."));
            timer.Stop();
            clock.Stop();
            IsStopped = true;
            await ObserveFrameAsync();
            long duration = Math.Clamp(clock.ElapsedMilliseconds + 101, 101, ReplayProject.MaximumDurationMs);
            Capture(force: true, when: Math.Min(duration - 1, clock.ElapsedMilliseconds));
            await ObserveFrameAsync();
            bool audio = await ReleaseMicrophoneAsync();
            if (frameTimes.Count == 0)
                throw new IOException("No teaching frames were captured, so this lesson cannot be saved. " +
                    "Choose Discard unsaved recording… in recording options to release it and record again.", captureError);
            var index = new ReplayIndex(1, Width, Height, duration, frameTimes.ToArray(), 0, audio);
            stopped = new StoppedLessonCapture(directory, index, stoppedDocument);
        }
        var result = await stopped.SaveAsync(destination);
        // A failed destination retains every frame, audio file and frozen board for retry.
        DeleteTemporaryFiles();
        return result;
    }

    private async Task ObserveFrameAsync()
    {
        if (pending is null) return;
        try { await pending; }
        catch (Exception error) { captureError ??= error; }
        pending = null;
    }

    private void Capture(bool force = false, long? when = null)
    {
        if (pending is { IsCompleted: false }) return;
        if (pending is { IsFaulted: true }) captureError ??= pending.Exception!.GetBaseException();
        if (!force && (captureError is not null || frameBytes >= ReplayProject.MaximumFrameBytes - 2048 * 1024 ||
            frameTimes.Count >= ReplayProject.MaximumFrames - 1 || clock.ElapsedMilliseconds >= ReplayProject.MaximumDurationMs - 200))
        {
            timer.Stop();
            LimitReached?.Invoke();
            return;
        }
        if (captureError is not null) return;
        var canvas = captureTarget();
        bool canvasVisible = canvas is { IsVisible: true, ActualWidth: > 0, ActualHeight: > 0 };
        // Keep the last teaching frame on screen while the library is open.
        // The library can contain private notebooks, so it is never recorded.
        if (!canvasVisible && frameTimes.Count != 0) return;
        var revision = canvasVisible ? visualRevision() : -1;
        if (!force && revision == lastRevision) return;

        long timestamp = when ?? clock.ElapsedMilliseconds;
        if (frameTimes.Count != 0 && timestamp <= frameTimes[^1]) return;
        try
        {
            var bitmap = canvasVisible ? CaptureFrame(canvas!) : CaptureLessonSlate();
            lastRevision = revision;
            int number = frameTimes.Count;
            pending = Task.Run(() =>
            {
                var path = Path.Combine(directory, ReplayProject.FrameName(number));
                return writeFrame(bitmap, path);
            }).ContinueWith(task =>
            {
                frameBytes += task.GetAwaiter().GetResult();
                frameTimes.Add(timestamp);
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.FromCurrentSynchronizationContext());
        }
        catch (Exception error) { captureError = error; }
    }

    private static long WriteFrame(BitmapSource bitmap, string path)
    {
        var encoder = new JpegBitmapEncoder { QualityLevel = 76 };
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
        return file.Length;
    }

    internal static BitmapSource CaptureFrame(FrameworkElement canvas)
    {
        var visual = new DrawingVisual();
        double scale = Math.Min(Width / canvas.ActualWidth, Height / canvas.ActualHeight);
        double width = canvas.ActualWidth * scale, height = canvas.ActualHeight * scale;
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(Brushes.White, null, new Rect(0, 0, Width, Height));
            var brush = new VisualBrush(canvas) { Stretch = Stretch.Fill, AutoLayoutContent = false };
            drawing.DrawRectangle(brush, null, new Rect((Width - width) / 2, (Height - height) / 2, width, height));
        }
        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static BitmapSource CaptureLessonSlate()
    {
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(Brushes.WhiteSmoke, null, new Rect(0, 0, Width, Height));
            var message = new FormattedText("Velin lesson", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 48, Brushes.DimGray, 1);
            drawing.DrawText(message, new Point((Width - message.Width) / 2, (Height - message.Height) / 2));
        }
        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    internal async Task CancelAsync()
    {
        timer.Stop();
        clock.Stop();
        await ObserveFrameAsync();
        await ReleaseMicrophoneAsync();
        // Explicit discard reports cleanup errors instead of pretending retained files
        // were removed. Automatic post-save cleanup remains best effort.
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }

    private async Task<bool> ReleaseMicrophoneAsync()
    {
        var capture = microphone;
        microphone = null;
        if (capture is null) return false;
        try
        {
            await capture.StopRecordAsync();
            return new FileInfo(Path.Combine(directory, ReplayProject.AudioName)).Length > 44;
        }
        catch (Exception error) when (error is IOException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            return false;
        }
        finally { capture.Dispose(); }
    }

    private void DeleteTemporaryFiles()
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// The stopped lesson is immutable even when the teacher continues editing the canvas.
internal sealed class StoppedLessonCapture(string directory, ReplayIndex index, byte[] document)
{
    private readonly ReplayIndex index = index with { FrameTimesMs = (long[])index.FrameTimesMs.Clone() };
    private readonly byte[] document = (byte[])document.Clone();

    internal async Task<(string? Video, string? Audio, ReplayEncoderProcess.Result? VideoInfo, string? VideoError)> SaveAsync(
        string destination, Func<string, ReplayIndex, Task<ReplayEncoderProcess.Result>>? encoder = null)
    {
        // Commit an editable replay before starting the optional native encoder. A crash or
        // timeout during encoding leaves this complete replay at the chosen destination.
        await Task.Run(() => ReplayProject.Save(destination, directory, index, document));
        string? videoError = null;
        ReplayEncoderProcess.Result? videoInfo = null;
        try
        {
            videoInfo = await (encoder ?? ((folder, replay) => ReplayEncoderProcess.EncodeAsync(folder, replay)))(directory, index);
            await Task.Run(() => ReplayProject.Save(destination, directory, index, document));
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or
            System.Runtime.InteropServices.COMException or NotSupportedException or TimeoutException or
            OperationCanceledException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            videoError = error.Message;
        }

        // Sidecars are convenience copies. Keep existing files and use a free filename.
        var video = videoInfo is not null
            ? await CopySidecarAsync(Path.Combine(directory, ReplayProject.VideoName), destination, ".mp4") : null;
        var audio = index.HasAudio
            ? await CopySidecarAsync(Path.Combine(directory, ReplayProject.AudioName), destination, ".wav") : null;
        return (video, audio, videoInfo, videoError);
    }

    private static async Task<string?> CopySidecarAsync(string source, string projectPath, string extension)
    {
        var path = Path.ChangeExtension(projectPath, extension);
        if (File.Exists(path)) path = $"{Path.ChangeExtension(projectPath, null)}-{Guid.NewGuid().ToString("N")[..8]}{extension}";
        var staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await Task.Run(() => File.Copy(source, staging));
            File.Move(staging, path);
            return path;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
        finally
        {
            try { File.Delete(staging); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
