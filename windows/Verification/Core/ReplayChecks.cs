using System.IO.Compression;
using System.Text.Json;
using KarimEldamatyWindows;

internal static class ReplayChecks
{
    internal static void Run(Action<string, Action> test)
    {
        test("Replay rejects duplicate and unexpected archive items", () => WithFixture((folder, index, document) =>
        {
            foreach (var name in new[] { "replay.json", "REPLAY.JSON", "../outside.txt", "frames/99999.jpg", "microphone.wav" })
            {
                var path = Path.Combine(folder, "invalid.velinreplay");
                ReplayProject.Save(path, folder, index, document);
                using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
                using (var writer = new StreamWriter(zip.CreateEntry(name).Open())) writer.Write("untrusted");
                Reject(() => { using var replay = new ReplayProject(path); });
            }
        }));
        test("Replay rejects malformed indexes, missing frames and invalid preview", () => WithFixture((folder, index, document) =>
        {
            foreach (var invalid in new[]
            {
                index with { FrameTimesMs = null! }, index with { FrameTimesMs = [0, 0] },
                index with { FrameTimesMs = [0, -1] }, index with { DurationMs = long.MaxValue },
                index with { HasAudio = true }, index with { FrameTimesMs = [0, 50] }
            })
            {
                var path = Path.Combine(folder, "invalid.velinreplay");
                ReplayProject.Save(path, folder, index, document);
                using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
                {
                    zip.GetEntry("replay.json")!.Delete();
                    using var entry = zip.CreateEntry("replay.json").Open();
                    JsonSerializer.Serialize(entry, invalid);
                }
                Reject(() => { using var replay = new ReplayProject(path); });
            }
            var preview = Path.Combine(folder, "empty-preview.velinreplay");
            ReplayProject.Save(preview, folder, index, document);
            using (var zip = ZipFile.Open(preview, ZipArchiveMode.Update)) zip.CreateEntry(ReplayProject.VideoName);
            Reject(() => { using var replay = new ReplayProject(preview); });
        }));
        test("Replay failed destination retains capture and retries with audio and board", () => WithFixture((folder, index, document) =>
        {
            var audio = Enumerable.Range(0, 100).Select(i => (byte)i).ToArray();
            File.WriteAllBytes(Path.Combine(folder, ReplayProject.AudioName), audio);
            index = index with { HasAudio = true, AudioOffsetMs = 5 };
            try { ReplayProject.Save(Path.Combine(folder, "missing", "lesson.velinreplay"), folder, index, document); }
            catch (DirectoryNotFoundException) { }
            if (!File.Exists(Path.Combine(folder, ReplayProject.FrameName(0)))) throw new Exception("Capture was deleted.");
            var destination = Path.Combine(folder, "retry.velinreplay");
            ReplayProject.Save(destination, folder, index, document);
            using var replay = new ReplayProject(destination);
            if (!replay.Index.HasAudio || replay.Index.AudioOffsetMs != 5 || replay.ReadBoard().Title != "Original lesson")
                throw new Exception("Replay metadata changed.");
            var exported = Path.Combine(folder, "copy.wav");
            replay.CopyAsset(ReplayProject.AudioName, exported);
            if (!File.ReadAllBytes(exported).SequenceEqual(audio)) throw new Exception("Audio bytes changed.");
            try { replay.CopyAsset("../outside.txt", exported); throw new Exception("Unexpected asset accepted."); }
            catch (ArgumentException) { }
        }));
        test("Replay invalid source preserves existing destination and creates no staging file", () => WithFixture((folder, index, document) =>
        {
            var destination = Path.Combine(folder, "kept.velinreplay");
            ReplayProject.Save(destination, folder, index, document);
            var original = File.ReadAllBytes(destination);
            File.WriteAllBytes(Path.Combine(folder, ReplayProject.FrameName(0)), new byte[2048 * 1024 + 1]);
            Reject(() => ReplayProject.Save(destination, folder, index, document));
            if (!File.ReadAllBytes(destination).SequenceEqual(original) || Directory.GetFiles(folder, "*.tmp").Length != 0)
                throw new Exception("Invalid capture damaged the saved replay.");
        }));
    }

    private static void WithFixture(Action<string, ReplayIndex, byte[]> check)
    {
        var folder = Path.Combine(Path.GetTempPath(), "Velin-Replay-Checks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "frames"));
        try
        {
            File.WriteAllBytes(Path.Combine(folder, ReplayProject.FrameName(0)), [0xff, 0xd8, 0xff, 0xd9]);
            check(folder, new ReplayIndex(1, 1280, 720, 100, [0], 0, false),
                BoardCodec.SerializeBytes(new Board { Title = "Original lesson" }));
        }
        finally { Directory.Delete(folder, true); }
    }

    private static void Reject(Action check)
    {
        try { check(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Invalid replay was accepted.");
    }
}
