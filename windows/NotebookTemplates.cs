using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using static KarimEldamatyWindows.VelinChrome;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private static readonly NotebookTemplate[] Templates =
    [
        new("Blank", "A clear page for any idea", "Writing", "Plain", 20),
        new("Ruled notes", "7 mm writing lines", "Writing", "Lined", 28),
        new("Dot grid", "5 mm dots", "Drawing", "Dot grid", 20),
        new("5 mm squares", "5 mm grid", "Maths", "Square grid", 20),
        new("1 mm graph", "1 mm grid", "Maths", "Square grid", 4),
        new("2 mm graph", "2 mm grid", "Maths", "Square grid", 8),
        new("Engineering pad", "Title block and scale", "Drawing", "Engineering sheet", 20),
        new("Blueprint", "Dark technical paper", "Drawing", "Blueprint", 20),
        new("Ruled with margin", "Writing lines and margin", "Writing", "Ruled with margin", 28),
        new("Ivory paper", "Warm plain paper", "Writing", "Ivory paper", 20),
        new("Two-column notes", "Notes and definitions", "Writing", "Two-column notes", 28),
        new("Coordinate grid", "Plot with axes", "Maths", "Coordinate grid", 20),
        new("Hex graph", "Hexagonal grid", "Maths", "Hex graph", 20),
        new("Polar grid", "Radial lines and circles", "Maths", "Polar grid", 20),
        new("Isometric", "30° sketching", "Drawing", "Isometric", 20),
        new("Music staves", "Five-line staves", "Writing", "Blank music staves", 28),
        new("Dark board", "A dark blank page", "Drawing", "Dark board", 20)
    ];

    private static readonly (string Name, double Width, double Height)[] PageSizes =
        [("A4", 840, 1188), ("A5", 592, 840), ("A3", 1188, 1680), ("Letter", 863.6, 1117.6)];

    private sealed record NotebookTemplate(string Name, string Detail, string Category, string Background, double Spacing);

    private void ShowNotebookTemplates()
    {
        Canvas.FinishStroke();
        var dialog = new Window
        {
            Owner = this, Title = "New notebook", Width = Math.Min(910, ActualWidth - 30),
            Height = Math.Min(654, ActualHeight - 30), MinWidth = 645, MinHeight = 494,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var layout = new DockPanel { Margin = new Thickness(25, 20, 25, 18) };
        layout.SetResourceReference(Panel.BackgroundProperty, "LibraryBrush");
        var header = new StackPanel();
        var heading = VelinChrome.Text("New notebook", 20, bold: true);
        heading.Margin = new Thickness(0, 0, 0, 14);
        header.Children.Add(heading);
        var nameRow = new DockPanel { Margin = new Thickness(0, 0, 0, 9) };
        var folder = new ComboBox
        {
            ItemsSource = new[] { "General" }.Concat(organization.Folders.Select(f => f.Path))
                .Concat(Store.Boards.Select(b => b.Folder)).Distinct(StringComparer.OrdinalIgnoreCase),
            SelectedItem = libraryFolder ?? "General", Width = 152
        };
        AutomationProperties.SetName(folder, "Folder");
        VelinChrome.Place(nameRow, folder, Dock.Right);
        var folderLabel = VelinChrome.Text("Folder", 12);
        folderLabel.Margin = new Thickness(13, 0, 5, 0);
        VelinChrome.Place(nameRow, folderLabel, Dock.Right);
        var name = new TextBox { Text = "Untitled notebook", MaxLength = 160 };
        AutomationProperties.SetName(name, "Notebook name");
        nameRow.Children.Add(name);
        header.Children.Add(nameRow);

        var filters = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var right = Row();
        var pageSize = new ComboBox { ItemsSource = PageSizes.Select(p => p.Name), SelectedIndex = 0, Width = 70 };
        AutomationProperties.SetName(pageSize, "Page size");
        var landscape = new CheckBox { Content = "Landscape", Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(VelinChrome.Text("Page size", 12));
        right.Children.Add(pageSize);
        right.Children.Add(landscape);
        VelinChrome.Place(filters, right, Dock.Right);
        var controls = Row();
        var category = new ComboBox { ItemsSource = new[] { "All templates", "Writing", "Drawing", "Maths" }, SelectedIndex = 0, Width = 130 };
        AutomationProperties.SetName(category, "Template category");
        controls.Children.Add(category);
        var query = new TextBox { Width = 148, ToolTip = "Find a template" };
        AutomationProperties.SetName(query, "Find a template");
        controls.Children.Add(query);
        filters.Children.Add(controls);
        header.Children.Add(filters);
        VelinChrome.Place(layout, header, Dock.Top);

        var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        var create = VelinChrome.Button("Create notebook", "Create notebook", () => dialog.DialogResult = true, "ActiveBrush");
        create.IsDefault = true;
        var cancel = VelinChrome.Button("Cancel", "Cancel", () => dialog.DialogResult = false, "SubtleBrush");
        cancel.IsCancel = true;
        VelinChrome.Place(footer, create, Dock.Right);
        VelinChrome.Place(footer, cancel, Dock.Right);
        footer.Children.Add(VelinChrome.Text("You can change paper from the drawing’s Paper menu.", 11, muted: true));
        VelinChrome.Place(layout, footer, Dock.Bottom);

        var cards = new WrapPanel();
        var scroller = new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        layout.Children.Add(scroller);
        var selected = Templates[0];
        var buttons = new Dictionary<NotebookTemplate, Button>();
        void MarkSelected()
        {
            foreach (var (template, button) in buttons)
            {
                button.BorderThickness = new Thickness(template == selected ? 1.7 : .7);
                button.SetResourceReference(Control.BorderBrushProperty, template == selected ? "AccentBrush" : "ChromeRimBrush");
            }
        }
        void FilterTemplates()
        {
            cards.Children.Clear();
            buttons.Clear();
            foreach (var template in Templates.Where(t =>
                (category.SelectedIndex <= 0 || t.Category == category.SelectedItem as string) &&
                (t.Name + " " + t.Detail).Contains(query.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)))
            {
                var content = new StackPanel();
                content.Children.Add(TemplatePreview(template));
                var label = VelinChrome.Text(template.Name, 13, bold: true);
                label.Margin = new Thickness(0, 8, 0, 3);
                content.Children.Add(label);
                content.Children.Add(VelinChrome.Text(template.Detail, 10.5, muted: true));
                var card = VelinChrome.Button(content, template.Name, () => { selected = template; MarkSelected(); }, "TileBrush");
                card.Width = 151;
                card.Height = 171;
                card.Padding = new Thickness(8);
                card.Margin = new Thickness(0, 0, 9, 9);
                card.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                buttons.Add(template, card);
                cards.Children.Add(card);
            }
            if (buttons.Count > 0 && !buttons.ContainsKey(selected)) selected = buttons.Keys.First();
            create.IsEnabled = buttons.Count > 0;
            if (buttons.Count == 0) cards.Children.Add(UI.Text("No templates match your search.", 13, true));
            MarkSelected();
        }
        category.SelectionChanged += (_, _) => FilterTemplates();
        query.TextChanged += (_, _) => FilterTemplates();
        FilterTemplates();
        dialog.Content = layout;
        dialog.SetResourceReference(BackgroundProperty, "LibraryBrush");
        dialog.Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
        if (dialog.ShowDialog() != true) return;
        var page = PageSizes[Math.Max(0, pageSize.SelectedIndex)];
        var board = CreateNotebook(name.Text, folder.SelectedItem as string ?? "General", selected.Background, selected.Spacing,
            landscape.IsChecked == true ? page.Height : page.Width, landscape.IsChecked == true ? page.Width : page.Height);
        _ = SaveNewBoardAsync(board);
    }

    private static Image TemplatePreview(NotebookTemplate template)
    {
        var board = CreateNotebook(template.Name, "General", template.Background, Math.Max(5, template.Spacing * .64), 160, 135);
        var preview = new DrawingGroup();
        using (var dc = preview.Open()) BoardRenderer.DrawBackground(dc, board, new Rect(0, 0, 160, 135), 1);
        preview.Freeze();
        return new Image { Source = new DrawingImage(preview), Height = 110, Stretch = Stretch.Fill };
    }

    internal static Board CreateNotebook(string title, string folder, string background, double spacing = 20,
        double width = 840, double height = 1188) => new()
    {
        Title = string.IsNullOrWhiteSpace(title) ? "Untitled notebook" : title.Trim(),
        CanvasMode = "paper", Folder = folder, Background = background, GridSpacing = spacing,
        Width = width, Height = height
    };

    public async Task NewBoardAsync(string background = "Dot grid", bool sketch = false)
    {
        var created = await SaveNewBoardAsync(new Board
        {
            Title = "Untitled whiteboard", Background = background, GridSpacing = 28, Folder = libraryFolder ?? "General"
        });
        if (created && sketch) ShowWindow(new Sketch3DWindow(Session));
    }

    private async Task<bool> SaveNewBoardAsync(Board board)
    {
        if (!await SaveBeforeLeavingAsync()) return false;
        if (!await Store.SaveAsync(board))
        {
            MessageBox.Show(this, Store.Error ?? "Could not create the note.", "Velin");
            return false;
        }
        await OpenBoardAsync(board);
        return editing && Session.Board.Id == board.Id;
    }
}
