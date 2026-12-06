using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
namespace KarimEldamatyWindows;

public sealed class AssistantPanel : UserControl
{
    private readonly DrawingSession session;
    private readonly AssistantService service = new();
    private AISettingsConfig settings = AISettingsConfig.Load();
    private readonly TextBox prompt = ServiceUI.Input("", true), answer = ServiceUI.Input("", true);
    private readonly TextBlock route = ServiceUI.Text("", 12), privacy = ServiceUI.Text("", 11, true);
    private readonly TextBlock status = ServiceUI.Text("Ready when you are.", 12);
    private readonly TextBlock count = ServiceUI.Text("", 11, true);
    private readonly ComboBox task = new()
    {
        ItemsSource = new[] { "Ask", "Summarise", "Explain", "Show steps" },
        SelectedIndex = 0,
        Margin = new Thickness(0, 3, 0, 8),
        MinWidth = 0
    };
    private readonly CheckBox attach = ServiceUI.Check("");
    private readonly Button send, cancel, insert, configure;
    private CancellationTokenSource? pending;

    public AssistantPanel(DrawingSession session)
    {
        this.session = session;
        // The inspector can be only 168 DIPs wide. Every child must accept that width.
        MinWidth = 0;
        var stack = new StackPanel { Margin = new Thickness(12) };
        var heading = ServiceUI.Text("Study assistant", 19);
        heading.FontWeight = FontWeights.SemiBold;
        stack.Children.Add(heading);
        var connection = new StackPanel();
        route.Margin = privacy.Margin = new Thickness(0, 4, 0, 4);
        connection.Children.Add(route);
        connection.Children.Add(privacy);
        configure = Action("AI settings", OpenSettings, "AssistantSettings", "Choose where the assistant sends your request");
        connection.Children.Add(configure);
        var connectionCard = new GlassSurface { Child = connection, Padding = new Thickness(10, 6, 10, 6), CornerRadius = new CornerRadius(12), ShowShadow = false, Margin = new Thickness(0, 0, 0, 10) };
        connectionCard.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        connectionCard.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        connectionCard.BorderThickness = new Thickness(1);
        stack.Children.Add(connectionCard);

        var taskLabel = ServiceUI.Text("Task", 12, true);
        taskLabel.Margin = new Thickness(0, 2, 0, 4);
        stack.Children.Add(taskLabel);
        Identify(task, "AssistantTask", "Assistant task");
        stack.Children.Add(task);
        var promptLabel = ServiceUI.Text("Question or excerpt", 12);
        promptLabel.Margin = new Thickness(0, 2, 0, 4);
        stack.Children.Add(promptLabel);
        prompt.Height = 100;
        prompt.MinHeight = 100;
        prompt.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Identify(prompt, "AssistantPrompt", "Question or text excerpt");
        prompt.ToolTip = "Write your question or paste an excerpt. Ctrl+Enter sends; Enter adds a new line.";
        stack.Children.Add(prompt);
        count.Margin = new Thickness(0, 0, 0, 4);
        Identify(count, "AssistantCharacterCount", "Character count");
        stack.Children.Add(count);
        attach.Content = new TextBlock { Text = "Attach drawing PNG", TextWrapping = TextWrapping.Wrap };
        Identify(attach, "AssistantAttach", "Attach drawing PNG to this send");
        stack.Children.Add(attach);

        var actions = new WrapPanel();
        send = Action("Send", () => _ = SendAsync(), "AssistantSend", "Send to the selected assistant route");
        send.SetResourceReference(StyleProperty, "AccentButton");
        send.ToolTip = "Send (Ctrl+Enter)";
        cancel = Action("Cancel", () => pending?.Cancel(), "AssistantCancel", "Cancel the current assistant request");
        cancel.IsEnabled = false;
        actions.Children.Add(send);
        actions.Children.Add(cancel);
        stack.Children.Add(actions);
        stack.Children.Add(ServiceUI.Text("Ctrl+Enter to send", 11, true));
        status.Margin = new Thickness(0);
        Identify(status, "AssistantStatus", "Assistant status");
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var statusCard = new Border { Child = status, Padding = new Thickness(9), BorderThickness = new Thickness(2, 0, 0, 0), Margin = new Thickness(0, 6, 0, 12) };
        statusCard.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        statusCard.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        stack.Children.Add(statusCard);

        stack.Children.Add(ServiceUI.Text("Answer", 14));
        answer.IsReadOnly = true;
        answer.Height = 180;
        answer.MinHeight = 100;
        answer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Identify(answer, "AssistantAnswer", "Assistant answer, read only");
        stack.Children.Add(answer);
        var output = new WrapPanel();
        output.Children.Add(Action("Copy", () =>
        {
            if (answer.Text.Length > 0) { ServiceUI.TryCopyText(answer.Text, out var message); SetStatus(message); }
            else SetStatus("An answer will appear here after you send a question.");
        }, "AssistantCopy", "Copy answer to the Windows clipboard"));
        insert = Action("Insert text", Insert, "AssistantInsert", "Insert the answer as editable drawing text");
        insert.IsEnabled = false;
        output.Children.Add(insert);
        stack.Children.Add(output);
        stack.Children.Add(ServiceUI.Text("Check numbers, units and sources before using an answer.", 11, true));
        Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        SetResourceReference(BackgroundProperty, "ChromeBrush");
        prompt.TextChanged += (_, _) => RefreshInput();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                _ = SendAsync();
            }
            else if (e.Key == Key.Escape && pending != null)
            {
                pending.Cancel();
                e.Handled = true;
            }
        };
        RefreshRoute();
        Unloaded += (_, _) => pending?.Cancel();
    }

    private static void Identify(DependencyObject element, string id, string name)
    {
        AutomationProperties.SetAutomationId(element, id);
        AutomationProperties.SetName(element, name);
    }
    private static Button Action(string label, Action action, string id, string name)
    {
        var button = ServiceUI.Button(label, action);
        button.Padding = new Thickness(10, 7, 10, 7);
        button.MinHeight = 34;
        Identify(button, id, name);
        button.ToolTip = name;
        return button;
    }
    private void SetStatus(string value)
    {
        status.Text = value;
        UIElementAutomationPeer.FromElement(status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
    private void RefreshInput()
    {
        int maximum = AssistantInput.MaximumCharacters(settings.EffectiveBackend);
        int length = prompt.Text.Length;
        count.Text = length <= maximum
            ? $"{length:N0} / {maximum:N0} characters"
            : $"{length:N0} / {maximum:N0} — remove {length - maximum:N0}";
        count.SetResourceReference(TextBlock.ForegroundProperty, length > maximum ? "AccentBrush" : "MutedBrush");
        AutomationProperties.SetHelpText(prompt, count.Text + ". Ctrl+Enter sends your request.");
        send.IsEnabled = pending == null && length <= maximum && !string.IsNullOrWhiteSpace(prompt.Text);
    }
    private void RefreshRoute()
    {
        route.Text = settings.RouteDescription;
        route.FontWeight = FontWeights.SemiBold;
        route.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        bool cloud = settings.EffectiveBackend == AIBackend.OpenAI;
        attach.Visibility = cloud ? Visibility.Visible : Visibility.Collapsed;
        if (!cloud) attach.IsChecked = false;
        privacy.Text = settings.EffectiveBackend switch
        {
            AIBackend.Bundled => BundledAssistant.IsAvailable
                ? "On this PC. No account or connection needed."
                : "Re-extract the full Velin ZIP to restore the offline model.",
            AIBackend.Local => "Processed by your installed Ollama model on this PC.",
            _ => "Send shares your text and any attached drawing with OpenAI."
        };
        RefreshInput();
    }
    private void OpenSettings()
    {
        if (pending != null) return;
        var window = new AISettingsWindow(settings) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true) { settings = AISettingsConfig.Load(); RefreshRoute(); }
    }
    private async Task SendAsync()
    {
        if (pending != null) return;
        string text = prompt.Text;
        var selectedTask = (AssistantTask)task.SelectedIndex;
        try { AssistantInput.Validate(text, settings.EffectiveBackend, selectedTask); }
        catch (ArgumentException ex) { SetStatus(ex.Message); prompt.Focus(); return; }
        pending = new CancellationTokenSource();
        send.IsEnabled = false;
        cancel.IsEnabled = true;
        configure.IsEnabled = task.IsEnabled = attach.IsEnabled = false;
        insert.IsEnabled = false;
        SetStatus(settings.EffectiveBackend == AIBackend.Bundled ? "Working offline…" : "Sending to " + settings.RouteDescription + "…");
        try
        {
            var png = attach.IsChecked == true ? BoardExport.RenderPNG(session.Board) : null;
            var result = await service.SendAsync(settings, text, png, pending.Token, selectedTask);
            answer.Text = result.Text;
            SetStatus("Answered via " + result.Route);
        }
        catch (OperationCanceledException) { SetStatus("Cancelled. Your drawing is unchanged."); }
        catch (Exception ex) { SetStatus(ex.Message); }
        finally
        {
            pending.Dispose();
            pending = null;
            cancel.IsEnabled = false;
            configure.IsEnabled = task.IsEnabled = attach.IsEnabled = true;
            insert.IsEnabled = !string.IsNullOrWhiteSpace(answer.Text);
            RefreshInput();
        }
    }
    private void Insert()
    {
        if (string.IsNullOrWhiteSpace(answer.Text)) return;
        session.AddText(answer.Text, 70, 70, 20);
        SetStatus("Answer inserted. Review it on the drawing; Undo is available.");
    }
}

