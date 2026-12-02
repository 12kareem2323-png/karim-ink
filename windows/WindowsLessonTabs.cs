using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private sealed record LessonTab(string Key, Guid BoardId);
    private readonly List<LessonTab> lessonTabs = [];
    private readonly StackPanel lessonTabRow = VelinChrome.Row();

    private Border BuildLessonBar()
    {
        var bar = new DockPanel { Margin = new Thickness(8, 2, 8, 2), MinHeight = 31 };
        var record = BuildLessonRecordingButton();
        DockPanel.SetDock(record, Dock.Right);
        bar.Children.Add(record);

        var open = VelinChrome.Button(VelinChrome.Icon("add", 15), "Open a lesson file", () => _ = ImportDialogAsync());
        DockPanel.SetDock(open, Dock.Right);
        open.Margin = new Thickness(3, 0, 5, 0);
        bar.Children.Add(open);
        var tabs = new ScrollViewer
        {
            Content = lessonTabRow, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.HorizontalOnly
        };
        AutomationProperties.SetName(tabs, "Open lesson tabs");
        bar.Children.Add(tabs);
        return VelinChrome.Surface(bar, "ChromeBrush", 0, rim: "ChromeRimBrush");
    }

    private static string LessonTabKey(Board board) => PdfSheet.Read(board) is { } page ? page.Digest : board.Id.ToString("N");

    private void TrackLessonTab(Board board)
    {
        var tab = new LessonTab(LessonTabKey(board), board.Id);
        int index = lessonTabs.FindIndex(existing => existing.Key == tab.Key);
        if (index < 0) lessonTabs.Add(tab);
        else lessonTabs[index] = tab;
        RenderLessonTabs();
    }

    private Board? TabBoard(LessonTab tab) => editing && Session.Board.Id == tab.BoardId
        ? Session.Board : Store.Boards.FirstOrDefault(board => board.Id == tab.BoardId);

    private void RenderLessonTabs()
    {
        lessonTabRow.Children.Clear();
        lessonTabs.RemoveAll(tab => TabBoard(tab) is null);
        foreach (var tab in lessonTabs)
        {
            var board = TabBoard(tab)!;
            bool active = editing && Session.Board.Id == tab.BoardId;
            string name = PdfSheet.Read(board) is { } page ? Path.GetFileNameWithoutExtension(page.Name) : board.Title;
            var label = VelinChrome.Text(name, 12, bold: active);
            label.MaxWidth = 178;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            var open = VelinChrome.Button(label, $"Open tab {name}", () =>
            {
                if (TabBoard(tab) is { } current) _ = OpenBoardAsync(current);
            });
            var close = VelinChrome.Button("×", $"Close tab {name}", () => _ = CloseLessonTabAsync(tab));
            close.Padding = new Thickness(5, 0, 5, 0);
            var row = VelinChrome.Row();
            row.Children.Add(open); row.Children.Add(close);
            var pill = VelinChrome.Surface(row, active ? "ActiveBrush" : "TileBrush", 9, rim: "ChromeRimBrush");
            pill.Margin = new Thickness(0, 0, 4, 0);
            lessonTabRow.Children.Add(pill);
        }
    }

    private async Task CloseLessonTabAsync(LessonTab tab)
    {
        if (editing && Session.Board.Id == tab.BoardId)
        {
            var next = lessonTabs.Where(item => item.Key != tab.Key).Reverse().Select(TabBoard).FirstOrDefault(board => board is not null);
            if (next is null) await HomeAsync();
            else await OpenBoardAsync(next);
            if (editing && Session.Board.Id == tab.BoardId) return;
        }
        lessonTabs.Remove(tab);
        RenderLessonTabs();
    }
}
