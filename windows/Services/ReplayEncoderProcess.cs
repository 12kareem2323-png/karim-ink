using System.Diagnostics;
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

    internal static async Task<Result> EncodeAsync(string folder, ReplayIndex index)
    {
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
        var errors = worker.StandardError.ReadToEndAsync();
        await worker.WaitForExitAsync();
        string error = (await errors).Trim();
        if (worker.ExitCode != 0)
        {
            File.Delete(Path.Combine(folder, ReplayProject.VideoName));
            throw new IOException(error.Length > 0 ? error : $"The video encoder exited with code {worker.ExitCode}.");
        }
        var json = File.ReadAllText(Path.Combine(folder, ResultName));
        return JsonSerializer.Deserialize<Result>(json) ?? throw new InvalidDataException("The video encoder returned no result.");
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
