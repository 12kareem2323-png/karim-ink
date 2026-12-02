using System.Net.WebSockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private Window? obsControls;

    private void ShowObsControls()
    {
        if (obsControls != null)
        {
            obsControls.Activate();
            return;
        }

        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(UI.Text("Record with OBS Studio", 19));
        panel.Children.Add(UI.Text(
            "In OBS, add Window Capture for Velin. Use Display Capture if the lesson switches between Velin and PowerPoint. " +
            "Check your microphone source in OBS.", 12));
        panel.Children.Add(UI.Button("OBS capture setup…",
            () => ServiceUI.OpenWeb("https://obsproject.com/kb/window-capture-sources")));
        panel.Children.Add(UI.Text(
            "To start or stop OBS here, open Tools > WebSocket Server Settings in OBS. Enable the server and enter its port and password below.", 12, true));

        var port = new TextBox { Text = "4455", MaxLength = 5 };
        AutomationProperties.SetName(port, "OBS port");
        panel.Children.Add(UI.Text("OBS WebSocket port", 11));
        panel.Children.Add(port);
        var password = new PasswordBox { MaxLength = 256 };
        AutomationProperties.SetName(password, "OBS WebSocket password");
        panel.Children.Add(UI.Text("OBS WebSocket password", 11));
        panel.Children.Add(password);
        var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var output = UI.Text("OBS controls work with OBS Studio running on this PC.", 12, true);
        var close = new CancellationTokenSource();
        async Task InvokeAsync(ObsRecordingCommand command)
        {
            if (!int.TryParse(port.Text, out int portNumber) || portNumber is < 1 or > 65535)
            {
                output.Text = "Enter the port shown in OBS, typically 4455.";
                return;
            }
            output.Text = "Connecting to OBS…";
            buttons.IsEnabled = false;
            try { output.Text = await ObsRecording.SendAsync(portNumber, password.Password, command, close.Token); }
            catch (OperationCanceledException) when (close.IsCancellationRequested) { }
            catch (Exception error) when (error is WebSocketException or HttpRequestException or OperationCanceledException)
            {
                output.Text = "Could not connect to OBS. Check that OBS Studio is open and its WebSocket server, port and password are correct.";
            }
            catch (Exception error) when (error is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                output.Text = error is InvalidDataException ? error.Message : "OBS returned a recording response that Velin could not read.";
            }
            finally { buttons.IsEnabled = true; }
        }
        buttons.Children.Add(UI.Button("Check connection", () => _ = InvokeAsync(ObsRecordingCommand.Status)));
        buttons.Children.Add(UI.Button("Start OBS recording", () => _ = InvokeAsync(ObsRecordingCommand.Start), true));
        buttons.Children.Add(UI.Button("Stop OBS recording", () => _ = InvokeAsync(ObsRecordingCommand.Stop)));
        panel.Children.Add(buttons);
        panel.Children.Add(output);

        var window = new Window { Title = "OBS Studio controls", Width = 440, SizeToContent = SizeToContent.Height, Content = panel };
        window.Closed += (_, _) => { close.Cancel(); close.Dispose(); password.Clear(); obsControls = null; };
        obsControls = window;
        ShowWindow(window);
    }
}
