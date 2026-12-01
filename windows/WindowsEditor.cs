using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using static KarimEldamatyWindows.VelinChrome;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private readonly TextBlock editorKind = VelinChrome.Text("", 11, muted: true, bold: true);
    private readonly TextBlock headerZoom = VelinChrome.Text("100%", 11, bold: true);
    private readonly TextBlock footerZoom = VelinChrome.Text("100%", 12, bold: true);
    private readonly TextBlock scaleLabel = VelinChrome.Text("1:1", 10, muted: true);
    private readonly TextBlock penName = VelinChrome.Text("", 11, bold: true);
    private readonly TextBlock penWidth = VelinChrome.Text("", 11, bold: true);
    private readonly List<(InkColor Color, Border Ring, UIElement Tick)> dockSwatches = [];
    private Button undoButton = null!, redoButton = null!, leaveFocus = null!;
    private Border editorHeader = null!, editorFooter = null!, dockBackdrop = null!;
    private Border dockSwatchCustom = null!;
    private FrameworkElement drawingDock = null!;
    private VisualBrush? canvasBackdrop;
    private Color? previousInk;
    private string? previousToolState;
    private string lastDrawingPen = BrushSettings.PenNames[0];
    private const double DockBottom = 20;

    private void BuildEditor()
    {
        editor.SetResourceReference(Panel.BackgroundProperty, "ChromeBrush");
        editor.RowDefinitions.Add(new() { Height = GridLength.Auto });
        editor.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        editor.RowDefinitions.Add(new() { Height = GridLength.Auto });
        editorHeader = BuildEditorHeader();
        editor.Children.Add(editorHeader);

        var workspace = new Grid();
        workspace.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        workspace.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        Grid.SetRow(workspace, 1);
        editor.Children.Add(workspace);
        canvasHost.ClipToBounds = true;
        workspace.Children.Add(canvasHost);
        canvasHost.Children.Add(Canvas);
        drawingDock = BuildDrawingDock();
        canvasHost.Children.Add(drawingDock);
        guidePanel = BuildGuidePanel();
        canvasHost.Children.Add(guidePanel);
        Canvas.SizeChanged += (_, _) => UpdateDockViewbox();
        drawingDock.SizeChanged += (_, _) => UpdateDockViewbox();

        leaveFocus = VelinChrome.Button(Icon("expand"), "Exit focus view", () => SetFocusMode(false), "TileBrush");
        leaveFocus.HorizontalAlignment = HorizontalAlignment.Right;
        leaveFocus.VerticalAlignment = VerticalAlignment.Top;
        leaveFocus.Margin = new Thickness(12);
        leaveFocus.Visibility = Visibility.Collapsed;
        canvasHost.Children.Add(leaveFocus);
        canvasHost.Children.Add(BuildRecordingBadge());

        inspector.Width = 312;
        inspector.CornerRadius = new CornerRadius(0);
        inspector.SetResourceReference(Border.BackgroundProperty, "ChromeBrush");
        inspector.SetResourceReference(Border.BorderBrushProperty, "ChromeRimBrush");
        inspector.BorderThickness = new Thickness(1, 0, 0, 0);
        inspector.Visibility = Visibility.Collapsed;
        inspector.Child = inspectorContent;
        Grid.SetColumn(inspector, 1);
        workspace.Children.Add(inspector);
        workspace.SizeChanged += (_, args) => inspector.Width = Math.Clamp(args.NewSize.Width * .35, 168, 312);

        editorFooter = BuildEditorFooter();
        Grid.SetRow(editorFooter, 2);
        editor.Children.Add(editorFooter);
        UpdateEditorGlass();
        SetTool("Draw");
    }

    private Border BuildEditorHeader()
    {
        var header = new Grid { Margin = new Thickness(13, 5, 11, 5), MinHeight = 46 };
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        header.RowDefinitions.Add(new() { Height = GridLength.Auto });
        header.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var openLibrary = VelinChrome.Button(Icon("library", 17), "Back to library", () => _ = HomeAsync(), "TileBrush");
        openLibrary.Width = 39;
        openLibrary.Height = 38;
        openLibrary.Margin = new Thickness(0, 0, 9, 0);
        header.Children.Add(openLibrary);

        var actions = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        undoButton = VelinChrome.Button(Icon("undo", 16), "Undo", () => { Canvas.FinishStroke(); Session.Undo(); });
        redoButton = VelinChrome.Button(Icon("redo", 16), "Redo", () => { Canvas.FinishStroke(); Session.Redo(); });
        actions.Children.Add(HeaderGroup(undoButton, redoButton, ZoomButton(headerZoom)));
        var paper = VelinChrome.Menu("paper", "Paper", "Paper", BuildPaperMenu, arrow: false);
        var pdf = VelinChrome.Menu(null, null, "PDF", BuildPdfMenu, arrow: false);
        pdfCaption = VelinChrome.Text("PDF", 12, bold: true);
        pdfCaption.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        var pdfRow = Row();
        pdfRow.Children.Add(Icon("pdf", 14, "AccentBrush"));
        pdfCaption.Margin = new Thickness(4, 0, 0, 0);
        pdfRow.Children.Add(pdfCaption);
        pdf.Content = pdfRow;
        actions.Children.Add(HeaderGroup(paper, pdf));
        var local = Row();
        var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(5, 0, 7, 0) };
        dot.SetResourceReference(Shape.FillProperty, "MutedBrush");
        local.Children.Add(dot);
        local.Children.Add(VelinChrome.Text("Local only", 10, muted: true));
        actions.Children.Add(local);
        actions.Children.Add(VelinChrome.Menu(null, "Record", "Recording", BuildRecordingMenu, arrow: false));
        actions.Children.Add(VelinChrome.Button(Icon("expand"), "Focus view", () => SetFocusMode(true)));
        var appearance = VelinChrome.Menu("sun", null, "Appearance", BuildAppearanceMenu, arrow: false);
        var more = VelinChrome.Menu("more", null, "More drawing actions", BuildEditorMenu);
        var export = VelinChrome.Button(VelinChrome.Content("export", null, true, true), "Export", ShowExportMenu, "ActiveBrush");
        actions.Children.Add(HeaderGroup(appearance, more, export));
        actions.Children.Add(VelinChrome.Button(Icon("sidebar", 17), "Drawing inspector", () => TogglePanel("Tools")));
        Grid.SetColumn(actions, 2);
        header.Children.Add(actions);
        header.SizeChanged += (_, args) =>
        {
            bool compact = args.NewSize.Width < 800;
            Grid.SetRow(actions, compact ? 1 : 0);
            Grid.SetColumn(actions, compact ? 0 : 2);
            Grid.SetColumnSpan(actions, compact ? 3 : 1);
            local.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        };

        var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
        title.Background = Brushes.Transparent;
        title.BorderThickness = new Thickness(0);
        title.Margin = new Thickness(0);
        title.Padding = new Thickness(0);
        title.MinHeight = 0;
        title.FontSize = 16;
        title.FontWeight = FontWeights.SemiBold;
        title.VerticalContentAlignment = VerticalAlignment.Center;
        title.ToolTip = "Drawing title";
        AutomationProperties.SetName(title, "Drawing title");
        title.LostKeyboardFocus += (_, _) => SaveTitle();
        name.Children.Add(title);
        name.Children.Add(editorKind);
        Grid.SetColumn(name, 1);
        header.Children.Add(name);
        return VelinChrome.Surface(header, "ChromeBrush", 0, rim: "ChromeRimBrush");
    }

    private static Border HeaderGroup(params Button[] buttons)
    {
        var row = Row();
        foreach (var button in buttons) row.Children.Add(button);
        var group = VelinChrome.Surface(row, "TileBrush", 18, 2, "ChromeRimBrush");
        group.Margin = new Thickness(0, 0, 6, 0);
        return group;
    }

    private Border BuildEditorFooter()
    {
        var footer = new DockPanel { Margin = new Thickness(13, 0, 9, 0), MinHeight = 27 };
        var tools = Row();
        var mode = VelinChrome.Menu(null, "Drawing", "Editor mode", menu =>
        {
            UI.Menu(menu, "Drawing", () => SetTool("Draw"));
            UI.Menu(menu, "Page thumbnails", () => _ = BrowsePdfAsync());
            UI.Menu(menu, "Notes", () => TogglePanel("Notes"));
            UI.Menu(menu, "Symbols", () => TogglePanel("Symbols"));
        });
        tools.Children.Add(mode);
        scaleLabel.Margin = new Thickness(6, 0, 7, 0);
        tools.Children.Add(scaleLabel);
        tools.Children.Add(VelinChrome.Button(Icon("minus", 13), "Zoom out", () => Zoom(.8)));
        tools.Children.Add(ZoomButton(footerZoom));
        tools.Children.Add(VelinChrome.Button(Icon("add", 13), "Zoom in", () => Zoom(1.25)));
        VelinChrome.Place(footer, tools, Dock.Right);
        var disk = Icon("disk", 13, "MutedBrush");
        disk.Margin = new Thickness(0, 0, 6, 0);
        VelinChrome.Place(footer, disk, Dock.Left);
        status.Text = "Local drawing · ready";
        status.FontSize = 10.5;
        status.Margin = new Thickness(0);
        status.VerticalAlignment = VerticalAlignment.Center;
        status.TextWrapping = TextWrapping.NoWrap;
        status.TextTrimming = TextTrimming.CharacterEllipsis;
        status.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        status.ToolTip = diagnostics;
        AutomationProperties.SetName(status, "Drawing and input status");
        footer.Children.Add(status);
        return VelinChrome.Surface(footer, "ChromeBrush", 0);
    }

    private FrameworkElement BuildDrawingDock()
    {
        pens.ItemsSource = BrushSettings.PenNames;
        pens.SelectedItem = Session.Pen;
        pens.SelectionChanged += (_, _) =>
        {
            if (constructing || pens.SelectedItem is not string pen || Session.Pen == pen) return;
            Canvas.FinishStroke();
            profiles.SaveProfile(Session, activeDevice);
            Session.SetPen(pen);
            profiles.LoadProfile(Session, activeDevice);
            if (pen != "Highlighter") lastDrawingPen = pen;
            if (panel == "Tools") { toolsPanel = null; ShowPanel("Tools"); }
            UpdateEditorControls();
        };

        var tools = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var select = VelinChrome.Menu("lasso", null, "Selection tools", menu =>
        {
            UI.Menu(menu, "Lasso", () => SetTool("Lasso"));
            UI.Menu(menu, "Select and move", () => SetTool("Select"));
            UI.Menu(menu, "Select all", () => { SetTool("Select"); Session.SelectAll(); });
            UI.Menu(menu, "Copy", () => BoardClipboard.Copy(Session));
            UI.Menu(menu, "Cut", () => BoardClipboard.Cut(Session));
            UI.Menu(menu, "Paste", () => Canvas.Paste());
        });
        toolButtons["Select"] = select;
        tools.Children.Add(select);
        tools.Children.Add(DockDivider());
        tools.Children.Add(DockTool("Draw", "pen", "Pen", () =>
        {
            if (Session.Pen == "Highlighter") pens.SelectedItem = lastDrawingPen;
            SetTool("Draw");
        }));
        tools.Children.Add(DockTool("Highlighter", "marker", "Highlighter", () => { pens.SelectedItem = "Highlighter"; SetTool("Draw"); }));
        tools.Children.Add(DockTool("Eraser", "eraser", "Eraser", () => SetTool("Eraser")));
        var shapes = VelinChrome.Menu("shapes", "Shapes", "Shapes", menu =>
        {
            foreach (var name in new[] { "Line", "Rectangle", "Ellipse", "Triangle", "Arrow", "Dimension" })
                UI.Menu(menu, name, () => SetTool(name));
        }, arrow: false);
        toolButtons["Shapes"] = shapes;
        tools.Children.Add(shapes);
        tools.Children.Add(DockTool("Text", "type", "Text", () => SetTool("Text")));
        tools.Children.Add(DockDivider());
        tools.Children.Add(DockTool("Symbols", "star", "Symbol library", () => TogglePanel("Symbols"), true));
        guideButton = VelinChrome.Button(VelinChrome.Content("ruler", "Guides"), "Drawing guides",
            () => SetGuidePanelVisible(!guidePanel.IsVisible));
        tools.Children.Add(guideButton);
        var guideMenu = VelinChrome.Menu("down", null, "Choose a drafting guide", BuildGuidesMenu, arrow: false);
        guideMenu.Padding = new Thickness(1, 4, 4, 4);
        tools.Children.Add(guideMenu);
        tools.Children.Add(DockTool("AI", "spark", "AI and handwriting", () => TogglePanel("AI")));
        tools.Children.Add(DockTool("Tools", "sliders", "Pen settings", () => TogglePanel("Tools")));

        var activePen = VelinChrome.Menu(null, null, "Choose pen", menu =>
        {
            foreach (var pen in BrushSettings.PenNames)
                UI.Menu(menu, pen, () => { pens.SelectedItem = pen; SetTool("Draw"); });
        });
        activePen.Content = DockLabel(penName, "pen");
        penName.MaxWidth = 95;
        var width = VelinChrome.Menu(null, null, "Pen width", menu =>
        {
            foreach (double points in new[] { 1.2, 2, 4, 6, 8, 12, 18, 24, 36 })
                UI.Menu(menu, $"{points:0.#} pt", () => SetInkWidth(points));
            UI.Menu(menu, "Pressure and width settings…", () => ShowPanel("Tools"));
        });
        width.Content = DockLabel(penWidth);
        var controls = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        controls.Children.Add(activePen);
        controls.Children.Add(width);
        var palette = Row();
        palette.Margin = new Thickness(6, 0, 0, 0);
        var colourLabels = new[] { "Graphite", "Blue", "Teal", "Red", "Amber", "Violet" };
        var colours = InkColor.Palette;
        for (var i = 0; i < colours.Length; i++)
            palette.Children.Add(BuildInkSwatch(colours[i], colourLabels[i]));
        controls.Children.Add(palette);
        dockSwatchCustom = new Border { Width = 31, Height = 13, CornerRadius = new CornerRadius(8) };
        var colour = VelinChrome.Button(dockSwatchCustom, "Custom ink colour", EditInkColour, "SubtleBrush");
        colour.Padding = new Thickness(3, 2, 3, 2);
        colour.MinHeight = 24;
        colour.Margin = new Thickness(0, 0, 4, 0);
        controls.Children.Add(colour);
        controls.Children.Add(VelinChrome.Menu("pulse", "Ink assist", "Ink assist", menu =>
        {
            AddShapeMenu(menu);
            UI.Menu(menu, "Smooth selected ink", SmoothSelectedInk);
            UI.Menu(menu, "Review handwriting and spelling", () => ShowWindow(new HandwritingReviewWindow(Session)));
        }, arrow: false, background: "SubtleBrush"));

        var dockRows = new StackPanel { Margin = new Thickness(9, 6, 9, 5) };
        dockRows.Children.Add(tools);
        var divider = VelinChrome.Surface(new Border { Height = .7 }, "DockRimBrush", 0);
        divider.Opacity = .51;
        divider.Margin = new Thickness(4, 3, 4, 3);
        dockRows.Children.Add(divider);
        dockRows.Children.Add(controls);
        var glass = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(8, 0, 8, DockBottom), UseLayoutRounding = true
        };
        dockBackdrop = new Border { IsHitTestVisible = false };
        glass.Children.Add(dockBackdrop);
        var surface = VelinChrome.Surface(dockRows, "DockTintBrush", 22, rim: "DockRimBrush");
        glass.Children.Add(surface);
        return glass;
    }

    private FrameworkElement BuildInkSwatch(InkColor color, string name)
    {
        var circle = new Grid { Width = 16, Height = 16 };
        circle.Children.Add(new Ellipse { Fill = color.Brush(), Stroke = Brushes.White, StrokeThickness = .25 });
        var tick = Icon("check", 10, "InkCheckBrush");
        circle.Children.Add(tick);
        var ring = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(1.4), BorderThickness = new Thickness(1.1), Child = circle };
        var button = VelinChrome.Button(ring, name + " ink", () => SetColor(color));
        button.Padding = new Thickness(1, 0, 1, 0);
        button.MinHeight = 25;
        dockSwatches.Add((color, ring, tick));
        return button;
    }

    private Button DockTool(string key, string icon, string name, Action action, bool accent = false)
    {
        var button = VelinChrome.Button(Icon(icon, 17, accent ? "AccentBrush" : "TextBrush"), name, action);
        button.MinWidth = 35;
        button.MinHeight = 35;
        button.Margin = new Thickness(0, 0, 3, 0);
        toolButtons[key] = button;
        return button;
    }

    private static FrameworkElement DockDivider()
    {
        var divider = VelinChrome.Surface(new Border { Width = .65, Height = 21 }, "DockRimBrush", 0);
        divider.Opacity = .48;
        divider.Margin = new Thickness(5, 0, 6, 0);
        return divider;
    }

    private static FrameworkElement DockLabel(TextBlock label, string? icon = null)
    {
        var row = Row();
        label.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        if (icon != null)
        {
            var glyph = Icon(icon, 12, "AccentBrush");
            glyph.Margin = new Thickness(0, 0, 5, 0);
            row.Children.Add(glyph);
        }
        row.Children.Add(label);
        var down = Icon("down", 10, "AccentBrush");
        down.Margin = new Thickness(4, 0, 0, 0);
        row.Children.Add(down);
        return row;
    }

    private Button ZoomButton(TextBlock caption)
    {
        var button = VelinChrome.Menu(null, null, "Zoom", menu =>
        {
            UI.Menu(menu, "Fit drawing", Canvas.FitBoard);
            foreach (var value in new[] { .25, .5, 1d, 1.5, 2d, 4d })
                UI.Menu(menu, value.ToString("P0", CultureInfo.InvariantCulture), () => Zoom(value / Session.Zoom));
        });
        button.Content = DockLabel(caption);
        return button;
    }

    private void SetInkWidth(double value)
    {
        Canvas.FinishStroke();
        double ratio = Session.Settings.MinWidth / Math.Max(.2, Session.Settings.MaxWidth);
        Session.Settings.MinWidth = Math.Max(.15, value * ratio);
        Session.Settings.MaxWidth = value;
        Session.NotifyViewChanged();
        SaveProfile();
        if (panel == "Tools") { toolsPanel = null; ShowPanel("Tools"); }
    }

    private void UpdateEditorControls()
    {
        if (undoButton == null) return;
        var current = Session.Tool == "Draw" && Session.Pen == "Highlighter" ? "Highlighter" :
            Session.Tool is "Lasso" or "Select" ? "Select" :
            Session.Tool is "Draw" or "Eraser" or "Text" ? Session.Tool : "Shapes";
        string toolState = current + "|" + panel;
        if (toolState != previousToolState)
        {
            foreach (var (key, button) in toolButtons)
            {
                bool active = key == current || key == panel;
                if (active)
                {
                    button.SetResourceReference(Control.BackgroundProperty, "ActiveBrush");
                    button.SetResourceReference(Control.BorderBrushProperty, "HoverRimBrush");
                }
                else
                {
                    button.Background = Brushes.Transparent;
                    button.BorderBrush = Brushes.Transparent;
                }
            }
            previousToolState = toolState;
        }

        string kind = PdfSheet.Read(Session.Board) != null ? "PDF" : Session.Board.IsNotebook ? "Notebook" : "Whiteboard";
        SetLabel(editorKind, $"{kind} · {Session.Board.Background}");
        SetLabel(headerZoom, $"{Session.Zoom * 100:0}%");
        SetLabel(footerZoom, headerZoom.Text);
        SetLabel(scaleLabel, $"1:{Session.Board.ScaleDenominator:0.###}");
        SetLabel(penName, Session.Pen);
        SetLabel(penWidth, $"{Session.Settings.MaxWidth:0.#} pt");
        undoButton.IsEnabled = Session.CanUndo;
        redoButton.IsEnabled = Session.CanRedo;
        if (Session.Color.Wpf != previousInk)
        {
            foreach (var (color, ring, tick) in dockSwatches)
            {
                bool selected = color.Wpf == Session.Color.Wpf;
                if (selected) ring.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                else ring.BorderBrush = Brushes.Transparent;
                tick.Visibility = selected ? Visibility.Visible : Visibility.Hidden;
            }
            dockSwatchCustom.Background = Session.Color.Brush();
            previousInk = Session.Color.Wpf;
        }
        UpdatePdfControls();

        static void SetLabel(TextBlock caption, string value)
        {
            if (caption.Text != value) caption.Text = value;
        }
    }

    private void SetFocusMode(bool enabled)
    {
        Canvas.FinishStroke();
        editorHeader.Visibility = editorFooter.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        leaveFocus.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        Canvas.Focus();
    }

    private void BuildAppearanceMenu(ContextMenu menu)
    {
        foreach (var mode in new[] { "System", "Light", "Dark" })
        {
            var item = new MenuItem { Header = mode, IsCheckable = true, IsChecked = WindowsTheme.Mode == mode };
            item.Click += (_, _) => WindowsTheme.SetMode(mode);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        UI.Menu(menu, "Velin settings", ShowWorkspaceSettings);
    }

    private void BuildEditorMenu(ContextMenu menu)
    {
        UI.Menu(menu, "Maths & DeTeXt", () => ShowWindow(new MathWindow(Session)));
        UI.Menu(menu, "3D sketches", () => ShowWindow(new Sketch3DWindow(Session)));
        UI.Menu(menu, "Calculator & graphs", () => ShowWindow(new EngineeringWindow(Session)));
        UI.Menu(menu, "Notes and connections", () => TogglePanel("Notes"));
        UI.Menu(menu, "Review handwriting and spelling", () => ShowWindow(new HandwritingReviewWindow(Session)));
        UI.Menu(menu, "Check for updates…", () => ShowWindow(new WindowsUpdatesWindow()));
    }

    private void UpdateEditorGlass()
    {
        bool frostedCanvas = WindowsTheme.GlassEffectsEnabled && WindowsTheme.GlassMaterial == "Frosted"
            && RenderCapability.Tier >= 0x20000 && recording is null;
        if (!frostedCanvas)
        {
            dockBackdrop.Background = null;
            dockBackdrop.Effect = null;
            canvasBackdrop = null;
            return;
        }

        if (canvasBackdrop == null)
        {
            canvasBackdrop = new VisualBrush(Canvas)
            {
                AutoLayoutContent = false, ViewboxUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.Fill, TileMode = TileMode.None
            };
            dockBackdrop.Background = canvasBackdrop;
            dockBackdrop.Effect = new BlurEffect { Radius = 7, RenderingBias = RenderingBias.Performance };
        }
        UpdateDockViewbox();
    }

    private void UpdateDockViewbox()
    {
        if (canvasBackdrop == null || drawingDock.ActualWidth == 0 || drawingDock.ActualHeight == 0) return;
        double x = (Canvas.ActualWidth - drawingDock.ActualWidth) * .5;
        double y = Canvas.ActualHeight - drawingDock.ActualHeight - DockBottom;
        canvasBackdrop.Viewbox = new Rect(x, y, drawingDock.ActualWidth, drawingDock.ActualHeight);
        dockBackdrop.Clip = new RectangleGeometry(new Rect(drawingDock.RenderSize), 22, 22);
    }
}
