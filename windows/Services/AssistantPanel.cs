using System.Windows;
using System.Windows.Controls;
namespace KarimEldamatyWindows;

public sealed class AssistantPanel : UserControl
{
    private readonly DrawingSession session;
    private readonly AssistantService service = new();
    private AISettingsConfig settings = AISettingsConfig.Load();
    private readonly TextBox prompt = ServiceUI.Input("", true), answer = ServiceUI.Input("", true);
    private readonly TextBlock route = ServiceUI.Text(""), privacy = ServiceUI.Text("", 11, true);
    private readonly TextBlock status = ServiceUI.Text("Ready", 12, true);
    private readonly ComboBox task = new()
    {
        ItemsSource = new[] { "Ask a question", "Summarise", "Explain", "Show steps" },
        SelectedIndex = 0,
        Margin = new Thickness(0, 7, 0, 3)
    };
    private readonly CheckBox attach = ServiceUI.Check("Attach drawing PNG to this Send");
    private readonly Button send, cancel, insert;
    private CancellationTokenSource? pending;
    public AssistantPanel(DrawingSession session)
    {
        this.session = session; MinWidth = 280;
        var stack = new StackPanel { Margin = new Thickness(16) }; stack.Children.Add(ServiceUI.Text("Engineering assistant", 21));
        stack.Children.Add(ServiceUI.Text("Ask a question or paste a short excerpt. Check numbers, units and sources before using an answer.", 12, true));
        stack.Children.Add(route); stack.Children.Add(ServiceUI.Button("AI settings", OpenSettings));
        stack.Children.Add(task);
        System.Windows.Automation.AutomationProperties.SetName(task, "Assistant task");
        stack.Children.Add(prompt); prompt.MinHeight = 125;
        System.Windows.Automation.AutomationProperties.SetName(prompt, "Question or text excerpt");
        stack.Children.Add(attach); stack.Children.Add(privacy);
        var actions = new WrapPanel(); send = ServiceUI.Button("Send", () => _ = SendAsync()); cancel = ServiceUI.Button("Cancel", () => pending?.Cancel()); cancel.IsEnabled = false; actions.Children.Add(send); actions.Children.Add(cancel); stack.Children.Add(actions);
        stack.Children.Add(status); answer.IsReadOnly = true; answer.MinHeight = 220; stack.Children.Add(answer);
        var output = new WrapPanel(); output.Children.Add(ServiceUI.Button("Copy answer", () => { if (answer.Text.Length > 0) {ServiceUI.TryCopyText(answer.Text,out var message);status.Text=message;} })); insert = ServiceUI.Button("Insert answer as text", Insert); insert.IsEnabled = false; output.Children.Add(insert); stack.Children.Add(output);
        Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; SetResourceReference(BackgroundProperty, "SurfaceBrush"); RefreshRoute();
        Unloaded += (_, _) => pending?.Cancel();
    }
    private void RefreshRoute()
    {
        route.Text = settings.RouteDescription;
        bool cloud = settings.EffectiveBackend == AIBackend.OpenAI;
        attach.Visibility = cloud ? Visibility.Visible : Visibility.Collapsed;
        if (!cloud) attach.IsChecked = false;
        privacy.Text = settings.EffectiveBackend switch
        {
            AIBackend.Bundled => BundledAssistant.IsAvailable
                ? $"Runs on this PC, with text excerpts up to {BundledAssistant.MaximumPromptCharacters:N0} characters."
                : "Re-extract the full Velin ZIP to restore the offline model.",
            AIBackend.Local => "Text is processed by your installed Ollama model on this PC.",
            _ => "Send shares your prompt and any checked drawing image with the OpenAI API."
        };
    }
    private void OpenSettings() { var window = new AISettingsWindow(settings) { Owner = Window.GetWindow(this) }; if (window.ShowDialog() == true) { settings = AISettingsConfig.Load(); RefreshRoute(); } }
    private async Task SendAsync()
    {
        if (pending != null) return;
        var text = prompt.Text.Trim();
        if (text.Length == 0)
        {
            status.Text = "Write a question or paste the text you want to use.";
            return;
        }
        var instruction = task.SelectedIndex switch
        {
            1 => "Summarise the key points in this text. Keep any important numbers and units.\n\n",
            2 => "Explain this in simple language. Use a short example if it helps.\n\n",
            3 => "Show the steps clearly. State any assumptions and explain what each step does.\n\n",
            _ => ""
        };
        pending = new CancellationTokenSource(); send.IsEnabled = false; cancel.IsEnabled = true; insert.IsEnabled = false;
        status.Text = settings.EffectiveBackend == AIBackend.Bundled ? "Working offline…" : "Sending to " + settings.RouteDescription + "…";
        try { var png = attach.IsChecked == true ? BoardExport.RenderPNG(session.Board) : null; var result = await service.SendAsync(settings, instruction + text, png, pending.Token); answer.Text = result.Text; status.Text = "Answered via " + result.Route; insert.IsEnabled = answer.Text.Length > 0; }
        catch (OperationCanceledException) { status.Text = "Cancelled. Your drawing is unchanged."; }
        catch (Exception ex) { status.Text = ex.Message; }
        finally { pending.Dispose(); pending = null; send.IsEnabled = true; cancel.IsEnabled = false; }
    }
    private void Insert() { if (string.IsNullOrWhiteSpace(answer.Text)) return; session.AddText(answer.Text, 70, 70, 20); status.Text = "Answer inserted. Review it on the drawing; Undo is available."; }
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
