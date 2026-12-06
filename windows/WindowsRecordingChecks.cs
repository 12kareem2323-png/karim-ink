using System.Diagnostics;
using System.Text.Json;

namespace KarimEldamatyWindows;

internal static class WindowsRecordingChecks
{
    internal static async Task DiscardFailedCaptureAsync(MainWindow window, string output)
    {
        var destination = Path.Combine(output, "failed-capture-must-not-save.velinreplay");
        var originalBoard = BoardCodec.Serialize(window.Session.Board);
        var failedCapture = new CanvasRecording(() => window.Canvas, () => window.Canvas.VisualRevision, (_, path) =>
        {
            File.WriteAllBytes(path, [0xff, 0xd8]);
            throw new IOException("Synthetic first-frame write failure");
        });
        await window.StartLessonRecordingAsync(destination, withAudio: false, capture: failedCapture);
        var directory = failedCapture.CaptureDirectory;
        try
        {
            // Stop immediately, before the recording-limit event can open an error dialog.
            try { await window.SaveLessonRecordingAsync(); }
            catch (IOException error) when (error.Message.Contains("No teaching frames were captured", StringComparison.Ordinal)) { }
            if (!window.HasUnsavedLessonRecording || !failedCapture.HasNoUsableFrames || !Directory.Exists(directory) || File.Exists(destination))
                throw new InvalidOperationException("A first-frame failure was not retained as an explicit failed capture.");
            if (await window.DiscardUnsavedLessonRecordingAsync(() => false) || !window.IsLessonRecording || !Directory.Exists(directory))
                throw new InvalidOperationException("Declining discard changed the stopped capture.");
            if (!await window.DiscardUnsavedLessonRecordingAsync(() => true) || window.IsLessonRecording ||
                window.HasUnsavedLessonRecording || Directory.Exists(directory) || File.Exists(destination))
                throw new InvalidOperationException("Explicit discard did not release the failed capture and temporary files.");
            if (BoardCodec.Serialize(window.Session.Board) != originalBoard)
                throw new InvalidOperationException("Discarding a failed recording changed the notebook drawing.");
            File.WriteAllText(Path.Combine(output, "recording-failed-capture-discard.json"), JsonSerializer.Serialize(new
            {
                firstFrameWriteFailure = true, declinedDiscardRetainsCapture = true,
                confirmedDiscardClearsCapture = true, notebookUnchanged = true
            }));
        }
        finally
        {
            if (window.HasUnsavedLessonRecording) await window.DiscardUnsavedLessonRecordingAsync(() => true);
        }
    }

    internal static async Task RetryAsync(MainWindow window, string output)
    {
        var board = new Board
        {
            Title = "Frozen recording retry", Notes = "PRIVATE NOTE", NotionURL = "https://example.test/private",
            WhiteboardURL = "https://example.test/board", Width = 1000, Height = 700
        };
        board.Elements.Add(new() { Kind = "text", Text = "Original lesson", Points = [new(100, 100)] });
        if (!await window.Store.SaveAsync(board)) throw new IOException(window.Store.Error);
        await window.OpenBoardAsync(board);
        var missing = Path.Combine(output, "missing-" + Guid.NewGuid().ToString("N"), "lesson.velinreplay");
        var destination = Path.Combine(output, "recording-retry.velinreplay");
        await window.StartLessonRecordingAsync(missing, withAudio: false);
        var captureDirectory = window.LessonRecordingCaptureDirectory!;
        try
        {
            await Task.Delay(150);
            await ExpectSaveFailureAsync(() => window.SaveLessonRecordingAsync());
            if (!window.IsLessonRecording || !window.HasUnsavedLessonRecording || !Directory.Exists(captureDirectory))
                throw new InvalidOperationException("A failed save discarded the stopped lesson.");
            var frames = Directory.GetFiles(Path.Combine(captureDirectory, "frames"))
                .ToDictionary(path => Path.GetFileName(path)!, File.ReadAllBytes);
            window.Session.AddText("Later edits must stay out of the recording", 100, 220, 24);
            await Task.Delay(200);
            // An existing directory is also an invalid file destination, even for an administrator.
            await ExpectSaveFailureAsync(() => window.SaveLessonRecordingAsync(output));
            foreach (var frame in frames)
                if (!File.ReadAllBytes(Path.Combine(captureDirectory, "frames", frame.Key!)).SequenceEqual(frame.Value))
                    throw new InvalidOperationException("Retry changed a frozen teaching frame.");
            await window.SaveLessonRecordingAsync(destination);
            if (window.IsLessonRecording || window.HasUnsavedLessonRecording || Directory.Exists(captureDirectory))
                throw new InvalidOperationException("Successful save did not clear recording state and temporary capture.");
            using var replay = new ReplayProject(destination);
            var saved = replay.ReadBoard();
            if (saved.Elements.Count != 1 || saved.Elements[0].Text != "Original lesson" || saved.Notes.Length != 0 ||
                saved.NotionURL.Length != 0 || saved.WhiteboardURL.Length != 0 || replay.Index.HasAudio)
                throw new InvalidOperationException("Retry changed the original editable lesson or leaked private metadata.");
            File.WriteAllText(Path.Combine(output, "recording-retry-result.json"), JsonSerializer.Serialize(new
            {
                failedDestinations = 2, originalBoardPreserved = true, frozenFrames = frames.Count,
                temporaryCaptureRemovedAfterSuccess = true, replay.Index.DurationMs
            }));
        }
        finally
        {
            if (window.IsLessonRecording) await window.SaveLessonRecordingAsync(destination);
        }
    }

