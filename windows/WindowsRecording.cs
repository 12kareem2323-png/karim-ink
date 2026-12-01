using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private CanvasRecording? recording;
    private string? recordingDestination;
    private bool recordingBusy;
    private readonly TextBlock recordingLabel = new()
    {
        Visibility = Visibility.Collapsed, Foreground = Brushes.IndianRed, FontWeight = FontWeights.SemiBold,
        FontSize = 12, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center
    };
    private readonly DispatcherTimer recordingBadgeTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private Button recordingBadge = null!;

    private Button BuildRecordingBadge()
    {
        recordingLabel.Visibility = Visibility.Visible;
        recordingBadge = VelinChrome.Button(recordingLabel, "Stop and save recording", () => _ = StopRecordingAsync(), "TileBrush");
        recordingBadge.HorizontalAlignment = HorizontalAlignment.Right;
        recordingBadge.VerticalAlignment = VerticalAlignment.Top;
        recordingBadge.Margin = new Thickness(0, 55, 12, 0);
        recordingBadge.Visibility = Visibility.Collapsed;
        return recordingBadge;
    }

    private void BuildRecordingMenu(ContextMenu menu)
    {
        if (recordingBusy)
        {
            menu.Items.Add(new MenuItem { Header = "Preparing recording…", IsEnabled = false });
            return;
        }
        if (recording is not null)
        {
            UI.Menu(menu, "Stop and save recording", () => _ = StopRecordingAsync());
            return;
        }
        UI.Menu(menu, "Record canvas", () => _ = StartRecordingAsync(false));
        UI.Menu(menu, "Record canvas and microphone", () => _ = StartRecordingAsync(true));
        UI.Menu(menu, "Open a recording…", () => _ = ChooseReplayAsync());
    }

    private async Task StartRecordingAsync(bool withAudio)
    {
        if (!editing || recording is not null || recordingBusy) return;
        var picker = new SaveFileDialog
        {
            Filter = "Velin recording|*.velinreplay", DefaultExt = ReplayProject.Extension, AddExtension = true,
            FileName = UI.Safe(Session.Board.Title) + " recording.velinreplay"
        };
        if (picker.ShowDialog(this) != true) return;

        recordingBusy = true;
        try
        {
            var current = new CanvasRecording(Canvas, () => Canvas.VisualRevision);
            await current.StartAsync(withAudio);
            recording = current;
            recordingDestination = picker.FileName;
            current.LimitReached += () => _ = StopRecordingAsync();
            recordingBadgeTimer.Tick += UpdateRecordingBadge;
            recordingBadgeTimer.Start();
            UpdateRecordingBadge(null, EventArgs.Empty);
            recordingBadge.Visibility = Visibility.Visible;
            UpdateEditorGlass();
            Canvas.Focus();
        }
        catch (Exception error)
        {
            UI.Error(this, new InvalidOperationException(withAudio
                ? $"Recording could not start. Check Windows microphone permissions or choose Record canvas. {error.Message}"
                : error.Message, error));
        }
        finally { recordingBusy = false; }
    }

    private void UpdateRecordingBadge(object? sender, EventArgs args)
    {
        if (recording is { } current)
            recordingLabel.Text = $"● REC {current.Elapsed:h\\:mm\\:ss}" + (current.AudioActive ? " · Mic" : "");
    }

    private async Task<bool> StopRecordingAsync()
    {
        if (recordingBusy) return false;
        if (recording is not { } current || recordingDestination is not { } destination) return true;
        recordingBusy = true;
        recordingBadgeTimer.Stop();
        recordingBadgeTimer.Tick -= UpdateRecordingBadge;
        recordingLabel.Text = "Saving recording…";
        Canvas.FinishStroke();
        var snapshot = BoardCodec.Clone(Session.Board);
        snapshot.Notes = "";
        snapshot.NotionURL = "";
        snapshot.WhiteboardURL = "";
        try
        {
            var copies = await current.StopAsync(destination, snapshot);
            var status = copies.Video is null ? "Replay saved. Open Recording to watch it." : "Replay and MP4 saved.";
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
            recordingDestination = null;
            recordingBadge.Visibility = Visibility.Collapsed;
            UpdateEditorGlass();
            recordingBusy = false;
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
        return recording is null || await StopRecordingAsync();
    }
}