public sealed class AISettingsWindow : Window
{
    public AISettingsWindow(AISettingsConfig settings)
    {
        SetResourceReference(StyleProperty, typeof(Window));
        Title = "AI settings"; Width = 530; Height = 620; WindowStartupLocation = WindowStartupLocation.CenterOwner; ResizeMode = ResizeMode.CanResize;
        SetResourceReference(BackgroundProperty, "SurfaceBrush");
        var stack = new StackPanel { Margin = new Thickness(20) }; stack.Children.Add(ServiceUI.Text("Choose where Send goes", 22));
        var backend = new ComboBox
        {
            ItemsSource = new[]
            {
                new RouteChoice("Built-in offline model", AIBackend.Bundled),
                new RouteChoice("Ollama on this PC", AIBackend.Local),
                new RouteChoice("OpenAI API", AIBackend.OpenAI)
            },
            DisplayMemberPath = nameof(RouteChoice.Label), SelectedValuePath = nameof(RouteChoice.Backend),
            SelectedValue = settings.EffectiveBackend, Margin = new Thickness(0, 5, 0, 12), Padding = new Thickness(8)
        };
        System.Windows.Automation.AutomationProperties.SetName(backend, "Assistant route");
        stack.Children.Add(backend);
        var offline = ServiceUI.Text(BundledAssistant.IsAvailable
            ? $"{BundledAssistant.ModelName} is ready. It handles short text questions and excerpts without a connection or account."
            : "The offline model is missing from this copy. Extract the full Velin ZIP to restore it.", 12, true);
        stack.Children.Add(offline);

        var cloud = new StackPanel();
        cloud.Children.Add(ServiceUI.Text("OpenAI model"));
        var model = ServiceUI.Input(settings.Model);
        cloud.Children.Add(model);
        cloud.Children.Add(ServiceUI.Text("OpenAI API key (encrypted for this Windows user)"));
        var key = new PasswordBox { Padding = new Thickness(9), Margin = new Thickness(0, 4, 0, 8) };
        cloud.Children.Add(key);
        var keyStatus = ServiceUI.Text("Leave the field empty to keep the saved key.", 11, true);
        cloud.Children.Add(keyStatus);
        cloud.Children.Add(ServiceUI.Button("Remove saved key", () =>
        {
            try { CredentialStore.Delete("openai-api-key"); key.Clear(); keyStatus.Text = "Saved API key removed."; }
            catch (Exception ex) { keyStatus.Text = ex.Message; }
        }));
        cloud.Children.Add(ServiceUI.Text("The OpenAI API account is separate from a ChatGPT subscription.", 11, true));
        stack.Children.Add(cloud);

        var ollama = new StackPanel();
        ollama.Children.Add(ServiceUI.Text("Installed Ollama model"));
        var local = new ComboBox { IsEditable = true, Text = settings.LocalModel, Margin = new Thickness(0, 4, 0, 8), Padding = new Thickness(8) };
        ollama.Children.Add(local);
        var status = ServiceUI.Text("Install and start Ollama separately. Velin connects to 127.0.0.1:11434.", 12, true);
        ollama.Children.Add(status);
        var refresh = ServiceUI.Button("Refresh installed models", () => { });
        refresh.Click += async (_, _) =>
        {
            refresh.IsEnabled = false;
            try
            {
                var models = await new AssistantService().ListLocalModelsAsync(CancellationToken.None);
                local.ItemsSource = models;
                status.Text = models.Count == 0 ? "Install a model in Ollama first." : "Choose a model or type its exact name.";
            }
            catch { status.Text = "Start Ollama on this PC, then refresh."; }
            finally { refresh.IsEnabled = true; }
        };
        ollama.Children.Add(refresh);
        stack.Children.Add(ollama);

        void UpdateRoute()
        {
            var current = (AIBackend)(backend.SelectedValue ?? AIBackend.Bundled);
            offline.Visibility = current == AIBackend.Bundled ? Visibility.Visible : Visibility.Collapsed;
            cloud.Visibility = current == AIBackend.OpenAI ? Visibility.Visible : Visibility.Collapsed;
            ollama.Visibility = current == AIBackend.Local ? Visibility.Visible : Visibility.Collapsed;
        }
        backend.SelectionChanged += (_, _) => UpdateRoute();
        UpdateRoute();
        var saveStatus = ServiceUI.Text("", 12, true);
        stack.Children.Add(ServiceUI.Button("Save settings", () =>
        {
            try
            {
                var next = new AISettingsConfig
                {
                    Backend = (AIBackend)(backend.SelectedValue ?? AIBackend.Bundled),
                    Model = model.Text.Trim(),
                    LocalModel = local.Text.Trim()
                };
                next.Validate();
                if (next.Backend == AIBackend.OpenAI && key.Password.Trim().Length > 0)
                    CredentialStore.Save("openai-api-key", key.Password.Trim());
                next.Save();
                DialogResult = true;
            }
            catch (Exception ex) { saveStatus.Text = ex.Message; }
        }));
        stack.Children.Add(saveStatus);
        Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
    private sealed record RouteChoice(string Label, AIBackend Backend);
}