    internal static async Task FrozenAudioRetryAsync(string output)
    {
        var folder = Path.Combine(output, "synthetic-frozen-audio-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "frames"));
        try
        {
            using var fixture = new ReplayProject(Path.Combine(output, "recording-retry.velinreplay"));
            File.WriteAllBytes(Path.Combine(folder, ReplayProject.FrameName(0)), fixture.ReadFrame(0));
            var audio = CreateSilentWav();
            File.WriteAllBytes(Path.Combine(folder, ReplayProject.AudioName), audio);
            var original = new Board { Title = "Original audio lesson" };
            var document = BoardCodec.SerializeBytes(original);
            var times = new long[] { 0 };
            var capture = new StoppedLessonCapture(folder, new ReplayIndex(1, 1280, 720, 200, times, 0, true), document);
            // Mutating caller-owned buffers must not mutate the stopped capture.
            times[0] = 100;
            Array.Clear(document);
            int encoderCalls = 0;
            bool checkpointObserved = false;
            var destination = Path.Combine(output, "audio-retry.velinreplay");
            Task<ReplayEncoderProcess.Result> UnavailableEncoder(string _, ReplayIndex index)
            {
                encoderCalls++;
                using var checkpoint = new ReplayProject(destination);
                if (!checkpoint.Index.HasAudio || checkpoint.Index.FrameTimesMs[0] != 0 ||
                    checkpoint.ReadBoard().Title != original.Title || !index.HasAudio)
                    throw new InvalidOperationException("The editable replay was not safely committed before encoding.");
                checkpointObserved = true;
                throw new TimeoutException("Synthetic encoder timeout");
            }
            await ExpectSaveFailureAsync(() => capture.SaveAsync(
                Path.Combine(folder, "missing", "lesson.velinreplay"), UnavailableEncoder));
            if (encoderCalls != 0 || !File.ReadAllBytes(Path.Combine(folder, ReplayProject.AudioName)).SequenceEqual(audio))
                throw new InvalidOperationException("A failed destination consumed microphone audio or started the encoder.");
            var result = await capture.SaveAsync(destination, UnavailableEncoder);
            using var replay = new ReplayProject(destination);
            if (!replay.Index.HasAudio || replay.HasVideo || result.Audio is null || result.VideoError is null || encoderCalls != 1 || !checkpointObserved ||
                !File.ReadAllBytes(result.Audio).SequenceEqual(audio) || replay.ReadBoard().Title != original.Title)
                throw new InvalidOperationException("Encoder failure lost the frozen audio lesson or its playable checkpoint.");
            if (Directory.GetFiles(output, "audio-retry.velinreplay.*.tmp").Length != 0)
                throw new InvalidOperationException("Recording save left an unfinished destination file.");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    internal static async Task EncoderTimeoutAsync()
    {
        // Fixed, local child process: no microphone, network endpoint or live credential is used.
        var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
        };
        start.ArgumentList.Add("/d");
        start.ArgumentList.Add("/c");
        start.ArgumentList.Add("ping -n 30 127.0.0.1 > nul");
        using var worker = Process.Start(start) ?? throw new InvalidOperationException("Cannot launch timeout test.");
        try
        {
            try
            {
                await ReplayEncoderProcess.WaitForExitAsync(worker, TimeSpan.FromMilliseconds(100));
                throw new InvalidOperationException("The encoder timeout was not enforced.");
            }
            catch (TimeoutException) { }
            if (!worker.HasExited) throw new InvalidOperationException("Timed-out encoder process survived.");
        }
        finally { if (!worker.HasExited) worker.Kill(entireProcessTree: true); }
    }

    private static async Task ExpectSaveFailureAsync(Func<Task> save)
    {
        try { await save(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return; }
        throw new InvalidOperationException("An invalid recording destination unexpectedly succeeded.");
    }

    private static byte[] CreateSilentWav()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            const int rate = 48000, samples = 9600, bytes = samples * sizeof(short);
            writer.Write("RIFF"u8); writer.Write(36 + bytes); writer.Write("WAVEfmt "u8); writer.Write(16);
            writer.Write((short)1); writer.Write((short)1); writer.Write(rate); writer.Write(rate * sizeof(short));
            writer.Write((short)sizeof(short)); writer.Write((short)16); writer.Write("data"u8); writer.Write(bytes);
            writer.Write(new byte[bytes]);
        }
        return stream.ToArray();
    }
}
