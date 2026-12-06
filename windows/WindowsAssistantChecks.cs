using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace KarimEldamatyWindows;

internal static class WindowsAssistantChecks
{
    internal static async Task RunAsync(MainWindow window, string output, Action<Window, string> capture)
    {
        double previousWidth = window.Width, previousHeight = window.Height;
        string previousTheme = WindowsTheme.Mode;
        var diagnostics = new List<object>();
        window.ShowPanel("AI");
        await Settle(window);
        var panel = Find<AssistantPanel>(window) ?? throw new InvalidOperationException("The assistant inspector did not open.");
        var scroll = (ScrollViewer)panel.Content;
        var prompt = Control<TextBox>(panel, "AssistantPrompt");
        var task = Control<ComboBox>(panel, "AssistantTask");
        var send = Control<Button>(panel, "AssistantSend");
        var cancel = Control<Button>(panel, "AssistantCancel");
        var count = Control<TextBlock>(panel, "AssistantCharacterCount");
        var status = Control<TextBlock>(panel, "AssistantStatus");
        var answer = Control<TextBox>(panel, "AssistantAnswer");
        string previousPrompt = prompt.Text;
        try
        {
            foreach (int mode in Enumerable.Range(0, 4))
            {
                task.SelectedIndex = mode;
                prompt.Text = new string('x', 1800);
                if (!send.IsEnabled || !count.Text.Contains($"{1800:N0}"))
                    throw new InvalidOperationException($"Assistant task {mode} did not accept the full excerpt allowance.");
                prompt.Text += "x";
                if (send.IsEnabled || !count.Text.Contains("remove 1"))
                    throw new InvalidOperationException($"Assistant task {mode} did not explain the input overflow before sending.");
                // A direct routed event deliberately bypasses IsEnabled, exercising the Send preflight too.
                send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (cancel.IsEnabled || !status.Text.Contains($"Remove {1:N0} character", StringComparison.Ordinal))
                    throw new InvalidOperationException("Oversized input reached the assistant instead of its preflight check.");
            }
            prompt.Text = " ";
            if (send.IsEnabled) throw new InvalidOperationException("Whitespace enabled assistant Send.");
            prompt.Text = "Explain how a resistor changes the current in a circuit.";
            task.SelectedIndex = (int)AssistantTask.Explain;
            // No request is sent: these are layout fixtures, not fabricated assistant answers.
            status.Text = "Ready when you are.";
            foreach (string theme in new[] { "Light", "Dark" })
            foreach (var size in new[] { (Width: 640d, Scale: 1d), (Width: 760d, Scale: 1.25d), (Width: 1000d, Scale: 1.5d) })
            {
                WindowsTheme.SetMode(theme);
                window.Width = size.Width;
                window.Height = 640;
                panel.LayoutTransform = new ScaleTransform(size.Scale, size.Scale);
                scroll.ScrollToTop();
                await Settle(window);
                if (!panel.IsVisible || panel.ActualWidth < 160 || panel.ActualWidth > 315)
                    throw new InvalidOperationException("The compact assistant did not use the available inspector width.");
                if (scroll.ScrollableWidth > 1)
                    throw new InvalidOperationException("The compact assistant requires horizontal scrolling.");
                foreach (string id in new[] { "AssistantSettings", "AssistantTask", "AssistantPrompt", "AssistantCharacterCount", "AssistantSend", "AssistantCancel", "AssistantStatus", "AssistantAnswer", "AssistantCopy", "AssistantInsert" })
                {
                    var control = Control<FrameworkElement>(panel, id);
                    var bounds = control.TransformToAncestor(panel).TransformBounds(new Rect(control.RenderSize));
                    if (bounds.Left < -1 || bounds.Right > panel.ActualWidth + 1 || control.ActualWidth <= 0)
                        throw new InvalidOperationException(id + " clips horizontally in the compact assistant.");
                    if (string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)))
                        throw new InvalidOperationException(id + " has no accessible name.");
                }
                if (size.Width == 640 && size.Scale == 1)
                {
                    var sendBounds = send.TransformToAncestor(scroll).TransformBounds(new Rect(send.RenderSize));
                    if (sendBounds.Top < -1 || sendBounds.Bottom > scroll.ViewportHeight + 1)
                        throw new InvalidOperationException($"The compact assistant hides part of Send before scrolling: button {sendBounds.Top:0.##}–{sendBounds.Bottom:0.##}, viewport {scroll.ViewportHeight:0.##} DIPs.");
                }
                capture(window, Path.Combine(output, $"assistant-{theme.ToLowerInvariant()}-{size.Width:0}-{size.Scale * 100:0}.png"));
                prompt.Focus();
                prompt.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                if (!send.IsKeyboardFocused)
                    throw new InvalidOperationException("Keyboard navigation did not reach Send from the text excerpt.");
                answer.Focus();
                answer.BringIntoView();
                await Settle(window);
                if (!answer.IsKeyboardFocused || scroll.VerticalOffset <= 0)
                    throw new InvalidOperationException("The answer cannot be reached by keyboard in a compact window.");
                if (size.Width == 640)
                    capture(window, Path.Combine(output, $"assistant-{theme.ToLowerInvariant()}-640-answer.png"));
                diagnostics.Add(new { theme, windowWidth = window.ActualWidth, panelWidth = panel.ActualWidth, contentScale = size.Scale,
                    systemDpiScale = VisualTreeHelper.GetDpi(panel).DpiScaleX, scroll.ScrollableWidth, scroll.ScrollableHeight });
            }
            File.WriteAllText(Path.Combine(output, "assistant-layout-results.json"), JsonSerializer.Serialize(new
            {
                boundaryModes = 4, acceptedCharacters = 1800, rejectedCharacters = 1801,
                scaling = "Content layout transforms at 100%, 125% and 150%; system DPI is recorded separately, not changed.",
                diagnostics
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            prompt.Text = previousPrompt;
            panel.LayoutTransform = Transform.Identity;
            scroll.ScrollToTop();
            window.Width = previousWidth;
            window.Height = previousHeight;
            WindowsTheme.SetMode(previousTheme);
        }
    }

    private static T Control<T>(DependencyObject root, string id) where T : FrameworkElement
        => Find<T>(root, id) ?? throw new InvalidOperationException("Missing assistant control: " + id);

    private static T? Find<T>(DependencyObject root, string? id = null) where T : DependencyObject
    {
        if (root is T result && (id == null || AutomationProperties.GetAutomationId(root) == id)) return result;
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            if (Find<T>(VisualTreeHelper.GetChild(root, index), id) is { } child) return child;
        return null;
    }

    private static async Task Settle(Window window)
    {
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
        await Task.Delay(100);
    }
}
