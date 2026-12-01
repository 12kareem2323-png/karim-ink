using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static KarimEldamatyWindows.VelinChrome;

namespace KarimEldamatyWindows;

public sealed class SymbolLibraryPanel : Grid
{
    private readonly ListBox list = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox query = new();
    private readonly ComboBox topics = new();
    private readonly TextBlock results = VelinChrome.Text("", 11, muted: true);
    private readonly ContentControl detail = new();
    private readonly DispatcherTimer filterDelay = new() { Interval = TimeSpan.FromMilliseconds(135) };
    private readonly BoardCanvas canvas;
    private readonly DrawingSession session;
    private bool stampOnClick = true;
    private SymbolEntry? active;

    public SymbolLibraryPanel(BoardCanvas canvas)
    {
        this.canvas = canvas;
        session = canvas.Session;
        Margin = new Thickness(11);
        RowDefinitions.Add(new() { Height = GridLength.Auto });
        RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        var header = new StackPanel();
        header.Children.Add(VelinChrome.Text("Symbols and diagrams", 16, bold: true));
        var caption = VelinChrome.Text($"{SymbolEntry.All.Count} drawing aids. Click or drag to insert.", 10.5, muted: true);
        caption.Margin = new Thickness(0, 4, 0, 8);
        header.Children.Add(caption);
        var search = new DockPanel();
        var magnifier = Icon("search", 16, "MutedBrush");
        magnifier.Margin = new Thickness(3, 0, 4, 0);
        Place(search, magnifier, Dock.Left);
        query.ToolTip = "Search names, topics or symbols";
        AutomationProperties.SetName(query, "Search names, topics or symbols");
        search.Children.Add(query);
        header.Children.Add(search);
        var selector = new DockPanel();
        Place(selector, VelinChrome.Text("Topic", 11), Dock.Left);
        topics.ItemsSource = new[] { "All topics" }.Concat(SymbolEntry.All.Select(entry => entry.Category).Distinct()).ToArray();
        topics.SelectedIndex = 0;
        AutomationProperties.SetName(topics, "Symbol topic");
        selector.Children.Add(topics);
        header.Children.Add(selector);
        UI.Check(header, "Animate dropped diagrams", session.ShowSymbolAnimations, value => session.ShowSymbolAnimations = value);
        UI.Check(header, "Place at next canvas click", stampOnClick, value => stampOnClick = value);
        header.Children.Add(detail);
        results.Margin = new Thickness(0, 4, 0, 7);
        header.Children.Add(results);
        Children.Add(header);

        VirtualizingPanel.SetIsVirtualizing(list, true);
        VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        ScrollViewer.SetCanContentScroll(list, true);
        var rowStyle = new Style(typeof(ListBoxItem));
        rowStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        rowStyle.Setters.Add(new Setter(FocusableProperty, false));
        rowStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
        rowStyle.Setters.Add(new Setter(Control.TemplateProperty, template));
        list.ItemContainerStyle = rowStyle;
        list.ItemTemplate = new DataTemplate(typeof(SymbolGridEntries)) { VisualTree = new FrameworkElementFactory(typeof(SymbolGridRow)) };
        SetRow(list, 1);
        Children.Add(list);

        filterDelay.Tick += (_, _) => Filter();
        query.TextChanged += (_, _) => { filterDelay.Stop(); filterDelay.Start(); };
        topics.SelectionChanged += (_, _) => Filter();
        Unloaded += (_, _) => filterDelay.Stop();
        Filter();
    }

    private void Filter()
    {
        filterDelay.Stop();
        var input = query.Text.Trim();
        var filtered = SymbolEntry.All.Where(entry =>
            (topics.SelectedIndex <= 0 || entry.Category == topics.SelectedItem as string) &&
            entry.SearchText.Contains(input, StringComparison.OrdinalIgnoreCase)).ToArray();
        results.Text = $"{filtered.Length} results";
        list.ItemsSource = filtered.Chunk(2).Select(row => new SymbolGridEntries(row, PlaceSymbol, ShowDetails)).ToArray();
    }

    private void PlaceSymbol(SymbolEntry symbol)
    {
        canvas.FinishStroke();
        session.SelectedIds.Clear();
        session.Tool = "Draw";
        if (stampOnClick)
        {
            session.PendingSymbolId = symbol.Id;
            session.NotifyViewChanged();
            session.Status("Click the canvas to stamp " + symbol.Name + " · Esc cancels");
        }
        else canvas.InsertSymbol(symbol, canvas.WorldPoint(new Point(canvas.ActualWidth / 2, canvas.ActualHeight / 3)));
        canvas.Focus();
    }

