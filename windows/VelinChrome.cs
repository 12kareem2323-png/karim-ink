using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace KarimEldamatyWindows;

internal static class VelinChrome
{
    // Command artwork in a common 20-point coordinate system.
    private static readonly Dictionary<string, string> Paths = new()
    {
        ["add"] = "M10,3 L10,17 M3,10 L17,10",
        ["minus"] = "M4,10 L16,10",
        ["home"] = "M2,9 L10,2 18,9 M4.5,8 L4.5,17 8,17 8,12 12,12 12,17 15.5,17 15.5,8",
        ["library"] = "M3,3 L8,3 8,8 3,8 Z M12,3 L17,3 17,8 12,8 Z M3,12 L8,12 8,17 3,17 Z M12,12 L17,12 17,17 12,17 Z",
        ["sidebar"] = "M3,3 L17,3 17,17 3,17 Z M8,3 L8,17 M10,7 L15,7 M10,10 L15,10",
        ["notebook"] = "M16,17 L5,17 Q3,17 3,15 L3,4 Q3,2 5,2 L16,2 16,14 5,14 Q3,14 3,15 M6,2 L6,14",
        ["board"] = "M6,3 L3,3 2,4 2,7 M8,3 L12,3 M14,3 L17,3 18,4 18,7 M18,9 L18,12 M18,14 L18,16 17,17 14,17 M12,17 L8,17 M6,17 L3,17 2,16 2,14 M2,12 L2,9",
        ["templates"] = "M6,14 L3,14 Q2,14 2,13 L2,4 Q2,3 3,3 L14,3 Q15,3 15,4 L15,6 M6,6 L17,6 Q18,6 18,7 L18,16 Q18,17 17,17 L6,17 Q5,17 5,16 L5,7 Q5,6 6,6 Z",
        ["file"] = "M5,2 L12,2 16,6 16,18 5,18 Z M12,2 L12,6 16,6 M7,10 L13,10 M7,13 L13,13",
        ["folder"] = "M2,5 L8,5 10,7 18,7 17,16 2,16 Z",
        ["archive"] = "M3,6 L17,6 17,16 3,16 Z M2,3 L18,3 18,6 2,6 Z M7,10 L13,10",
        ["clock"] = "M18,10 A8,8 0 1 1 2,10 A8,8 0 1 1 18,10 M10,5 L10,10 13,12",
        ["star"] = "M10,2 L12.6,7.2 18.5,8.1 14.2,12.3 15.2,18.1 10,15.4 4.8,18.1 5.8,12.3 1.5,8.1 7.4,7.2 Z",
        ["search"] = "M14,8.5 A5.5,5.5 0 1 1 3,8.5 A5.5,5.5 0 1 1 14,8.5 M13,13 L17,17",
        ["sliders"] = "M2,5 L7,5 M10,5 L18,5 M7,3 L7,7 M2,10 L13,10 M16,10 L18,10 M13,8 L13,12 M2,15 L5,15 M8,15 L18,15 M5,13 L5,17",
        ["link"] = "M8,6 L11,3 Q13,1 16,3 Q19,6 17,8 L14,11 M12,14 L9,17 Q6,19 3,16 Q1,13 3,11 L6,8 M7,13 L13,7",
        ["disk"] = "M4,6 L16,6 18,13 18,16 2,16 2,13 Z M2,13 L18,13 M5,14.5 L6,14.5",
        ["sun"] = "M14,10 A4,4 0 1 1 6,10 A4,4 0 1 1 14,10 M10,1 L10,4 M10,16 L10,19 M1,10 L4,10 M16,10 L19,10 M3.5,3.5 L5.5,5.5 M14.5,14.5 L16.5,16.5 M3.5,16.5 L5.5,14.5 M14.5,5.5 L16.5,3.5",
        ["moon"] = "M15,14 A7.5,7.5 0 1 1 8,3 A7.5,7.5 0 0 0 17,12 Z",
        ["down"] = "M4,7 L10,13 16,7",
        ["next"] = "M7,4 L13,10 7,16",
        ["open"] = "M4,16 L16,4 M8,4 L16,4 16,12",
        ["more"] = "M3,10 L4,10 M9.5,10 L10.5,10 M16,10 L17,10",
        ["undo"] = "M8,3 L3,8 8,13 M3,8 L12,8 Q17,8 17,13 Q17,16 13,17",
        ["redo"] = "M12,3 L17,8 12,13 M17,8 L8,8 Q3,8 3,13 Q3,16 7,17",
        ["paper"] = "M2,4 L18,4 18,16 2,16 Z M2,8 L18,8 M2,12 L18,12 M7,4 L7,16 M13,4 L13,16",
        ["pdf"] = "M5,2 L13,2 17,6 17,18 5,18 Z M13,2 L13,6 17,6 M7,15 L10,10 13,14 15,13",
        ["expand"] = "M3,8 L3,3 8,3 M3,3 L8,8 M12,17 L17,17 17,12 M17,17 L12,12",
        ["export"] = "M7,8 L4,8 4,18 16,18 16,8 13,8 M10,13 L10,2 M6.5,5.5 L10,2 13.5,5.5",
        ["lasso"] = "M16,8 Q16,3 10,3 Q3,3 2,8 Q1,13 7,14 Q14,15 17,11 Q17,9 14,9 Q10,10 10,14 Q9,17 13,18",
        ["pen"] = "M4,18 L8.5,4 10,1.5 11.5,4 16,18 M7,9 L13,9",
        ["marker"] = "M3,16 L5,10 13,2 17,6 9,14 Z M5,10 L9,14 M3,18 L17,18",
        ["eraser"] = "M2,12 L12,2 Q13,1 14,2 L18,6 Q19,7 18,8 L8,18 Z M6,8 L12,14",
        ["shapes"] = "M8,14 A6,6 0 1 1 13,6 M8,7 L18,7 18,17 8,17 Z",
        ["ruler"] = "M2,5 L18,5 Q19,5 19,6 L19,14 Q19,15 18,15 L2,15 Q1,15 1,14 L1,6 Q1,5 2,5 Z M5,5 L5,11 M8,5 L8,9 M11,5 L11,11 M14,5 L14,9 M17,5 L17,11",
        ["spark"] = "M10,4 Q10,10 16,11 Q10,11 10,17 Q9,11 3,11 Q9,10 10,4 Z M15,2 L15,6 M13,4 L17,4 M4,2 L4,6 M2,4 L6,4",
        ["check"] = "M3,10 L8,15 17,5",
        ["pulse"] = "M2,9 L2,11 M5,6 L5,14 M8,4 L8,16 M11,2 L11,18 M14,6 L14,14 M17,8 L17,12",
        ["list"] = "M2,4 L3,4 M2,10 L3,10 M2,16 L3,16 M6,4 L18,4 M6,10 L18,10 M6,16 L18,16"
    };

