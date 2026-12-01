using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KarimEldamatyWindows;

internal sealed class ReplayWindow : Window
{
    private readonly ReplayProject project;
    private readonly string audioPath = Path.Combine(Path.GetTempPath(), $"Velin-Replay-Audio-{Guid.NewGuid():N}.wav");
    private readonly Image drawing = new() { Stretch = Stretch.Uniform };
    private readonly MediaElement audio = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual };
    private readonly Stopwatch stopwatch = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly Slider time;
    private readonly TextBlock timeLabel = UI.Text("");
    private long start;
    private int currentFrame = -1;
    private bool updatingSlider, audioPlaying;
    private readonly Button play;

    public ReplayWindow(string path, Func<Board, Task> editCopy)
    {
        Title = "Replay · " + Path.GetFileNameWithoutExtension(path);
        Width = 970;
        Height = 670;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ScreenFit.Track(this, 460, 330);
        project = new ReplayProject(path);
        time = new Slider { Minimum = 0, Maximum = project.Index.DurationMs, Margin = new Thickness(14, 7, 14, 4) };
        System.Windows.Automation.AutomationProperties.SetName(time, "Replay position");
        var content = new DockPanel { Margin = new Thickness(12) };
        var controls = new WrapPanel();
        play = UI.Button("Play", TogglePlayback);
        controls.Children.Add(play);
        controls.Children.Add(timeLabel);
        if (project.HasVideo) controls.Children.Add(UI.Button("Save MP4…", () => SaveAsset(ReplayProject.VideoName, ".mp4", "MP4 video")));
        if (project.Index.HasAudio) controls.Children.Add(UI.Button("Save audio…", () => SaveAsset(ReplayProject.AudioName, ".wav", "WAV audio")));
        var edit = UI.Button("Open editable drawing", () => { });
        edit.Click += async (_, _) =>
        {
            try
            {
                Pause();
                var board = project.ReadBoard();
                Close();
                await editCopy(board);
            }
            catch (Exception error) { UI.Error(this, error); }
        };
        controls.Children.Add(edit);
        var footer = new StackPanel();
        footer.Children.Add(time);
        footer.Children.Add(controls);
        DockPanel.SetDock(footer, Dock.Bottom);
        content.Children.Add(footer);
        var screen = new Grid();
        screen.Children.Add(drawing);
        audio.Width = audio.Height = 1;
        screen.Children.Add(audio);
        content.Children.Add(screen);

        try { ShowFrame(0); }
        catch { project.Dispose(); throw; }
        Content = content;
        Loaded += (_, _) =>
        {
            if (!project.Index.HasAudio) return;
            try
            {
                project.CopyAsset(ReplayProject.AudioName, audioPath);
                audio.Source = new Uri(audioPath);
                audio.Pause();
            }
            catch (Exception error) { UI.Error(this, error); }
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            audio.Close();
            project.Dispose();
            try { File.Delete(audioPath); } catch (IOException) { }
        };
        audio.MediaFailed += (_, _) => { audioPlaying = false; timeLabel.ToolTip = "Windows could not play the audio track."; };
        time.ValueChanged += (_, _) =>
        {
            if (updatingSlider) return;
            start = (long)time.Value;
            if (stopwatch.IsRunning) stopwatch.Restart();
            audioPlaying = false;
            audio.Pause();
            Refresh();
        };
        timer.Tick += (_, _) => Refresh();
        UpdateLabel(0);
    }

    private void TogglePlayback()
    {
        if (stopwatch.IsRunning) { Pause(); return; }
        if (start >= project.Index.DurationMs) start = 0;
        stopwatch.Restart();
        timer.Start();
        play.Content = "Pause";
        Refresh();
    }

    private void Pause()
    {
        start = Math.Min(project.Index.DurationMs, start + stopwatch.ElapsedMilliseconds);
        stopwatch.Reset();
        timer.Stop();
        audio.Pause();
        audioPlaying = false;
        play.Content = "Play";
    }

    private void Refresh()
    {
        long elapsed = Math.Min(project.Index.DurationMs, start + stopwatch.ElapsedMilliseconds);
        try
        {
            ShowFrame(elapsed);
            UpdateLabel(elapsed);
            if (audio.Source is not null && !audioPlaying && stopwatch.IsRunning && elapsed >= project.Index.AudioOffsetMs)
            {
                audio.Position = TimeSpan.FromMilliseconds(elapsed - project.Index.AudioOffsetMs);
                audio.Play();
                audioPlaying = true;
            }
            if (elapsed >= project.Index.DurationMs && stopwatch.IsRunning) Pause();
        }
        catch (Exception error)
        {
            Pause();
            UI.Error(this, error);
        }
    }

    private void ShowFrame(long elapsed)
    {
        int frame = project.GetFrameIndex(elapsed);
        if (frame == currentFrame) return;
        using var bytes = new MemoryStream(project.ReadFrame(frame));
        var bitmap = BitmapFrame.Create(bytes, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        if (bitmap.PixelWidth != project.Index.Width || bitmap.PixelHeight != project.Index.Height)
            throw new InvalidDataException("A replay frame does not match the project size.");
        drawing.Source = bitmap;
        currentFrame = frame;
    }

    private void UpdateLabel(long elapsed)
    {
        updatingSlider = true;
        time.Value = elapsed;
        updatingSlider = false;
        timeLabel.Text = $"{TimeSpan.FromMilliseconds(elapsed):h\\:mm\\:ss} / {TimeSpan.FromMilliseconds(project.Index.DurationMs):h\\:mm\\:ss}";
    }

    private void SaveAsset(string asset, string extension, string format)
    {
        var dialog = new SaveFileDialog { FileName = project.Title + extension, Filter = $"{format}|*{extension}" };
        if (dialog.ShowDialog(this) == true) project.CopyAsset(asset, dialog.FileName);
    }
}
