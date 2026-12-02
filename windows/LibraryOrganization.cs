using System.Text.Json;

namespace KarimEldamatyWindows;

/// <summary>Reads and writes the notebook library metadata used by Velin on macOS.</summary>
internal sealed class LibraryOrganization(string libraryPath)
{
    private const long Limit = 4 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private string FilePath => Path.Combine(libraryPath, ".notebook-organization.json");
    public List<FolderEntry> Folders { get; } = [];
    public HashSet<Guid> Favorites { get; } = [];
    public Dictionary<Guid, double> Opened { get; } = [];
    public List<LessonRecording> Recordings { get; } = [];
    public string? Error { get; private set; }
    private bool readable = true;

    public void Load()
    {
        if (!File.Exists(FilePath)) return;
        try
        {
            if (new FileInfo(FilePath).Length > Limit) throw new InvalidDataException("Library metadata is too large.");
            using var stream = File.OpenRead(FilePath);
            using var json = JsonDocument.Parse(stream);
            var root = json.RootElement;
            if (root.GetProperty("version").GetInt32() != 1) throw new InvalidDataException("Library metadata version is unsupported.");
            if (root.TryGetProperty("folders", out var folders))
                Folders.AddRange(folders.Deserialize<List<FolderEntry>>(JsonOptions) ?? []);
            if (root.TryGetProperty("favorites", out var favorites))
                Favorites.UnionWith(favorites.Deserialize<Guid[]>(JsonOptions) ?? []);
            if (root.TryGetProperty("recordings", out var recordings))
                Recordings.AddRange((recordings.Deserialize<List<LessonRecording>>(JsonOptions) ?? [])
                    .Where(entry => entry is not null && !string.IsNullOrWhiteSpace(entry.Folder) &&
                        !string.IsNullOrWhiteSpace(entry.Path) && Path.IsPathFullyQualified(entry.Path) &&
                        string.Equals(Path.GetExtension(entry.Path), ReplayProject.Extension, StringComparison.OrdinalIgnoreCase)));
            if (root.TryGetProperty("opened", out var opened))
            {
                var pairs = opened.EnumerateArray().ToArray();
                for (int i = 0; i + 1 < pairs.Length; i += 2)
                    if (pairs[i].TryGetGuid(out var id) && pairs[i + 1].TryGetDouble(out var timestamp) && double.IsFinite(timestamp))
                        Opened[id] = timestamp;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            readable = false;
            Error = "Velin couldn't open the saved folders and favourites. The original metadata is preserved.";
        }
    }

    public void Save()
    {
        if (!readable) return;
        var opened = new List<object>(Opened.Count * 2);
        foreach (var (id, timestamp) in Opened)
        {
            opened.Add(id);
            opened.Add(timestamp);
        }
        var temporary = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(libraryPath);
            var data = JsonSerializer.SerializeToUtf8Bytes(new { version = 1, folders = Folders, favorites = Favorites, opened, recordings = Recordings }, JsonOptions);
            if (data.Length > Limit) throw new InvalidDataException("Library metadata is too large.");
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(data);
                file.Flush(true);
            }
            File.Move(temporary, FilePath, true);
            Error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = "Velin couldn't save the latest folders and favourites.";
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    internal sealed record FolderEntry(string Path, string Color = "blue", string Symbol = "folder.fill");
    internal sealed record LessonRecording(string Path, string Folder);
}
