using System.IO.Compression;
using System.Text.Json;

namespace KarimEldamatyWindows;

internal sealed record ReplayIndex(int Version, int Width, int Height, long DurationMs, long[] FrameTimesMs,
    long AudioOffsetMs, bool HasAudio);

internal sealed class ReplayProject : IDisposable
{
    internal const string Extension = ".velinreplay";
    internal const string VideoName = "preview.mp4";
    internal const string AudioName = "microphone.wav";
    internal const long MaximumDurationMs = 90 * 60 * 1000;
    internal const long MaximumFrameBytes = 768L * 1024 * 1024;
    internal const int MaximumFrames = 54_002;

    private const string IndexName = "replay.json";
    private const string BoardName = "board.engboard";
    private readonly ZipArchive archive;

    internal ReplayIndex Index { get; }
    internal string Title { get; }
    internal bool HasVideo => archive.GetEntry(VideoName) is { Length: > 0 };

    internal ReplayProject(string file)
    {
        Title = Path.GetFileNameWithoutExtension(file);
        archive = ZipFile.OpenRead(file);
        try
        {
            using var index = RequireEntry(IndexName, 2 * 1024 * 1024).Open();
            Index = JsonSerializer.Deserialize<ReplayIndex>(index) ?? throw new InvalidDataException("This replay has no index.");
            Validate(Index);
            long frameBytes = 0;
            for (int i = 0; i < Index.FrameTimesMs.Length; i++)
                frameBytes += RequireEntry(FrameName(i), 2048 * 1024).Length;
            if (frameBytes > MaximumFrameBytes) throw new InvalidDataException("Replay frames exceed the supported size.");
            if (Index.HasAudio) RequireEntry(AudioName, 768L * 1024 * 1024);
            RequireEntry(BoardName, BoardCodec.MaximumBytes);
        }
        catch
        {
            archive.Dispose();
            throw;
        }
    }

    internal static string FrameName(int number) => $"frames/{number:D5}.jpg";

    internal static void Save(string destination, string folder, ReplayIndex index, byte[] document)
    {
        Validate(index);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = ZipFile.Open(temporary, ZipArchiveMode.Create))
            {
                using (var entry = output.CreateEntry(IndexName).Open()) JsonSerializer.Serialize(entry, index);
                using (var entry = output.CreateEntry(BoardName, CompressionLevel.Fastest).Open()) entry.Write(document);
                for (int i = 0; i < index.FrameTimesMs.Length; i++)
                    output.CreateEntryFromFile(Path.Combine(folder, FrameName(i)), FrameName(i), CompressionLevel.NoCompression);
                if (index.HasAudio)
                    output.CreateEntryFromFile(Path.Combine(folder, AudioName), AudioName, CompressionLevel.Fastest);
                var video = Path.Combine(folder, VideoName);
                if (File.Exists(video) && new FileInfo(video).Length > 0)
                    output.CreateEntryFromFile(video, VideoName, CompressionLevel.NoCompression);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally { try { File.Delete(temporary); } catch (IOException) { } }
    }

    internal int GetFrameIndex(long milliseconds)
    {
        int at = Array.BinarySearch(Index.FrameTimesMs, milliseconds);
        return at >= 0 ? at : Math.Max(0, ~at - 1);
    }

    internal byte[] ReadFrame(int number) => ReadEntry(FrameName(number), 2048 * 1024);
    internal Board ReadBoard() => BoardCodec.Deserialize(ReadEntry(BoardName, BoardCodec.MaximumBytes));

    internal void CopyAsset(string name, string destination)
    {
        if (name is not (AudioName or VideoName)) throw new ArgumentException("Unsupported replay asset.");
        var entry = RequireEntry(name, 1536L * 1024 * 1024);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            entry.ExtractToFile(temporary);
            File.Move(temporary, destination, overwrite: true);
        }
        finally { try { File.Delete(temporary); } catch (IOException) { } }
    }

    private byte[] ReadEntry(string name, long maximum)
    {
        var entry = RequireEntry(name, maximum);
        var buffer = new byte[checked((int)entry.Length)];
        using var input = entry.Open();
        input.ReadExactly(buffer);
        return buffer;
    }

    private ZipArchiveEntry RequireEntry(string name, long maximum) =>
        archive.GetEntry(name) is { Length: > 0 } entry && entry.Length <= maximum ? entry :
            throw new InvalidDataException($"Missing or invalid replay item: {name}.");

    internal static void Validate(ReplayIndex index)
    {
        if (index.Version != 1 || index.Width < 2 || index.Width > 1280 || index.Height < 2 ||
            index.Height > 720 || index.Width % 2 != 0 || index.Height % 2 != 0 || index.DurationMs is < 1 or > MaximumDurationMs ||
            index.AudioOffsetMs < 0 || index.AudioOffsetMs > index.DurationMs || index.FrameTimesMs is not { Length: > 0 } frames ||
            frames.Length > MaximumFrames || frames[0] != 0 || frames[^1] > index.DurationMs)
            throw new InvalidDataException("Unsupported replay settings.");
        for (int i = 1; i < frames.Length; i++)
            if (frames[i] <= frames[i - 1]) throw new InvalidDataException("Replay frames are out of order.");
    }

    public void Dispose() => archive.Dispose();
}
