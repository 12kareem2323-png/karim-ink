using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private sealed record LessonTab(string Key, string Label, string Icon, Guid? BoardId = null, string? Folder = null);

    private readonly List<LessonTab> lessonTabs = [];
    private readonly StackPanel lessonTabsRow = VelinChrome.Row();
    private string? activeLessonTab;

    private void BuildLessonBar()
    {
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(home, 1);
        Grid.SetRow(editor, 1);

        var bar = new DockPanel { MinHeight = 38, Margin = new Thickness(8, 3, 8, 3) };
        VelinChrome.Place(bar, BuildWindowModeButton(), Dock.Right);
        VelinChrome.Place(bar, BuildLessonRecordingControls(), Dock.Right);
        var tabs = new ScrollViewer
        {
            Content = lessonTabsRow,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            PanningMode = PanningMode.HorizontalOnly
        };
        bar.Children.Add(tabs);
        root.Children.Add(VelinChrome.Surface(bar, "ChromeBrush", 0, rim: "ChromeRimBrush"));
        RefreshLessonTabs();
        PreviewKeyDown += LessonKeys;
        title.LostKeyboardFocus += (_, _) => { if (editing) RememberLessonBoard(Session.Board); };
    }

    private void RememberLessonBoard(Board board)
    {
        var pdf = PdfSheet.Read(board);
        var key = pdf is null ? $"board:{board.Id}" : $"pdf:{pdf.Digest}";
        var tab = pdf is null
            ? new LessonTab(key, board.Title, board.IsNotebook ? "notebook" : "board", board.Id)
            : new LessonTab(key, pdf.Name, "pdf", board.Id);
        SelectLessonTab(tab);
        if (recording is not null) lessonRecordingBoard = board;
    }

    private void RememberLessonLibrary()
    {
        if (libraryView == LibraryView.Folder && libraryFolder is { } folder)
        {
            SelectLessonTab(new LessonTab("folder:" + folder, ShortFolder(folder), "folder", Folder: folder));
            return;
        }
        activeLessonTab = null;
        RefreshLessonTabs();
    }

    private void SelectLessonTab(LessonTab tab)
    {
        int index = lessonTabs.FindIndex(item => item.Key == tab.Key);
        if (index >= 0) lessonTabs[index] = tab;
        else lessonTabs.Add(tab);
        activeLessonTab = tab.Key;
        RefreshLessonTabs();
    }

    private void RefreshLessonTabs()
    {
        lessonTabsRow.Children.Clear();
        var homeTab = VelinChrome.Button(VelinChrome.Content("library", "Library"), "Open Library",
            () => _ = SwitchLessonTabAsync(null), activeLessonTab is null ? "ActiveBrush" : "TileBrush");
        homeTab.Margin = new Thickness(0, 0, 4, 0);
        lessonTabsRow.Children.Add(homeTab);
        foreach (var tab in lessonTabs)
        {
            var label = VelinChrome.Text(tab.Label, 12, bold: tab.Key == activeLessonTab);
            label.MaxWidth = 145;
            label.Margin = new Thickness(5, 0, 0, 0);
            var content = VelinChrome.Row();
            content.Children.Add(VelinChrome.Icon(tab.Icon, 13));
            content.Children.Add(label);

            var row = VelinChrome.Row();
            var open = VelinChrome.Button(content, "Switch to " + tab.Label, () => _ = SwitchLessonTabAsync(tab));
            row.Children.Add(open);
            var close = VelinChrome.Button("×", "Close tab " + tab.Label, () => _ = CloseLessonTabAsync(tab));
            close.Padding = new Thickness(5, 0, 6, 0);
            row.Children.Add(close);
            var tile = VelinChrome.Surface(row, tab.Key == activeLessonTab ? "ActiveBrush" : "TileBrush", 6);
            tile.Margin = new Thickness(0, 0, 4, 0);
            lessonTabsRow.Children.Add(tile);
            if (tab.Key == activeLessonTab)
            {
                // Scroll to the new or selected tab after its width has been measured.
                _ = tile.Dispatcher.InvokeAsync(() => tile.BringIntoView(), DispatcherPriority.Loaded);
            }
        }
    }

    private async Task SwitchLessonTabAsync(LessonTab? tab)
    {
        try
        {
            if (tab?.BoardId is { } id)
            {
                var board = Store.Boards.FirstOrDefault(item => item.Id == id);
                if (board is null)
                {
                    await CloseLessonTabAsync(tab);
                    return;
                }
                await OpenBoardAsync(board);
            }
            else
            {
                if (editing) await HomeAsync();
                if (!editing) Navigate(tab?.Folder is null ? LibraryView.Home : LibraryView.Folder, tab?.Folder);
            }
        }
        catch (Exception error) { UI.Error(this, error); }
    }

    private async Task CloseLessonTabAsync(LessonTab tab)
    {
        if (tab.Key == activeLessonTab)
        {
            await SwitchLessonTabAsync(null);
            if (tab.Key == activeLessonTab) return;
        }
        lessonTabs.RemoveAll(item => item.Key == tab.Key);
        RefreshLessonTabs();
    }

    private async void LessonKeys(object sender, KeyEventArgs args)
    {
        var modifiers = args.KeyboardDevice.Modifiers;
        if (args.Key == Key.R && modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            args.Handled = true;
            if (!args.IsRepeat) await ToggleLessonRecordingAsync();
            return;
        }
        if (args.Key != Key.Tab || (modifiers != ModifierKeys.Control && modifiers != (ModifierKeys.Control | ModifierKeys.Shift)))
            return;
        if (lessonTabs.Count == 0) return;
        args.Handled = true;
        int position = activeLessonTab is null ? 0 : lessonTabs.FindIndex(tab => tab.Key == activeLessonTab) + 1;
        int count = lessonTabs.Count + 1;
        int direction = modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1;
        int next = (position + direction + count) % count;
        await SwitchLessonTabAsync(next == 0 ? null : lessonTabs[next - 1]);
    }
}
