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

    internal TimeSpan Elapsed => clock.Elapsed;
    internal bool AudioActive => microphone is not null;
    internal event Action? LimitReached;

    internal CanvasRecording(Func<FrameworkElement?> captureTarget, Func<long> visualRevision)
    {
        this.captureTarget = captureTarget;
        this.visualRevision = visualRevision;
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

    internal async Task<(string? Video, string? Audio, ReplayEncoderProcess.Result? VideoInfo, string? VideoError)> StopAsync(string destination, Board board)
    {
        timer.Stop();
        clock.Stop();
        await ObserveFrameAsync();
        long duration = Math.Clamp(clock.ElapsedMilliseconds + 101, 101, ReplayProject.MaximumDurationMs);
        Capture(force: true, when: Math.Min(duration - 1, clock.ElapsedMilliseconds));
        await ObserveFrameAsync();
        bool audio = await ReleaseMicrophoneAsync();
        if (captureError is not null && frameTimes.Count == 0) throw captureError;
        var index = new ReplayIndex(1, Width, Height, duration, frameTimes.ToArray(), 0, audio);

        string? exportedVideo = null, exportedAudio = null, videoError = null;
        ReplayEncoderProcess.Result? videoInfo = null;
        var videoPath = Path.Combine(directory, ReplayProject.VideoName);
        var audioPath = Path.Combine(directory, ReplayProject.AudioName);
        try
        {
            try { videoInfo = await ReplayEncoderProcess.EncodeAsync(directory, index); }
            catch (Exception error) when (error is IOException or InvalidOperationException or System.Runtime.InteropServices.COMException or NotSupportedException)
            {
                videoError = error.Message;
            }
            var document = await Task.Run(() => BoardCodec.SerializeBytes(board));
            await Task.Run(() => ReplayProject.Save(destination, directory, index, document));

            // Sidecars are convenience copies. Keep existing files and use a free filename.
            if (File.Exists(videoPath)) exportedVideo = await CopySidecarAsync(videoPath, destination, ".mp4");
            if (audio) exportedAudio = await CopySidecarAsync(audioPath, destination, ".wav");
            return (exportedVideo, exportedAudio, videoInfo, videoError);
        }
        finally { DeleteTemporaryFiles(); }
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
        finally { try { File.Delete(staging); } catch (IOException) { } }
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
                var encoder = new JpegBitmapEncoder { QualityLevel = 76 };
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file = File.Create(path);
                encoder.Save(file);
                return file.Length;
            }).ContinueWith(task =>
            {
                frameBytes += task.GetAwaiter().GetResult();
                frameTimes.Add(timestamp);
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.FromCurrentSynchronizationContext());
        }
        catch (Exception error) { captureError = error; }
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
        DeleteTemporaryFiles();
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
