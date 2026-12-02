using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private CanvasRecording? recording;
    private string? recordingDestination;
    private string? recordingFolder;
    private bool recordingBusy;
    private readonly TextBlock recordingLabel = VelinChrome.Text("Record lesson", 12, bold: true);
    private readonly DispatcherTimer recordingBadgeTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private Button recordingButton = null!;

    private Button BuildLessonRecordingButton()
    {
        var caption = VelinChrome.Row();
        var dot = new System.Windows.Shapes.Ellipse
        {
            Width = 7, Height = 7, Fill = Brushes.IndianRed, Margin = new Thickness(0, 0, 7, 0)
        };
        caption.Children.Add(dot);
        caption.Children.Add(recordingLabel);
        recordingButton = VelinChrome.Button(caption, "Record lesson", OpenLessonRecordingControl, "TileBrush");
        recordingBadgeTimer.Tick += (_, _) => UpdateLessonRecordingControl();
        UpdateLessonRecordingControl();
        return recordingButton;
    }

    private void OpenLessonRecordingControl()
    {
        if (recordingBusy) return;
        if (recording is not null)
        {
            _ = StopRecordingAsync();
            return;
        }

        var menu = new ContextMenu { PlacementTarget = recordingButton, Placement = PlacementMode.Bottom };
        UI.Menu(menu, "Record lesson without microphone…", () => _ = PickLessonRecordingAsync(false));
        UI.Menu(menu, "Record lesson with microphone…", () => _ = PickLessonRecordingAsync(true));
        UI.Menu(menu, "Control OBS Studio…", () => ShowWindow(new ObsRecordingWindow()));
        menu.Items.Add(new Separator());
        UI.Menu(menu, "Open a lesson recording…", () => _ = ChooseReplayAsync());
        recordingButton.ContextMenu = menu;
        menu.IsOpen = true;
    }

    private async Task PickLessonRecordingAsync(bool withAudio)
    {
        var folder = editing ? Session.Board.Folder : libraryFolder ?? "General";
        var name = editing ? Session.Board.Title : libraryFolder is null ? "Velin lesson" : ShortFolder(libraryFolder);
        var picker = new SaveFileDialog
        {
            Filter = "Velin recording|*.velinreplay", DefaultExt = ReplayProject.Extension, AddExtension = true,
            FileName = $"{UI.Safe(name)} {DateTime.Now:yyyy-MM-dd HHmmss}.velinreplay"
        };
        if (picker.ShowDialog(this) != true) return;
        try { await StartLessonRecordingAsync(picker.FileName, folder, withAudio); }
        catch (Exception error)
        {
            UI.Error(this, new InvalidOperationException(withAudio
                ? $"Recording could not start. Check Windows microphone permissions or record without a microphone. {error.Message}"
                : error.Message, error));
        }
    }

    internal async Task StartLessonRecordingAsync(string destination, string folder, bool withAudio)
    {
        if (recording is not null || recordingBusy) throw new InvalidOperationException("A recording is already open.");
        recordingBusy = true;
        UpdateLessonRecordingControl();
        try
        {
            var current = new CanvasRecording(Canvas, () => Canvas.VisualRevision);
            await current.StartAsync(withAudio);
            recording = current;
            recordingDestination = destination;
            recordingFolder = folder;
            current.LimitReached += OnRecordingLimit;
            recordingBadgeTimer.Start();
            UpdateEditorGlass();
            if (editing) Canvas.Focus();
        }
        finally
        {
            recordingBusy = false;
            UpdateLessonRecordingControl();
        }
    }

    private void OnRecordingLimit()
    {
        SetStatus("The recording reached its limit. Saving the captured lesson…");
        _ = StopRecordingAsync();
    }

    private void UpdateLessonRecordingControl()
    {
        recordingLabel.Text = recordingBusy ? recording is null ? "Starting…" : "Saving…" :
            recording is { } current
                ? $"Stop & save {current.Elapsed:h\\:mm\\:ss}" + (current.AudioActive ? " · Mic" : "")
                : "Record lesson";
        recordingButton.IsEnabled = !recordingBusy;
        AutomationProperties.SetName(recordingButton, recordingLabel.Text);
        recordingButton.ToolTip = recording is null
            ? "Record across boards, PDFs and slides · Ctrl+Shift+R"
            : "Stop and save this lesson · Ctrl+Shift+R";
    }

    internal async Task<bool> StopRecordingAsync()
    {
        if (recordingBusy) return false;
        if (recording is not { } current || recordingDestination is not { } destination) return true;
        recordingBusy = true;
        recordingBadgeTimer.Stop();
        current.LimitReached -= OnRecordingLimit;
        UpdateLessonRecordingControl();
        try
        {
            Canvas.FinishStroke();
            var snapshot = BoardCodec.Clone(Session.Board);
            snapshot.Notes = "";
            snapshot.NotionURL = "";
            snapshot.WhiteboardURL = "";
            var copies = await current.StopAsync(destination, snapshot);
            RememberLessonRecording(destination, recordingFolder ?? "General");
            var status = copies.Video is null ? "Lesson replay saved." : "Lesson replay and MP4 saved.";
            if (copies.Audio is not null) status += " Microphone audio saved as WAV.";
            SetStatus(status);
            return true;
        }
        catch (Exception error)
        {
            await current.CancelAsync();
            UI.Error(this, error);
            return false;
        }
        finally
        {
            recording = null;
            recordingDestination = recordingFolder = null;
            recordingBusy = false;
            UpdateEditorGlass();
            UpdateLessonRecordingControl();
        }
    }

    private void RememberLessonRecording(string destination, string folder)
    {
        var path = Path.GetFullPath(destination);
        organization.Recordings.RemoveAll(item => string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase));
        organization.Recordings.Insert(0, new(path, folder));
        organization.Save();
        if (!editing) RenderLibrary();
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
        return recording is null || await StopRecordingAsync();
    }
}
