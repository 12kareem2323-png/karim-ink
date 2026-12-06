using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private CanvasRecording? recording;
    private Board? lessonRecordingBoard;
    private string? recordingDestination, lastLessonRecording;
    private bool recordingBusy, recordingDiscarding, includeLessonMicrophone;
    private readonly TextBlock recordingLabel = VelinChrome.Text("Record lesson", 12, bold: true);
    private readonly DispatcherTimer recordingBadgeTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private Button recordLessonButton = null!;

    internal bool IsLessonRecording => recording is not null;
    internal bool HasUnsavedLessonRecording => recording is { IsStopped: true };
    internal string? LessonRecordingCaptureDirectory => recording?.CaptureDirectory;

    private FrameworkElement BuildLessonRecordingControls()
    {
        var controls = VelinChrome.Row();
        controls.Margin = new Thickness(6, 0, 3, 0);
        var title = VelinChrome.Row();
        var dot = new System.Windows.Shapes.Ellipse
        {
            Fill = Brushes.IndianRed, Width = 8, Height = 8, Margin = new Thickness(1, 0, 7, 0)
        };
        title.Children.Add(dot);
        title.Children.Add(recordingLabel);
        recordLessonButton = VelinChrome.Button(title, "Record lesson",
            () => _ = ToggleLessonRecordingAsync(), "ActiveBrush");
        controls.Children.Add(recordLessonButton);
        var options = VelinChrome.Menu(null, null, "Lesson recording options", BuildRecordingMenu,
            background: "TileBrush");
        options.Padding = new Thickness(5, 4, 8, 4);
        controls.Children.Add(options);
        recordingBadgeTimer.Tick += (_, _) => RefreshRecordingControls();
        RefreshRecordingControls();
        return controls;
    }

    private void BuildRecordingMenu(ContextMenu menu)
    {
        if (!recordingBusy && recording is null)
        {
            var microphone = new MenuItem
            {
                Header = "Include microphone in next recording",
                IsCheckable = true,
                IsChecked = includeLessonMicrophone
            };
            microphone.Click += (_, _) =>
            {
                includeLessonMicrophone = microphone.IsChecked;
                RefreshRecordingControls();
            };
            menu.Items.Add(microphone);
        }
        else if (!recordingBusy)
        {
            if (recording is not { HasNoUsableFrames: true })
                UI.Menu(menu, HasUnsavedLessonRecording ? "Retry saving recording" : "Stop and save recording", () => _ = StopRecordingAsync());
            if (HasUnsavedLessonRecording)
            {
                if (recording is not { HasNoUsableFrames: true })
                    UI.Menu(menu, "Save recording as…", () => _ = SaveRecordingElsewhereAsync());
                UI.Menu(menu, "Discard unsaved recording…", () => _ = DiscardUnsavedLessonRecordingAsync());
            }
        }

        if (lastLessonRecording is { } saved && File.Exists(saved))
            UI.Menu(menu, "Open last recording", () => OpenReplay(saved));
        UI.Menu(menu, "Open a recording…", () => _ = ChooseReplayAsync());
        UI.Menu(menu, "OBS Studio controls…", ShowObsControls);
    }

    private async Task ToggleLessonRecordingAsync()
    {
        if (recordingBusy) return;
        if (recording is not null)
        {
            if (recording.HasNoUsableFrames)
            {
                await DiscardUnsavedLessonRecordingAsync();
                return;
            }
            await StopRecordingAsync();
            return;
        }

        var name = editing ? Session.Board.Title : libraryFolder is { } folder ? ShortFolder(folder) : "Velin";
        var picker = new SaveFileDialog
        {
            Filter = "Velin recording|*.velinreplay", DefaultExt = ReplayProject.Extension, AddExtension = true,
            FileName = UI.Safe(name) + " lesson.velinreplay"
        };
        if (picker.ShowDialog(this) != true) return;

        try { await StartLessonRecordingAsync(picker.FileName, includeLessonMicrophone); }
        catch (Exception error)
        {
            UI.Error(this, new InvalidOperationException(includeLessonMicrophone
                ? $"Recording could not start. Check Windows microphone permissions or turn off the microphone. {error.Message}"
                : error.Message, error));
        }
    }

    internal async Task StartLessonRecordingAsync(string destination, bool withAudio, CanvasRecording? capture = null)
    {
        if (recording is not null || recordingBusy) throw new InvalidOperationException("A recording is already active.");
        recordingBusy = true;
        RefreshRecordingControls();
        try
        {
            var current = capture ?? new CanvasRecording(() => editing ? Canvas : null, () => Canvas.VisualRevision);
            await current.StartAsync(withAudio);
            recording = current;
            recordingDestination = destination;
            lessonRecordingBoard = editing ? Session.Board : null;
            current.LimitReached += () => _ = StopRecordingAsync();
            recordingBadgeTimer.Start();
            UpdateEditorGlass();
            if (editing) Canvas.Focus();
        }
        finally
        {
            recordingBusy = false;
            RefreshRecordingControls();
        }
    }

    private void RefreshRecordingControls()
    {
        if (recordingBusy)
            recordingLabel.Text = recording is null ? "Starting…" : recordingDiscarding ? "Discarding…" : "Saving…";
        else if (recording is { HasNoUsableFrames: true })
            recordingLabel.Text = "Recording failed";
        else if (HasUnsavedLessonRecording)
            recordingLabel.Text = "Unsaved · Retry";
        else if (recording is { } current)
            recordingLabel.Text = "Stop  " + current.Elapsed.ToString(@"h\:mm\:ss") + (current.AudioActive ? " · Mic" : "");
        else
            recordingLabel.Text = includeLessonMicrophone ? "Record with mic" : "Record lesson";

        recordLessonButton.IsEnabled = !recordingBusy;
        string action = recording is null ? "Record lesson" : recording.HasNoUsableFrames ? "Discard unsaved recording" :
            HasUnsavedLessonRecording ? "Retry saving recording" : "Stop and save recording";
        if (AutomationProperties.GetName(recordLessonButton) != action)
            AutomationProperties.SetName(recordLessonButton, action);
        recordLessonButton.ToolTip = action + " (Ctrl+Shift+R)";
    }

    private async Task<bool> StopRecordingAsync()
    {
        if (recordingBusy) return false;
        if (recording is null) return true;
        try
        {
            var copies = await SaveLessonRecordingAsync();
            var status = copies.Video is null ? "Replay saved. Open the recording to watch it." : "Replay and MP4 saved.";
            if (copies.Audio is not null) status += " Microphone audio saved as WAV.";
            if (copies.VideoError is not null) status += " MP4 export was incomplete; the editable replay is safe.";
            SetStatus(status);
            return true;
        }
        catch (Exception error)
        {
            string recovery = recording is { HasNoUsableFrames: true }
                ? "No teaching frames were captured, so this lesson cannot be saved. " +
                    "Choose Discard unsaved recording… in recording options to release it and record again."
                : HasUnsavedLessonRecording
                ? "Recording is stopped but unsaved. Its frames, audio and original board are retained while Velin is open. " +
                    "Retry saving, or choose Save recording as… in recording options."
                : "Recording is still active. Try stopping it again.";
            SetStatus(recovery);
            UI.Error(this, new IOException(recovery + " " + error.Message, error));
            return false;
        }
    }

    internal async Task<bool> DiscardUnsavedLessonRecordingAsync(Func<bool>? confirm = null)
    {
        if (recordingBusy || recording is not { IsStopped: true } current) return false;
        bool approved = confirm?.Invoke() ?? MessageBox.Show(this,
            "Discard this unsaved lesson recording? Its temporary frames and microphone audio will be deleted. " +
            "Your notebook drawing and any previously saved replay will be kept.",
            "Discard unsaved recording", MessageBoxButton.YesNo, MessageBoxImage.Warning,
            MessageBoxResult.No) == MessageBoxResult.Yes;
        if (!approved) return false;
        recordingBusy = recordingDiscarding = true;
        recordingBadgeTimer.Stop();
        RefreshRecordingControls();
        try
        {
            await current.CancelAsync();
            recording = null;
            recordingDestination = null;
            lessonRecordingBoard = null;
            SetStatus("Unsaved lesson recording discarded. Your notebook drawing is unchanged.");
            return true;
        }
        catch (Exception error)
        {
            UI.Error(this, new IOException("The temporary recording could not be removed. Try discarding it again. " + error.Message, error));
            return false;
        }
        finally
        {
            recordingBusy = recordingDiscarding = false;
            UpdateEditorGlass();
            RefreshRecordingControls();
        }
    }

    private async Task SaveRecordingElsewhereAsync()
    {
        if (recordingBusy || !HasUnsavedLessonRecording) return;
        var picker = new SaveFileDialog
        {
            Filter = "Velin recording|*.velinreplay", DefaultExt = ReplayProject.Extension, AddExtension = true,
            FileName = Path.GetFileName(recordingDestination)
        };
        if (picker.ShowDialog(this) != true) return;
        recordingDestination = picker.FileName;
        await StopRecordingAsync();
    }

    internal async Task<(string? Video, string? Audio, ReplayEncoderProcess.Result? VideoInfo, string? VideoError)> SaveLessonRecordingAsync(string? saveAs = null)
    {
        if (recordingBusy || recording is not { } current || recordingDestination is not { } destination)
            throw new InvalidOperationException("There is no active lesson recording to save.");
        recordingBusy = true;
        if (saveAs is not null) recordingDestination = destination = saveAs;
        recordingBadgeTimer.Stop();
        RefreshRecordingControls();
        try
        {
            Board? snapshot = null;
            if (!current.IsStopped)
            {
                Canvas.FinishStroke();
                var source = editing ? Session.Board : lessonRecordingBoard;
                snapshot = source is null
                    ? new Board { Title = Path.GetFileNameWithoutExtension(destination) }
                    : BoardCodec.Clone(source);
                snapshot.Notes = "";
                snapshot.NotionURL = "";
                snapshot.WhiteboardURL = "";
            }
            var copies = await current.StopAsync(destination, snapshot);
            lastLessonRecording = destination;
            recording = null;
            recordingDestination = null;
            lessonRecordingBoard = null;
            return copies;
        }
        finally
        {
            recordingBusy = false;
            if (recording is { IsStopped: false }) recordingBadgeTimer.Start();
            UpdateEditorGlass();
            RefreshRecordingControls();
        }
    }

    private async Task ChooseReplayAsync()
    {
        var picker = new OpenFileDialog { Filter = "Velin recording|*.velinreplay" };
        if (picker.ShowDialog(this) == true) await OpenArgumentAsync(picker.FileName);
    }

    private void OpenReplay(string path) => ShowWindow(new ReplayWindow(path, async board =>
    {
        if (!await SaveBeforeLeavingAsync()) return;
        board.Id = Guid.NewGuid();
        board.Title += " · recording copy";
        board.Created = board.Modified = SwiftDate.Now;
        if (!await Store.SaveAsync(board)) throw new IOException(Store.Error);
        await OpenBoardAsync(board);
    }));

    private async Task<bool> FinishRecordingBeforeLeavingAsync()
    {
        if (recordingBusy) return false;
        if (recording is { HasNoUsableFrames: true }) return await DiscardUnsavedLessonRecordingAsync();
        return recording is null || await StopRecordingAsync();
    }
}