    public static TextBlock Text(string text, double size = 13, bool muted = false, bool bold = false)
    {
        var label = new TextBlock
        {
            Text = text, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, muted ? "MutedBrush" : "TextBrush");
        return label;
    }

    public static FrameworkElement Icon(string name, double size = 16, string colour = "TextBrush")
    {
        if (name == "type") return new TextBlock { Text = "Aa", FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        var path = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(Paths[name]), Stretch = Stretch.None, StrokeThickness = 1.35,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false
        };
        path.SetResourceReference(Shape.StrokeProperty, colour);
        var art = new Canvas { Width = 20, Height = 20, IsHitTestVisible = false };
        art.Children.Add(path);
        return new Viewbox { Width = size, Height = size, Child = art, IsHitTestVisible = false };
    }

    public static StackPanel Row() => new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

    public static FrameworkElement Content(string? icon, string? label, bool arrow = false, bool accent = false)
    {
        var row = Row();
        if (icon != null) row.Children.Add(Icon(icon, 16, accent ? "AccentBrush" : "TextBrush"));
        if (label != null)
        {
            var text = Text(label, 12, bold: true);
            text.Margin = new Thickness(icon == null ? 0 : 5, 0, 0, 0);
            row.Children.Add(text);
        }
        if (arrow)
        {
            var chevron = Icon("down", 11, "AccentBrush");
            chevron.Margin = new Thickness(5, 0, 0, 0);
            row.Children.Add(chevron);
        }
        return row;
    }

    public static Button Button(object content, string name, Action action, string? background = null)
    {
        var button = UI.Button(content, action);
        Style(button, name, background);
        return button;
    }

    public static void Style(Button button, string name, string? background = null)
    {
        button.SetResourceReference(FrameworkElement.StyleProperty, "ChromeButton");
        AutomationProperties.SetName(button, name);
        button.ToolTip = name;
        if (background != null) button.SetResourceReference(Control.BackgroundProperty, background);
    }

    public static Button Menu(string? icon, string? label, string name, Action<ContextMenu> populate,
        bool arrow = true, string? background = null)
    {
        var button = new Button { Content = Content(icon, label, arrow, true) };
        Style(button, name, background);
        button.Click += (_, _) =>
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };
            populate(menu);
            menu.IsOpen = true;
        };
        return button;
    }

    public static Border Surface(UIElement child, string background, double radius = 10, double padding = 0,
        string? rim = null)
    {
        var border = new Border { Child = child, CornerRadius = new CornerRadius(radius), Padding = new Thickness(padding) };
        border.SetResourceReference(Border.BackgroundProperty, background);
        if (rim != null)
        {
            border.SetResourceReference(Border.BorderBrushProperty, rim);
            border.BorderThickness = new Thickness(.7);
        }
        return border;
    }

    public static void Place(Panel parent, UIElement child, Dock side)
    {
        DockPanel.SetDock(child, side);
        parent.Children.Add(child);
    }
}
