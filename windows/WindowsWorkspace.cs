using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private readonly PdfBook pdfBook;
    private TextBlock? pdfCaption;
    private bool pdfBusy;

    private static Button MenuButton(string label, Action<ContextMenu> populate)
    {
        var button = new Button { Content = label };
        button.Click += (_, _) =>
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };
            populate(menu);
            menu.IsOpen = true;
        };
        return button;
    }

    private void EditInkColour()
    {
        Canvas.FinishStroke();
        if (NativeColorPicker.Pick(this, Session.Color) is { } color) SetColor(color);
    }

    private void SetPaper(string name)
    {
        if (name == Session.Board.Background) return;
        Canvas.FinishStroke();
        Session.Checkpoint();
        Session.Board.Background = name;
        Session.NotifyChanged();
        if (panel == "Tools") { toolsPanel = null; ShowPanel("Tools"); }
    }

    private ComboBox PaperPicker()
    {
        var picker = new ComboBox { ItemsSource = Board.BackgroundNames, SelectedItem = Session.Board.Background };
        AutomationProperties.SetName(picker, "Paper pattern");
        picker.SelectionChanged += (_, _) => { if (picker.SelectedItem is string name) SetPaper(name); };
        return picker;
    }

    private void BuildPaperMenu(ContextMenu menu)
    {
        foreach (var name in Board.BackgroundNames)
        {
            var item = new MenuItem { Header = name, IsCheckable = true, IsChecked = name == Session.Board.Background };
            item.Click += (_, _) => SetPaper(name);
            menu.Items.Add(item);
        }
        if (!Session.Board.IsNotebook || PdfSheet.Read(Session.Board) is not null) return;
        menu.Items.Add(new Separator());
        UI.Menu(menu, "Extend page down", () => ExtendNotebook(0, 840));
        UI.Menu(menu, "Extend page to the right", () => ExtendNotebook(840, 0));
    }

    private void ExtendNotebook(double width, double height)
    {
        Canvas.FinishStroke();
        var board = Session.Board;
        Session.Checkpoint();
        board.Width = Math.Min(30000, board.Width + width);
        board.Height = Math.Min(30000, board.Height + height);
        Session.NotifyChanged();
        SetStatus($"Page size: {board.Width:0} × {board.Height:0} drawing points");
    }

    private static readonly (InkShapeMode Mode, string Label)[] SnapOptions =
        [(InkShapeMode.Hold, "Hold to snap"), (InkShapeMode.OnRelease, "Snap on release"), (InkShapeMode.Off, "Shape snapping off")];

    private void AddShapeMenu(ContextMenu menu)
    {
        foreach (var (mode, label) in SnapOptions)
        {
            var item = new MenuItem { Header = label, IsCheckable = true, IsChecked = Session.ShapeMode == mode };
            item.Click += (_, _) => ChangeInkAssist(mode, Session.LearnedInkSmoothing);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var smoothing = new MenuItem { Header = "Local ink smoothing", IsCheckable = true, IsChecked = Session.LearnedInkSmoothing };
        smoothing.Click += (_, _) => ChangeInkAssist(Session.ShapeMode, smoothing.IsChecked);
        menu.Items.Add(smoothing);
        var angles = new MenuItem { Header = "Line angle increments" };
        foreach (int step in LineAngleSteps)
        {
            var item = new MenuItem { Header = step == 0 ? "Free angle" : $"{step}° increments",
                IsCheckable = true, IsChecked = Session.LineSnapDegrees == step };
            item.Click += (_, _) =>
            {
                Canvas.FinishStroke();
                Session.LineSnapDegrees = step;
                ChangeInkAssist(Session.ShapeMode, Session.LearnedInkSmoothing);
            };
            angles.Items.Add(item);
        }
        menu.Items.Add(angles);
    }

    private void AddInkAssistControls(Panel panel)
    {
        var modes = new ComboBox
        {
            ItemsSource = SnapOptions.Select(option => option.Label),
            SelectedIndex = Array.FindIndex(SnapOptions, option => option.Mode == Session.ShapeMode)
        };
        AutomationProperties.SetName(modes, "Shape snapping");
        modes.SelectionChanged += (_, _) =>
        {
            if (modes.SelectedIndex >= 0)
                ChangeInkAssist(SnapOptions[modes.SelectedIndex].Mode, Session.LearnedInkSmoothing);
        };
        panel.Children.Add(modes);
        UI.Check(panel, "Local ink smoothing", Session.LearnedInkSmoothing,
            enabled => ChangeInkAssist(Session.ShapeMode, enabled));
        panel.Children.Add(UI.Button("Smooth selected ink", SmoothSelectedInk));
    }

    private static readonly int[] LineAngleSteps = [0, 15, 30, 45, 90];
    private record InkAssistSettings(InkShapeMode Mode, bool LocalSmoothing, int LineSnapDegrees = 0);
    private static string InkSettingsPath => Path.Combine(
        App.TestDataDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KarimEldamaty"),
        "ink-assist.json");

    private void LoadInkAssist()
    {
        try
        {
            var file = new FileInfo(InkSettingsPath);
            if (file.Exists && file.Length < 4096 &&
                JsonSerializer.Deserialize<InkAssistSettings>(File.ReadAllText(file.FullName)) is { } settings &&
                Enum.IsDefined(settings.Mode))
            {
                Session.ShapeMode = settings.Mode;
                Session.LearnedInkSmoothing = settings.LocalSmoothing;
                Session.LineSnapDegrees = LineAngleSteps.Contains(settings.LineSnapDegrees) ? settings.LineSnapDegrees : 0;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private void ChangeInkAssist(InkShapeMode mode, bool smoothing)
    {
        Canvas.FinishStroke();
        Session.ShapeMode = mode;
        Session.LearnedInkSmoothing = smoothing;
        var path = InkSettingsPath;
        var pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(pending, JsonSerializer.Serialize(new InkAssistSettings(mode, smoothing, Session.LineSnapDegrees)));
            File.Move(pending, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("Ink assist settings could not be saved.");
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
    }

    private void SmoothSelectedInk()
    {
        Canvas.FinishStroke();
        var strokes = Session.Board.Elements.Where(e => Session.SelectedIds.Contains(e.Id) &&
            e.Kind == "stroke" && !e.Locked && e.Points.Count is >= 5 and <= InkDenoiseModel.MaximumSamples).ToArray();
        if (strokes.Length == 0) { SetStatus("Select a freehand stroke to smooth it."); return; }
        Session.Checkpoint();
        foreach (var stroke in strokes)
        {
            var positions = InkDenoiseModel.Refine(stroke.Points.Select(p => p.Point).ToArray(),
                Math.Max(.35, Session.Smoothing), Session.Zoom);
            for (var index = 0; index < positions.Length; index++)
            {
                stroke.Points[index].X = positions[index].X;
                stroke.Points[index].Y = positions[index].Y;
            }
        }
        Session.NotifyChanged();
        SetStatus("Ink smoothed on this PC · Ctrl+Z restores the original");
    }

    private void UpdatePdfControls()
    {
        if (pdfCaption is not null)
        {
            string caption = PdfSheet.Read(Session.Board) is { } sheet ? $"PDF {sheet.Number}/{sheet.Count}" : "PDF";
            if (pdfCaption.Text != caption) pdfCaption.Text = caption;
        }
    }

    private void BuildPdfMenu(ContextMenu menu)
    {
        UI.Menu(menu, "Open PDF for annotation…", () => _ = ChoosePdfAsync());
        UI.Menu(menu, "Place PDF pages on a whiteboard…", () => _ = PlacePdfOnWhiteboardAsync());
        if (PdfSheet.Read(Session.Board) is not { } sheet) return;
        menu.Items.Add(new Separator());
        UI.Menu(menu, "Page thumbnails…", () => _ = BrowsePdfAsync());
        UI.Menu(menu, "Find source text…   Ctrl+F", () => _ = BrowsePdfAsync(find: true));
        if (sheet.Number > 1) UI.Menu(menu, "Previous page", () => _ = NavigatePdfAsync(sheet, sheet.Number - 1));
        if (sheet.Number < sheet.Count) UI.Menu(menu, "Next page", () => _ = NavigatePdfAsync(sheet, sheet.Number + 1));
        menu.Items.Add(new Separator());
        UI.Menu(menu, "Export current page…", () => _ = ExportPdfBookAsync([sheet.Number]));
        UI.Menu(menu, "Export page range…", () => _ = ExportPdfBookAsync());
        UI.Menu(menu, "Export all pages…", () => _ = ExportPdfBookAsync(Enumerable.Range(1, sheet.Count).ToArray()));
    }

    private async Task ChoosePdfAsync()
    {
        var picker = new OpenFileDialog { Filter = "PDF document|*.pdf" };
        if (picker.ShowDialog(this) == true) await OpenArgumentAsync(picker.FileName);
    }

    private async Task InsertAssetsAsync()
    {
        var picker = new OpenFileDialog { Filter = "Pictures and PDFs|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.pdf" };
        if (picker.ShowDialog(this) != true) return;
        try { await ImportAssetAsync(picker.FileName); }
        catch (Exception ex) { UI.Error(this, ex); }
    }

    private async Task OpenPdfAsync(string path, string? displayName = null)
    {
        if (pdfBusy || !await SaveBeforeLeavingAsync()) return;
        pdfBusy = true;
        var startingBoard = editing ? Session.Board.Id : (Guid?)null;
        var folder = editing ? Session.Board.Folder : libraryFolder;
        try
        {
            SetStatus("Reading the PDF…");
            var sheet = await pdfBook.ImportAsync(path, displayName);
            var board = await pdfBook.GetPageAsync(sheet, 1, folder == "General" ? null : folder);
            if ((editing ? Session.Board.Id : (Guid?)null) == startingBoard) await OpenBoardAsync(board);
        }
        finally { pdfBusy = false; }
    }

    private async Task NavigatePdfAsync(PdfSheet sheet, int number)
    {
        if (pdfBusy || sheet.Number == number || !File.Exists(pdfBook.Original(sheet))) return;
        pdfBusy = true;
        var boardId = Session.Board.Id;
        try
        {
            if (!await SaveBeforeLeavingAsync()) return;
            var board = await pdfBook.GetPageAsync(sheet, number);
            if (editing && Session.Board.Id == boardId) await OpenBoardAsync(board);
        }
        catch (Exception ex) { UI.Error(this, ex); }
        finally { pdfBusy = false; }
    }

    private async Task BrowsePdfAsync(bool find = false)
    {
        if (pdfBusy || PdfSheet.Read(Session.Board) is not { } sheet) return;
        var original = pdfBook.Original(sheet);
        if (!File.Exists(original))
        {
            SetStatus("Open the source PDF on this PC to restore its page tools.");
            return;
        }
        Canvas.FinishStroke();
        var browser = new PdfPagesWindow(sheet, original, find) { Owner = this };
        browser.SourceInitialized += (_, _) => WindowsTheme.ApplyNative(browser);
        if (browser.ShowDialog() == true && browser.SelectedPage is int number)
            await NavigatePdfAsync(sheet, number);
    }

    private async Task ExportPdfBookAsync(IReadOnlyList<int>? pages = null)
    {
        if (pdfBusy || PdfSheet.Read(Session.Board) is not { } sheet) return;
        if (!File.Exists(pdfBook.Original(sheet)))
        {
            SetStatus("Open the source PDF on this PC before exporting its original pages.");
            return;
        }
        pdfBusy = true;
        try
        {
            if (!await SaveBeforeLeavingAsync()) return;
            if (pages is null)
            {
                var range = UI.Prompt(this, "Export PDF pages", $"Choose pages 1–{sheet.Count}, for example 1, 3–5.",
                    sheet.Number.ToString());
                if (range is null) return;
                pages = PdfBook.ParsePages(range, sheet.Count);
            }
            var picker = new SaveFileDialog
            {
                Filter = "PDF document|*.pdf", FileName = UI.Safe(Path.GetFileNameWithoutExtension(sheet.Name)) + " annotated.pdf"
            };
            if (picker.ShowDialog(this) != true) return;
            SetStatus("Exporting PDF pages…");
            await pdfBook.ExportAsync(sheet, pages, Session.Board, picker.FileName);
            SetStatus($"Exported {pages.Count} PDF page{(pages.Count == 1 ? "" : "s")}.");
        }
        catch (Exception ex) { UI.Error(this, ex); SetStatus(ex.Message); }
        finally { pdfBusy = false; }
    }
}
