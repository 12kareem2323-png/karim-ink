using System.Globalization;
using System.Net.WebSockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace KarimEldamatyWindows;

internal sealed class ObsRecordingWindow : Window
{
    private readonly TextBox port = new() { Text = "4455", Width = 86, MaxLength = 5, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly PasswordBox password = new() { MaxLength = 512 };
    private readonly TextBlock status = UI.Text("Connect to check whether OBS is recording.", 12, true);
    private readonly WrapPanel actions = new();
    private readonly CancellationTokenSource lifetime = new();

    internal ObsRecordingWindow()
    {
        Title = "OBS Studio recording";
        Width = 490;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ScreenFit.Track(this, 375, 330);
        var form = new StackPanel { Margin = new Thickness(14) };
        form.Children.Add(UI.Text("Record with OBS Studio", 20));
        form.Children.Add(UI.Text("In OBS, enable the server under Tools → WebSocket Server Settings. In your OBS scene, add Window Capture for Velin and use your usual microphone source.", 12));
        form.Children.Add(UI.Text("Local server port", 12));
        AutomationProperties.SetName(port, "OBS server port");
        form.Children.Add(port);
        form.Children.Add(UI.Text("OBS WebSocket password", 12));
        AutomationProperties.SetName(password, "OBS WebSocket password");
        form.Children.Add(password);
        actions.Children.Add(UI.Button("Check connection", () => _ = ControlAsync(ObsRecorder.Action.Check)));
        actions.Children.Add(UI.Button("Start recording", () => _ = ControlAsync(ObsRecorder.Action.Start)));
        actions.Children.Add(UI.Button("Stop recording", () => _ = ControlAsync(ObsRecorder.Action.Stop)));
        form.Children.Add(actions);
        form.Children.Add(status);
        Content = new ScrollViewer { Content = UI.Card(form, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Closed += (_, _) => { password.Clear(); lifetime.Cancel(); };
    }

    private async Task ControlAsync(ObsRecorder.Action action)
    {
        if (!int.TryParse(port.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number is < 1 or > 65535)
        {
            status.Text = "Enter the local port shown in OBS.";
            return;
        }
        actions.IsEnabled = false;
        status.Text = "Connecting to OBS…";
        try
        {
            var result = await ObsRecorder.ControlAsync(number, password.Password, action, lifetime.Token);
            status.Text = result.Active ? "OBS is recording its current scene." :
                result.OutputPath is { } path ? $"OBS saved the recording to {path}" : "Connected. OBS is ready to record.";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception error) when (error is WebSocketException or OperationCanceledException or HttpRequestException)
        {
            status.Text = "Could not reach OBS. Check that it is running and the local WebSocket server and port are correct.";
        }
        catch (Exception error) when (error is InvalidOperationException or IOException or JsonException or KeyNotFoundException)
        {
            status.Text = error.Message;
        }
        finally { actions.IsEnabled = true; }
    }
}
