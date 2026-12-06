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
    private const long MaximumAudioBytes = 768L * 1024 * 1024;
    private const long MaximumVideoBytes = 1536L * 1024 * 1024;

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
            if (archive.Entries.Count > MaximumFrames + 4)
                throw new InvalidDataException("This replay contains too many items.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in archive.Entries)
                if (!names.Add(entry.FullName))
                    throw new InvalidDataException("This replay contains duplicate items.");
            using var index = RequireEntry(IndexName, 2 * 1024 * 1024).Open();
            Index = JsonSerializer.Deserialize<ReplayIndex>(index) ?? throw new InvalidDataException("This replay has no index.");
            Validate(Index);
            var allowed = new HashSet<string>(StringComparer.Ordinal) { IndexName, BoardName, VideoName };
            if (Index.HasAudio) allowed.Add(AudioName);
            long frameBytes = 0;
            for (int i = 0; i < Index.FrameTimesMs.Length; i++)
            {
                allowed.Add(FrameName(i));
                frameBytes += RequireEntry(FrameName(i), 2048 * 1024).Length;
            }
            if (archive.Entries.Any(entry => !allowed.Contains(entry.FullName)))
                throw new InvalidDataException("This replay contains unsupported items.");
            if (frameBytes > MaximumFrameBytes) throw new InvalidDataException("Replay frames exceed the supported size.");
            if (Index.HasAudio) RequireEntry(AudioName, MaximumAudioBytes);
            if (archive.GetEntry(VideoName) is not null) RequireEntry(VideoName, MaximumVideoBytes);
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
        if (document.Length is 0 || document.Length > BoardCodec.MaximumBytes)
            throw new InvalidDataException("The replay drawing exceeds the supported size.");
        long frameBytes = 0;
        for (int i = 0; i < index.FrameTimesMs.Length; i++)
            frameBytes += ValidateSource(Path.Combine(folder, FrameName(i)), 2048 * 1024);
        if (frameBytes > MaximumFrameBytes) throw new InvalidDataException("Replay frames exceed the supported size.");
        if (index.HasAudio) ValidateSource(Path.Combine(folder, AudioName), MaximumAudioBytes);
        var video = Path.Combine(folder, VideoName);
        if (File.Exists(video)) ValidateSource(video, MaximumVideoBytes);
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
                if (File.Exists(video) && new FileInfo(video).Length > 0)
                    output.CreateEntryFromFile(video, VideoName, CompressionLevel.NoCompression);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally { DeleteStaging(temporary); }
    }

    private static long ValidateSource(string path, long maximum)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length is 0 || file.Length > maximum)
            throw new InvalidDataException($"Missing or invalid recording item: {Path.GetFileName(path)}.");
        return file.Length;
    }

    private static void DeleteStaging(string path)
    {
        try { File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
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
        finally { DeleteStaging(temporary); }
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
