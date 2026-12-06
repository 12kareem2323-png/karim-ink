using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Windows.Media.Editing;
using Windows.Storage;

namespace KarimEldamatyWindows;

/// Keeps the Windows media encoder and its native threads outside the drawing process.
internal static class ReplayEncoderProcess
{
    private const string RequestName = "encoder-request.json";
    private const string ResultName = "encoder-result.json";
    internal sealed record Result(uint Width, uint Height, double DurationMs, int AudioTracks);

    internal static async Task<Result> EncodeAsync(string folder, ReplayIndex index, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ReplayProject.Validate(index);
        File.WriteAllText(Path.Combine(folder, RequestName), JsonSerializer.Serialize(index));
        var start = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException("Velin cannot launch its encoder."))
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = folder
        };
        start.ArgumentList.Add("--encode-replay");
        start.ArgumentList.Add(folder);
        using var worker = Process.Start(start) ?? throw new InvalidOperationException("Velin could not launch its encoder.");
        using var outputCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var errors = ReadErrorsAsync(worker.StandardError, outputCancellation.Token);
        try
        {
            // Long lessons still save their editable replay first. MP4 is optional and
            // cannot hold the drawing window indefinitely when a native encoder hangs.
            var timeout = TimeSpan.FromMilliseconds(Math.Clamp(index.DurationMs * 2 + 30_000, 30_000, 300_000));
            await WaitForExitAsync(worker, timeout, cancellationToken);
            string error = (await errors.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken)).Trim();
            if (worker.ExitCode != 0)
                throw new IOException(error.Length > 0 ? error : $"The video encoder exited with code {worker.ExitCode}.");
            var resultFile = new FileInfo(Path.Combine(folder, ResultName));
            if (resultFile.Length is < 1 or > 4096)
                throw new InvalidDataException("The video encoder returned an invalid result size.");
            var json = File.ReadAllText(resultFile.FullName);
            Result result;
            try { result = JsonSerializer.Deserialize<Result>(json) ?? throw new InvalidDataException("The video encoder returned no result."); }
            catch (JsonException parseError) { throw new InvalidDataException("The video encoder returned malformed media properties.", parseError); }
            if (result.Width != index.Width || result.Height != index.Height || !double.IsFinite(result.DurationMs) ||
                result.DurationMs <= 0 || result.DurationMs > ReplayProject.MaximumDurationMs + 1000 ||
                result.AudioTracks != (index.HasAudio ? 1 : 0))
                throw new InvalidDataException("The video encoder returned invalid media properties.");
            return result;
        }
        catch
        {
            try { File.Delete(Path.Combine(folder, ReplayProject.VideoName)); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            throw;
        }
        finally { outputCancellation.Cancel(); }
    }

    private static async Task<string> ReadErrorsAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var message = new StringBuilder();
        var buffer = new char[1024];
        try
        {
            int count;
            while ((count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
                if (message.Length < 8192) message.Append(buffer, 0, Math.Min(count, 8192 - message.Length));
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or ObjectDisposedException) { }
        return message.ToString();
    }

    internal static async Task WaitForExitAsync(Process worker, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try { await worker.WaitForExitAsync(deadline.Token); }
        catch (OperationCanceledException)
        {
            try { if (!worker.HasExited) worker.Kill(entireProcessTree: true); }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            // Give native handles a bounded opportunity to close before capture cleanup.
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await worker.WaitForExitAsync(cleanup.Token); }
            catch (OperationCanceledException) { }
            if (cancellationToken.IsCancellationRequested) throw;
            throw new TimeoutException("MP4 export took too long. The editable lesson recording is saved and can still be played.");
        }
    }

    internal static async Task RunAsync(string directory)
    {
        directory = Path.GetFullPath(directory);
        var request = Path.Combine(directory, RequestName);
        if (new FileInfo(request).Length > 2 * 1024 * 1024)
            throw new InvalidDataException("Invalid encoder request size.");
        var index = JsonSerializer.Deserialize<ReplayIndex>(await File.ReadAllTextAsync(request))
            ?? throw new InvalidDataException("Invalid encoder request.");
        ReplayProject.Validate(index);
        await ReplayVideo.EncodeAsync(directory, index);
        var file = await StorageFile.GetFileFromPathAsync(Path.Combine(directory, ReplayProject.VideoName));
        var properties = await file.Properties.GetVideoPropertiesAsync();
        int audio = index.HasAudio ? (await MediaClip.CreateFromFileAsync(file)).EmbeddedAudioTracks.Count : 0;
        var result = new Result(properties.Width, properties.Height, properties.Duration.TotalMilliseconds, audio);
        File.WriteAllText(Path.Combine(directory, ResultName), JsonSerializer.Serialize(result));
    }
}
