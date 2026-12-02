using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static KarimEldamatyWindows.VelinChrome;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private enum LibraryView { Home, All, Notebooks, Whiteboards, Recents, Favorites, Folder, Archive }

    private readonly LibraryOrganization organization;
    private readonly StackPanel libraryBody = new();
    private readonly StackPanel navigation = new(), quickAccess = new();
    private readonly TextBlock libraryHeading = VelinChrome.Text("Home", 28, bold: true);
    private readonly TextBlock librarySubtitle = VelinChrome.Text("Your notes, ready for today.", 12, muted: true);
    private Image workspaceLogo = null!;
    private TextBlock searchPlaceholder = null!;
    private Border librarySidebar = null!;
    private LibraryView libraryView = LibraryView.Home;
    private string? libraryFolder;
    private bool libraryGrid;
    private int typeFilter, sortOrder;
    private IReadOnlyList<ArchivedDrawing> archivedDrawings = [];
    private string? archiveError;

    private static readonly Lazy<BitmapSource> DarkLogo = new(() => LoadWorkspaceLogo("VelinDark.png"));
    private static readonly Lazy<BitmapSource> LightLogo = new(() => LoadWorkspaceLogo("VelinLight.png"));

    private static BitmapSource LoadWorkspaceLogo(string filename) =>
        UI.Bitmap(Path.Combine(AppContext.BaseDirectory, "Resources", "Branding", filename), 96);

    private void BuildHome()
    {
        home.SetResourceReference(Panel.BackgroundProperty, "LibraryBrush");
        home.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        home.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });

        var sidebar = new DockPanel { Margin = new Thickness(12, 14, 12, 11) };
        var top = new StackPanel();
        var brand = Row();
        workspaceLogo = new Image { Width = 33, Height = 33, Source = WindowsTheme.Dark ? DarkLogo.Value : LightLogo.Value };
        brand.Children.Add(workspaceLogo);
        var brandText = new StackPanel { Margin = new Thickness(11, 1, 0, 0) };
        brandText.Children.Add(VelinChrome.Text("Velin", 17, bold: true));
        brandText.Children.Add(VelinChrome.Text("My workspace", 10, muted: true));
        brand.Children.Add(brandText);
        brand.Margin = new Thickness(7, 0, 0, 19);
        top.Children.Add(brand);
        top.Children.Add(SidebarButton("add", "New notebook", ShowNotebookTemplates, "Ctrl+N", fill: "SubtleBrush"));
        top.Children.Add(SidebarButton("board", "New whiteboard", () => _ = NewBoardAsync("Dot grid")));
        top.Children.Add(UI.Spacer(11));
        VelinChrome.Place(sidebar, top, Dock.Top);

        var bottom = new StackPanel();
        bottom.Children.Add(VelinChrome.Surface(new Border { Height = 1 }, "ChromeRimBrush", 0));
        bottom.Children.Add(SidebarButton("archive", "Archived notes", () => _ = OpenArchiveAsync()));
        bottom.Children.Add(SidebarButton("link", "Connections", ShowConnections));
        var saved = VelinChrome.Content("disk", "Saved on this PC");
        saved.Opacity = .67;
        saved.Margin = new Thickness(9, 7, 0, 7);
        bottom.Children.Add(saved);
        bottom.Children.Add(SidebarButton("sliders", "Settings", ShowWorkspaceSettings));
        VelinChrome.Place(sidebar, bottom, Dock.Bottom);

        var sections = new StackPanel();
        sections.Children.Add(navigation);
        var folderHeader = new DockPanel { Margin = new Thickness(8, 21, 0, 3) };
        var newFolder = VelinChrome.Button(Icon("add", 14), "New folder", CreateLibraryFolder);
        VelinChrome.Place(folderHeader, newFolder, Dock.Right);
        folderHeader.Children.Add(VelinChrome.Text("Folders", 11, muted: true, bold: true));
        sections.Children.Add(folderHeader);
        sections.Children.Add(folders);
        var quickTitle = VelinChrome.Text("Quick access", 11, muted: true, bold: true);
        quickTitle.Margin = new Thickness(8, 20, 0, 8);
        sections.Children.Add(quickTitle);
        sections.Children.Add(quickAccess);
        sidebar.Children.Add(new ScrollViewer { Content = sections, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        librarySidebar = VelinChrome.Surface(sidebar, "SidebarBrush", 0);
        librarySidebar.Width = 236;
        home.Children.Add(librarySidebar);
        home.SizeChanged += (_, args) =>
        {
            if (!args.WidthChanged) return;
            bool compact = args.NewSize.Width < 750;
            librarySidebar.Width = compact ? 182 : 236;
            if (args.PreviousSize.Width == 0 || compact != (args.PreviousSize.Width < 750))
                librarySidebar.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        };

        var main = new DockPanel();
        Grid.SetColumn(main, 1);
        home.Children.Add(main);
        var header = new DockPanel { Margin = new Thickness(27, 17, 30, 3) };
        var actions = Row();
        var collapse = VelinChrome.Button(Icon("sidebar"), "Show or hide sidebar", () =>
            librarySidebar.Visibility = librarySidebar.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible);
        actions.Children.Add(collapse);
        actions.Children.Add(VelinChrome.Menu("sliders", null, "Note filters", PopulateLibrarySort, arrow: false, background: "SubtleBrush"));
        actions.Children.Add(VelinChrome.Menu("add", "New", "New note", menu =>
        {
            UI.Menu(menu, "New notebook", ShowNotebookTemplates);
            UI.Menu(menu, "New whiteboard", () => _ = NewBoardAsync("Dot grid"));
            UI.Menu(menu, "Templates", ShowNotebookTemplates);
            UI.Menu(menu, "Open a document…", () => _ = ImportDialogAsync());
            UI.Menu(menu, "Open a recording…", () => _ = ChooseReplayAsync());
        }, background: "SubtleBrush"));
        VelinChrome.Place(header, actions, Dock.Right);
        var heading = new StackPanel();
        var workspace = VelinChrome.Text("Y O U R   W O R K S P A C E", 9, bold: true);
        workspace.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        heading.Children.Add(workspace);
        libraryHeading.Margin = new Thickness(0, 5, 0, 2);
        heading.Children.Add(libraryHeading);
        heading.Children.Add(librarySubtitle);
        header.Children.Add(heading);
        VelinChrome.Place(main, header, Dock.Top);
        VelinChrome.Place(main, BuildSearch(), Dock.Top);
        libraryBody.Margin = new Thickness(27, 5, 30, 20);
        main.Children.Add(new ScrollViewer { Content = libraryBody, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    }

    private FrameworkElement BuildSearch()
    {
        var searchBar = new DockPanel();
        var icon = Icon("search", 16, "MutedBrush");
        icon.Margin = new Thickness(10, 0, 5, 0);
        VelinChrome.Place(searchBar, icon, Dock.Left);
        var shortcut = VelinChrome.Text("Ctrl+F", 10, muted: true);
        shortcut.Margin = new Thickness(7, 0, 10, 0);
        VelinChrome.Place(searchBar, shortcut, Dock.Right);
        var input = new Grid();
        search.Margin = new Thickness(0);
        search.Padding = new Thickness(4, 5, 4, 6);
        search.Background = Brushes.Transparent;
        search.BorderThickness = new Thickness(0);
        search.MinHeight = 34;
        search.VerticalContentAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(search, "Search your notes");
        input.Children.Add(search);
        searchPlaceholder = VelinChrome.Text("Search your notes", 13, muted: true);
        searchPlaceholder.IsHitTestVisible = false;
        searchPlaceholder.Margin = new Thickness(5, 0, 0, 0);
        input.Children.Add(searchPlaceholder);
        search.TextChanged += (_, _) =>
        {
            searchPlaceholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            searchDelay.Stop();
            searchDelay.Start();
        };
        searchBar.Children.Add(input);
        var bar = VelinChrome.Surface(searchBar, "TileBrush", 9, rim: "HoverRimBrush");
        bar.Margin = new Thickness(27, 21, 30, 17);
        return bar;
    }

    private static Button SidebarButton(string icon, string text, Action action, string? count = null,
        int depth = 0, string? fill = null)
    {
        var layout = new DockPanel();
        if (count != null)
            VelinChrome.Place(layout, VelinChrome.Text(count, 10, muted: true), Dock.Right);
        var artwork = Icon(icon, 14, fill == "ActiveBrush" ? "AccentBrush" : "MutedBrush");
        artwork.Margin = new Thickness(depth * 13, 0, 10, 0);
        VelinChrome.Place(layout, artwork, Dock.Left);
        layout.Children.Add(VelinChrome.Text(text, 12, bold: fill == "ActiveBrush"));
        var button = VelinChrome.Button(layout, text, action, fill);
        button.Height = 32;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.Margin = new Thickness(0, 0, 0, 1);
        return button;
    }

    private void RefreshAppearance()
    {
        themes.SelectedItem = WindowsTheme.Mode;
        workspaceLogo.Source = WindowsTheme.Dark ? DarkLogo.Value : LightLogo.Value;
        UpdateEditorGlass();
        if (editing) Canvas.Refresh();
        else RenderLibrary();
    }

    private void RecordOpened(Guid id)
    {
        organization.Opened[id] = SwiftDate.Now;
        organization.Save();
    }

    private void Navigate(LibraryView view, string? folder = null)
    {
        libraryView = view;
        libraryFolder = folder;
        searchDelay.Stop();
        search.Text = "";
        searchDelay.Stop();
        typeFilter = 0;
        pageLimit = 24;
        RenderLibrary();
    }

    private void RenderLibrary()
    {
        if (editing) return;
        var all = Store.Boards.ToList();
        var favorites = all.Where(b => organization.Favorites.Contains(b.Id)).ToList();
        var recent = all.OrderByDescending(b => organization.Opened.GetValueOrDefault(b.Id, b.Modified)).ToList();
        var namedFolders = organization.Folders.Select(f => f.Path)
            .Concat(all.Select(b => b.Folder).Where(f => f != "General"))
            .Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
        DrawSidebar(all, recent, favorites.Count, namedFolders);
        libraryBody.Children.Clear();
        libraryHeading.Text = libraryView switch
        {
            LibraryView.All => "All notes", LibraryView.Notebooks => "Notebooks",
            LibraryView.Whiteboards => "Whiteboards", LibraryView.Recents => "Recents",
            LibraryView.Favorites => "Favourites", LibraryView.Folder => ShortFolder(libraryFolder!),
            LibraryView.Archive => "Archived notes", _ => "Home"
        };
        librarySubtitle.Text = libraryView == LibraryView.Home ? "Your notes, ready for today." :
            libraryView == LibraryView.Archive ? "Restore a note to bring it back to your workspace." : "";

        var query = search.Text.Trim();
        bool Matches(Board b) => query.Length == 0 ||
            b.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            b.Folder.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            b.Notes.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
            b.Elements.Any(e => e.Kind == "text" && e.Text.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        if (libraryView == LibraryView.Archive)
        {
            DrawArchive(archivedDrawings.Where(item => Matches(item.Board)));
            return;
        }

        if (libraryView is LibraryView.Home or LibraryView.Folder) DrawLessonRecordings(query);

        if (libraryView == LibraryView.Home && query.Length == 0)
        {
            libraryBody.Children.Add(StarterCards(recent.FirstOrDefault()));
            if (all.Count == 0)
            {
                DrawEmptyLibrary();
                return;
            }
            if (favorites.Count > 0) DrawFavourites(favorites);
            if (namedFolders.Length > 0) DrawFolders(namedFolders, all);
            DrawTypeFilter();
        }

        var source = libraryView switch
        {
            LibraryView.Notebooks => all.Where(b => b.IsNotebook),
            LibraryView.Whiteboards => all.Where(b => !b.IsNotebook),
            LibraryView.Recents => recent,
            LibraryView.Favorites => favorites,
            LibraryView.Folder => all.Where(b => InFolder(b, libraryFolder!)),
            _ => (IEnumerable<Board>)all
        };
        if (typeFilter == 1) source = source.Where(b => b.IsNotebook);
        if (typeFilter == 2) source = source.Where(b => !b.IsNotebook);
        source = sortOrder switch
        {
            1 => source.OrderBy(b => b.Title, StringComparer.CurrentCultureIgnoreCase),
            2 => source.OrderBy(b => b.Modified),
            _ => source.OrderByDescending(b => libraryView == LibraryView.Recents
                ? organization.Opened.GetValueOrDefault(b.Id, b.Modified) : b.Modified)
        };
        var matches = source.Where(Matches).ToArray();
        DrawNoteList(matches, query.Length > 0 ? "Search results" :
            libraryView == LibraryView.Home ? "Recent notes" : "Notes");
        var notice = Store.Error ?? organization.Error;
        if (notice != null) libraryBody.Children.Add(UI.Text(notice, 11, true));
    }

    private void DrawLessonRecordings(string query)
    {
        var lessons = organization.Recordings.Where(item => libraryView != LibraryView.Folder ||
            string.Equals(item.Folder, libraryFolder, StringComparison.OrdinalIgnoreCase))
            .Where(item => Path.GetFileName(item.Path).Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .Take(12).ToArray();
        if (lessons.Length == 0) return;
        var section = Section("Lesson recordings");
        foreach (var lesson in lessons)
        {
            var title = Path.GetFileNameWithoutExtension(lesson.Path);
            section.Children.Add(Tile("file", title, lesson.Folder, () => _ = OpenArgumentAsync(lesson.Path)));
        }
        libraryBody.Children.Add(section);
    }

    private void DrawSidebar(List<Board> all, List<Board> recent, int favoriteCount, string[] namedFolders)
    {
        navigation.Children.Clear();
        var choices = new (LibraryView View, string Icon, string Label, string? Count)[]
        {
            (LibraryView.Home, "home", "Home", null), (LibraryView.All, "library", "All notes", all.Count.ToString()),
            (LibraryView.Notebooks, "notebook", "Notebooks", all.Count(b => b.IsNotebook).ToString()),
            (LibraryView.Whiteboards, "board", "Whiteboards", all.Count(b => !b.IsNotebook).ToString()),
            (LibraryView.Recents, "clock", "Recents", null), (LibraryView.Favorites, "star", "Favourites", favoriteCount.ToString())
        };
        foreach (var item in choices)
            navigation.Children.Add(SidebarButton(item.Icon, item.Label, () => Navigate(item.View), item.Count,
                fill: libraryView == item.View ? "ActiveBrush" : null));
        folders.Children.Clear();
        foreach (var folder in namedFolders)
            folders.Children.Add(SidebarButton("folder", ShortFolder(folder), () => Navigate(LibraryView.Folder, folder),
                depth: Math.Min(4, folder.Count(c => c == '/')), fill: libraryFolder == folder ? "ActiveBrush" : null));
        quickAccess.Children.Clear();
        foreach (var board in recent.Take(2))
            quickAccess.Children.Add(SidebarButton("file", board.Title, () => _ = OpenBoardAsync(board),
                organization.Favorites.Contains(board.Id) ? "★" : null));
    }

    private UIElement StarterCards(Board? latest)
    {
        var actions = new (string Icon, string Name, string Detail, Action Run)[]
        {
            ("notebook", "New notebook", "An A4 page for your notes", ShowNotebookTemplates),
            ("board", "New whiteboard", "An open space for ideas", () => _ = NewBoardAsync("Dot grid")),
            ("templates", "Templates", "Paper for every subject", ShowNotebookTemplates),
            ("file", "Open a document", "Write on PDF or drawings", () => _ = ImportDialogAsync())
        };
        var tiles = new Grid();
        int columnCount = latest == null ? 4 : 2;
        for (int column = 0; column < columnCount; column++)
            tiles.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        for (int row = 0; row < actions.Length / columnCount; row++)
            tiles.RowDefinitions.Add(new() { Height = GridLength.Auto });
        for (int i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            var tile = Tile(action.Icon, action.Name, action.Detail, action.Run, wrap: true);
            tile.Height = 70;
            tile.Margin = new Thickness(0, 0, i % columnCount == columnCount - 1 ? 0 : 9, 9);
            Grid.SetRow(tile, i / columnCount);
            Grid.SetColumn(tile, i % columnCount);
            tiles.Children.Add(tile);
        }
        if (latest == null) return tiles;
        var hero = new Grid();
        hero.ColumnDefinitions.Add(new() { Width = new GridLength(1.55, GridUnitType.Star) });
        hero.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(tiles, 1);
        hero.Children.Add(tiles);
        var cover = new DockPanel();
        var drawing = NotePreview(latest, 53, 76);
        drawing.Margin = new Thickness(1, 0, 17, 0);
        VelinChrome.Place(cover, drawing, Dock.Left);
        VelinChrome.Place(cover, Icon("open", 15, "AccentBrush"), Dock.Right);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var continuation = VelinChrome.Text("Continue writing", 11, bold: true);
        continuation.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        text.Children.Add(continuation);
        var name = VelinChrome.Text(latest.Title, 21, bold: true);
        name.Margin = new Thickness(0, 5, 0, 6);
        text.Children.Add(name);
        text.Children.Add(VelinChrome.Text(latest.Folder, 11, muted: true));
        cover.Children.Add(text);
        var continueButton = VelinChrome.Button(cover, $"Continue writing {latest.Title}", () => _ = OpenBoardAsync(latest), "TileBrush");
        continueButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        continueButton.Padding = new Thickness(17, 8, 17, 8);
        continueButton.Margin = new Thickness(0, 0, 13, 9);
        continueButton.SetResourceReference(Control.BorderBrushProperty, "ChromeRimBrush");
        hero.Children.Add(continueButton);
        return hero;
    }

    private static Button Tile(string icon, string name, string detail, Action action, bool wrap = false)
    {
        var content = new DockPanel();
        var badge = VelinChrome.Surface(Icon(icon, 19, "AccentBrush"), "ActiveBrush", 9);
        badge.Width = 34;
        badge.Height = 34;
        badge.Margin = new Thickness(0, 0, 10, 0);
        VelinChrome.Place(content, badge, Dock.Left);
        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(VelinChrome.Text(name, 13, bold: true));
        var caption = VelinChrome.Text(detail, 10.5, muted: true);
        if (wrap) caption.TextWrapping = TextWrapping.Wrap;
        caption.Margin = new Thickness(0, 3, 0, 0);
        labels.Children.Add(caption);
        content.Children.Add(labels);
        var tile = VelinChrome.Button(content, name, action, "TileBrush");
        tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        return tile;
    }

    private Image NotePreview(Board board, double width, double height)
    {
        var image = new Image { Width = width, Height = height, Stretch = Stretch.Uniform };
        try
        {
            if (!thumbnails.TryGetValue(board.Id, out var cached) || cached.Modified != board.Modified)
            {
                cached = (board.Modified, BoardExport.RenderBitmap(board, true, 320));
                thumbnails[board.Id] = cached;
                if (thumbnails.Count > 48) thumbnails.Remove(thumbnails.Keys.First(id => id != board.Id));
            }
            image.Source = cached.Image;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        return image;
    }

    private void DrawEmptyLibrary()
    {
        var empty = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 56, 0, 46) };
        var icon = VelinChrome.Surface(Icon("notebook", 27, "AccentBrush"), "ActiveBrush", 15);
        icon.Width = 52;
        icon.Height = 52;
        empty.Children.Add(icon);
        var heading = VelinChrome.Text("Start your next notebook", 22, bold: true);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        heading.Margin = new Thickness(0, 13, 0, 6);
        empty.Children.Add(heading);
        var caption = VelinChrome.Text("Choose a template or open a document to start writing.", 12, muted: true);
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        empty.Children.Add(caption);
        var actions = Row();
        actions.HorizontalAlignment = HorizontalAlignment.Center;
        actions.Margin = new Thickness(0, 15, 0, 0);
        actions.Children.Add(VelinChrome.Button(VelinChrome.Content("add", "New notebook"), "New notebook", ShowNotebookTemplates, "ActiveBrush"));
        actions.Children.Add(VelinChrome.Button(VelinChrome.Content("file", "Open a document"), "Open a document", () => _ = ImportDialogAsync()));
        empty.Children.Add(actions);
        libraryBody.Children.Add(empty);
        libraryBody.Children.Add(Tile("link", "Connect your apps", "Share notes with Craft, Notion and Microsoft Whiteboard.", ShowConnections));
        if ((Store.Error ?? organization.Error) is { } notice) libraryBody.Children.Add(UI.Text(notice, 11, true));
    }

    private void DrawFavourites(List<Board> favorites)
    {
        var heading = Section("Favourite notes");
        VelinChrome.Place(heading, VelinChrome.Button("View all", "View all favourites", () => Navigate(LibraryView.Favorites)), Dock.Right);
        heading.Children.Add(VelinChrome.Content("star", "Favourite notes"));
        libraryBody.Children.Add(heading);
        var cards = new WrapPanel();
        foreach (var board in favorites.Take(5))
        {
            var tile = Tile(board.IsNotebook ? "notebook" : "board", board.Title, board.Folder, () => _ = OpenBoardAsync(board));
            tile.Width = 188;
            tile.Height = 53;
            tile.Margin = new Thickness(0, 0, 10, 6);
            tile.ContextMenu = LibraryMenu(board);
            cards.Children.Add(tile);
        }
        libraryBody.Children.Add(cards);
    }

    private void DrawFolders(string[] paths, List<Board> boards)
    {
        var heading = Section("Folders");
        VelinChrome.Place(heading, VelinChrome.Button(Icon("add"), "Create a folder", CreateLibraryFolder), Dock.Right);
        heading.Children.Add(VelinChrome.Text("Folders", 14, bold: true));
        libraryBody.Children.Add(heading);
        var cards = new WrapPanel();
        foreach (var path in paths.Where(f => !f.Contains('/')).Take(8))
        {
            int count = boards.Count(b => InFolder(b, path));
            var tile = Tile("folder", ShortFolder(path), count == 1 ? "1 note" : $"{count} notes", () => Navigate(LibraryView.Folder, path));
            tile.Width = 188;
            tile.Height = 56;
            tile.Margin = new Thickness(0, 0, 10, 6);
            cards.Children.Add(tile);
        }
        libraryBody.Children.Add(cards);
    }

    private void DrawTypeFilter()
    {
        var filter = Row();
        var buttons = new[] { "All", "Notebooks", "Whiteboards" };
        for (int i = 0; i < buttons.Length; i++)
        {
            int selected = i;
            filter.Children.Add(VelinChrome.Button(buttons[i], "Show " + buttons[i].ToLowerInvariant(), () =>
            {
                typeFilter = selected;
                pageLimit = 24;
                RenderLibrary();
            }, selected == typeFilter ? "ActiveBrush" : null));
        }
        var group = VelinChrome.Surface(filter, "SubtleBrush", 8, 1);
        group.HorizontalAlignment = HorizontalAlignment.Left;
        group.Margin = new Thickness(0, 16, 0, 0);
        libraryBody.Children.Add(group);
    }

    private void DrawNoteList(Board[] matches, string title)
    {
        var heading = Section(title);
        var controls = Row();
        controls.Children.Add(VelinChrome.Menu("sliders", sortOrder == 1 ? "Name" : sortOrder == 2 ? "Oldest first" : "Recent first",
            "Sort notes", PopulateLibrarySort, background: "SubtleBrush"));
        controls.Children.Add(VelinChrome.Button(Icon("library"), "Grid view", () => { libraryGrid = true; RenderLibrary(); },
            libraryGrid ? "ActiveBrush" : null));
        controls.Children.Add(VelinChrome.Button(Icon("list"), "List view", () => { libraryGrid = false; RenderLibrary(); },
            libraryGrid ? null : "ActiveBrush"));
        VelinChrome.Place(heading, controls, Dock.Right);
        heading.Children.Add(VelinChrome.Content(null, $"{title}  {matches.Length}"));
        libraryBody.Children.Add(heading);
        if (matches.Length == 0)
        {
            libraryBody.Children.Add(UI.Text(search.Text.Length == 0 ? "There are no notes here yet." : "No notes match your search.", 13, true));
            return;
        }
        Panel list = libraryGrid ? new WrapPanel() : new StackPanel();
        foreach (var board in matches.Take(pageLimit))
            list.Children.Add(libraryGrid ? NoteGridCard(board) : NoteRow(board));
        libraryBody.Children.Add(list);
        if (matches.Length > pageLimit)
            libraryBody.Children.Add(VelinChrome.Button("Show more notes", "Show more notes", () => { pageLimit += 24; RenderLibrary(); }));
    }

    private FrameworkElement NoteRow(Board board)
    {
        var row = new DockPanel { LastChildFill = true, Height = 58 };
        bool isFavorite = organization.Favorites.Contains(board.Id);
        var more = VelinChrome.Menu("more", null, "More actions for " + board.Title,
            menu => FillLibraryMenu(menu, board), arrow: false);
        VelinChrome.Place(row, more, Dock.Right);
        var favorite = VelinChrome.Button(isFavorite ? "★" : Icon("star"), isFavorite ? "Remove favourite" : "Favourite note",
            () => ToggleFavourite(board.Id));
        favorite.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
        VelinChrome.Place(row, favorite, Dock.Right);
        var date = VelinChrome.Text(SwiftDate.ToDate(board.Modified).LocalDateTime.ToString("dd MMM", CultureInfo.CurrentCulture), 10, muted: true);
        date.Margin = new Thickness(6, 0, 10, 0);
        VelinChrome.Place(row, date, Dock.Right);
        var open = Tile(board.IsNotebook ? "notebook" : "board", board.Title, board.Folder, () => _ = OpenBoardAsync(board));
        open.ContextMenu = LibraryMenu(board);
        row.Children.Add(open);
        return VelinChrome.Surface(row, "TileBrush", 8);
    }

    private Button NoteGridCard(Board board)
    {
        var contents = new StackPanel { Width = 166 };
        contents.Children.Add(NotePreview(board, 166, 102));
        var title = VelinChrome.Text(board.Title, 13, bold: true);
        title.Margin = new Thickness(0, 7, 0, 2);
        contents.Children.Add(title);
        contents.Children.Add(VelinChrome.Text(board.Folder, 11, muted: true));
        var card = VelinChrome.Button(contents, board.Title, () => _ = OpenBoardAsync(board), "TileBrush");
        card.ContextMenu = LibraryMenu(board);
        card.Margin = new Thickness(0, 0, 10, 10);
        return card;
    }

    private static DockPanel Section(string name)
    {
        var section = new DockPanel { Margin = new Thickness(0, 10, 0, 8), MinHeight = 25 };
        AutomationProperties.SetName(section, name);
        return section;
    }

    private void PopulateLibrarySort(ContextMenu menu)
    {
        foreach (var (index, label) in new[] { (0, "Recent first"), (1, "Name"), (2, "Oldest first") })
        {
            var item = new MenuItem { Header = label, IsCheckable = true, IsChecked = sortOrder == index };
            item.Click += (_, _) => { sortOrder = index; RenderLibrary(); };
            menu.Items.Add(item);
        }
    }

    private async Task OpenArchiveAsync()
    {
        (archivedDrawings, archiveError) = await Store.ReadArchiveAsync();
        Navigate(LibraryView.Archive);
    }

    private void DrawArchive(IEnumerable<ArchivedDrawing> entries)
    {
        bool any = false;
        foreach (var entry in entries)
        {
            any = true;
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            VelinChrome.Place(row, VelinChrome.Button("Restore", "Restore " + entry.Board.Title, async () =>
            {
                if (!await Store.RestoreAsync(entry)) MessageBox.Show(this, Store.Error ?? "Couldn't restore the note.", "Archived notes");
                await OpenArchiveAsync();
            }), Dock.Right);
            row.Children.Add(VelinChrome.Text(entry.Board.Title, 13, bold: true));
            libraryBody.Children.Add(VelinChrome.Surface(row, "TileBrush", 8, 9));
        }
        if (!any) libraryBody.Children.Add(UI.Text("No archived notes to show.", 13, true));
        if (archiveError != null) libraryBody.Children.Add(UI.Text(archiveError, 11, true));
    }

    private void CreateLibraryFolder()
    {
        var value = UI.Prompt(this, "New folder", "Folder name", "");
        if (string.IsNullOrWhiteSpace(value)) return;
        var path = value.Trim();
        if (path.Length > 120 || path.Any(char.IsControl) ||
            path.Split('/').Any(p => string.IsNullOrWhiteSpace(p) || p.Trim() is "." or ".."))
        {
            MessageBox.Show(this, "Enter a folder name up to 120 characters.", "New folder");
            return;
        }
        if (!organization.Folders.Any(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)))
        {
            organization.Folders.Add(new(path));
            organization.Save();
        }
        Navigate(LibraryView.Folder, path);
    }

    private void ToggleFavourite(Guid id)
    {
        if (!organization.Favorites.Add(id)) organization.Favorites.Remove(id);
        organization.Save();
        RenderLibrary();
    }

    private ContextMenu LibraryMenu(Board board)
    {
        var menu = new ContextMenu();
        FillLibraryMenu(menu, board);
        return menu;
    }

    private void FillLibraryMenu(ContextMenu menu, Board board)
    {
        UI.Menu(menu, "Open", () => _ = OpenBoardAsync(board));
        UI.Menu(menu, organization.Favorites.Contains(board.Id) ? "Remove from favourites" : "Add to favourites", () => ToggleFavourite(board.Id));
        UI.Menu(menu, "Rename…", async () =>
        {
            var title = UI.Prompt(this, "Rename note", "Name", board.Title)?.Trim();
            if (string.IsNullOrEmpty(title) || title == board.Title) return;
            var copy = BoardCodec.Clone(board);
            copy.Title = title;
            copy.Modified = SwiftDate.Now;
            await Store.SaveAsync(copy);
        });
        UI.Menu(menu, "Duplicate", async () =>
        {
            var copy = BoardCodec.Clone(board);
            copy.Id = Guid.NewGuid();
            copy.Extra?.Remove(PdfSheet.BoardKey);
            copy.Title += " copy";
            copy.Created = copy.Modified = SwiftDate.Now;
            await Store.SaveAsync(copy);
        });
        UI.Menu(menu, "Move to folder…", async () =>
        {
            var folder = UI.Prompt(this, "Move to folder", "Folder name", board.Folder);
            if (folder == null) return;
            var copy = BoardCodec.Clone(board);
            copy.Folder = string.IsNullOrWhiteSpace(folder) ? "General" : folder.Trim();
            copy.Modified = SwiftDate.Now;
            await Store.SaveAsync(copy);
        });
        UI.Menu(menu, "Export editable .engboard", () => ExportBoard(board));
        UI.Menu(menu, "Archive note", async () =>
        {
            if (MessageBox.Show(this, "Move this note to Archived notes?", board.Title, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            if (!await Store.DeleteAsync(board)) MessageBox.Show(this, Store.Error ?? "Couldn't archive the note.", board.Title);
            thumbnails.Remove(board.Id);
        });
    }

    private static bool InFolder(Board board, string path) => string.Equals(board.Folder, path, StringComparison.OrdinalIgnoreCase) ||
        board.Folder.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase);

    private static string ShortFolder(string path) => path[(path.LastIndexOf('/') + 1)..];

    private void ShowWorkspaceSettings() => ShowWindow(new Window
    {
        Title = "Velin Settings", Width = 390, SizeToContent = SizeToContent.Height,
        MaxHeight = ScreenFit.WorkArea(this).Height,
        Content = new ScrollViewer { Content = SettingsContent(), VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
    });

    private UIElement SettingsContent()
    {
        var content = new StackPanel { Margin = new Thickness(19) };
        content.Children.Add(VelinChrome.Text("Appearance", 18, bold: true));
        var mode = new ComboBox { ItemsSource = themes.ItemsSource, SelectedItem = WindowsTheme.Mode };
        AutomationProperties.SetName(mode, "Appearance");
        mode.SelectionChanged += (_, _) => { if (mode.SelectedItem is string value) WindowsTheme.SetMode(value); };
        content.Children.Add(mode);
        UI.Check(content, "Reduce transparency", WindowsTheme.ReduceTransparency, WindowsTheme.SetReduceTransparency);
        content.Children.Add(UI.Button("Pen, tablet and shortcuts", ShowHelp));
        content.Children.Add(UI.Button("AI settings", () => ShowWindow(new AISettingsWindow(AISettingsConfig.Load()))));
        content.Children.Add(UI.Button("Check for updates…", () => ShowWindow(new WindowsUpdatesWindow())));
        content.Children.Add(UI.Button("Show note files", () => Process.Start(new ProcessStartInfo(Store.DirectoryPath) { UseShellExecute = true })));
        content.Children.Add(UI.Button("Velin website", () => ServiceUI.OpenWeb(ReleaseSupport.Website)));
        content.Children.Add(UI.Button("Send feedback", () => ServiceUI.OpenWeb(ReleaseSupport.Feedback)));
        content.Children.Add(UI.Text("Made by Karim Eldamaty", 11, true));
        return content;
    }

    private void ShowConnections()
    {
        var stack = new StackPanel { Margin = new Thickness(20) };
        stack.Children.Add(VelinChrome.Text("Connections", 20, bold: true));
        stack.Children.Add(UI.Text("Open a note to share its drawing or manage its links.", 12, true));
        stack.Children.Add(UI.Button("Open a note or PDF…", () => _ = ImportDialogAsync()));
        if (Store.Boards.FirstOrDefault() is { } recent)
            stack.Children.Add(UI.Button("Open " + recent.Title, () => _ = OpenBoardAsync(recent)));
        ShowWindow(new Window { Title = "Connections", Width = 385, SizeToContent = SizeToContent.Height, Content = stack });
    }
}