    private void ShowDetails(SymbolEntry symbol)
    {
        if (active == symbol)
        {
            active = null;
            detail.Content = null;
            return;
        }
        active = symbol;
        var content = new StackPanel();
        var name = new DockPanel();
        Place(name, VelinChrome.Button("×", "Close symbol preview", () => ShowDetails(symbol)), Dock.Right);
        name.Children.Add(VelinChrome.Text(symbol.Name, 12, bold: true));
        content.Children.Add(name);
        content.Children.Add(SymbolGridRow.Artwork(symbol, 69, 150));
        content.Children.Add(VelinChrome.Text(symbol.Category, 11, muted: true));
        content.Children.Add(VelinChrome.Button("Insert into drawing", "Insert " + symbol.Name, () => PlaceSymbol(symbol), "ActiveBrush"));
        detail.Content = VelinChrome.Surface(content, "TileBrush", 10, 7);
    }
}

internal sealed record SymbolGridEntries(SymbolEntry[] Entries, Action<SymbolEntry> Insert, Action<SymbolEntry> Details);

public sealed class SymbolGridRow : Grid
{
    public SymbolGridRow()
    {
        ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        DataContextChanged += (_, _) => Refresh();
        Loaded += (_, _) => Refresh();
        Unloaded += (_, _) => Children.Clear();
    }

    private void Refresh()
    {
        Children.Clear();
        if (!IsLoaded || DataContext is not SymbolGridEntries row) return;
        for (int index = 0; index < row.Entries.Length; index++)
        {
            var entry = row.Entries[index];
            var contents = new StackPanel();
            var preview = new StackPanel();
            preview.Children.Add(Artwork(entry, 66, 96));
            var name = VelinChrome.Text(entry.Name, 10.5, bold: true);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.TextAlignment = TextAlignment.Center;
            name.TextWrapping = TextWrapping.Wrap;
            name.MaxHeight = 29;
            preview.Children.Add(name);
            var insert = VelinChrome.Button(preview, "Insert " + entry.Name, () => row.Insert(entry));
            insert.Padding = new Thickness(2);
            insert.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            Point? dragStart = null;
            insert.PreviewMouseLeftButtonDown += (_, e) => dragStart = e.GetPosition(insert);
            insert.PreviewMouseLeftButtonUp += (_, _) => dragStart = null;
            insert.PreviewMouseMove += (_, e) =>
            {
                if (dragStart is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
                var offset = e.GetPosition(insert) - start;
                if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                dragStart = null;
                DragDrop.DoDragDrop(insert, new DataObject("EngBoardSymbol", entry.Id), DragDropEffects.Copy);
                e.Handled = true;
            };
            contents.Children.Add(insert);
            var caption = new DockPanel { Margin = new Thickness(3, 0, 0, 0) };
            var info = VelinChrome.Button("ⓘ", "Preview " + entry.Name, () => row.Details(entry));
            info.Padding = new Thickness(3, 0, 3, 0);
            info.MinHeight = 24;
            Place(caption, info, Dock.Right);
            caption.Children.Add(VelinChrome.Text(entry.Category, 9.5, muted: true));
            contents.Children.Add(caption);
            var card = VelinChrome.Surface(contents, "TileBrush", 9, 4, "ChromeRimBrush");
            card.Margin = new Thickness(index == 1 ? 3 : 0, 0, index == 0 ? 3 : 0, 6);
            SetColumn(card, index);
            Children.Add(card);
        }
    }

    private static readonly Dictionary<(string Id, int Width), BitmapSource> ThumbnailCache = [];

    internal static FrameworkElement Artwork(SymbolEntry entry, int height, int width)
    {
        var image = new Border { Height = height, Width = width, HorizontalAlignment = HorizontalAlignment.Center };
        try
        {
            var key = (entry.Id, width);
            if (!ThumbnailCache.TryGetValue(key, out var bitmap))
            {
                bitmap = UI.Bitmap(Path.Combine(AppContext.BaseDirectory, "Resources", "Symbols", entry.Id + ".png"), width * 2);
                if (ThumbnailCache.Count >= 72) ThumbnailCache.Remove(ThumbnailCache.Keys.First());
                ThumbnailCache[key] = bitmap;
            }
            var artwork = new ImageBrush(bitmap) { Stretch = Stretch.Uniform };
            artwork.Freeze();
            image.OpacityMask = artwork;
            image.SetResourceReference(Border.BackgroundProperty, "TextBrush");
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException)
        {
            image.Child = VelinChrome.Text(entry.Glyph, 25, bold: true);
        }
        return image;
    }
}
