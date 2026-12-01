using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using static KarimEldamatyWindows.VelinChrome;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private static readonly string[] GuideNames =
        ["Angle ruler", "Ruler", "45° triangle", "30° / 60° triangle", "360° protractor"];
    private int guideIndex;
    private Border guidePanel = null!;
    private Button guideButton = null!;
    private ComboBox guidePicker = null!;

    private void BuildGuidesMenu(ContextMenu menu)
    {
        for (int i = 0; i < GuideNames.Length; i++)
        {
            int index = i;
            var item = new MenuItem { Header = GuideNames[i], IsCheckable = true, IsChecked = guideIndex == i && guidePanel.IsVisible };
            item.Click += (_, _) => OpenGuide(index);
            menu.Items.Add(item);
        }
        UI.Menu(menu, "Hide guide", () => SetGuidePanelVisible(false));
    }

    private Border BuildGuidePanel()
    {
        var panel = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        Place(header, VelinChrome.Button("×", "Close drafting guides", () => SetGuidePanelVisible(false)), Dock.Right);
        header.Children.Add(VelinChrome.Content("ruler", "Drawing guides"));
        panel.Children.Add(header);
        var picker = new ComboBox { ItemsSource = GuideNames, SelectedIndex = guideIndex, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(picker, "Drafting guide");
        guidePicker = picker;
        panel.Children.Add(picker);
        var angleInput = new TextBox { Text = "0", FontSize = 16, MinWidth = 92, MaxLength = 20, VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(angleInput, "Guide angle in degrees");
        var sizeInput = new TextBox { Text = "100", Width = 71, MaxLength = 15 };
        AutomationProperties.SetName(sizeInput, "Guide size in millimetres");
        void RefreshFields(bool force = false)
        {
            if (force || !angleInput.IsKeyboardFocusWithin) angleInput.Text = Canvas.GuideAngle.ToString("0.##", CultureInfo.CurrentCulture);
            if (force || !sizeInput.IsKeyboardFocusWithin) sizeInput.Text = Canvas.GuideSize.ToString("0.##", CultureInfo.CurrentCulture);
        }
        void ApplyAngle()
        {
            if (TryReadGuideNumber(angleInput.Text.Trim().TrimEnd('°'), out double degrees))
                Canvas.GuideAngle = BoardCanvas.WrapGuideAngle(degrees);
            RefreshFields(true);
            Canvas.DrawDraftingGuide();
        }
        void ApplySize()
        {
            if (TryReadGuideNumber(sizeInput.Text, out double length)) Canvas.GuideSize = Math.Clamp(length, 1, 10000);
            RefreshFields(true);
            Canvas.DrawDraftingGuide();
        }
        Canvas.GuideMoved += () => RefreshFields();
        var angleRow = new DockPanel { Margin = new Thickness(0, 4, 0, 2) };
        Place(angleRow, VelinChrome.Text("Angle", 11, bold: true), Dock.Left);
        Place(angleRow, VelinChrome.Button("Apply", "Apply angle", ApplyAngle, "SubtleBrush"), Dock.Right);
        Place(angleRow, VelinChrome.Text("° ", 13), Dock.Right);
        angleRow.Children.Add(angleInput);
        angleInput.KeyDown += (_, e) => { if (e.Key == Key.Enter) { ApplyAngle(); e.Handled = true; } };
        panel.Children.Add(angleRow);
        panel.Children.Add(VelinChrome.Text("0° points right · 90° points up", 10, muted: true));
        var presets = Row();
        presets.Margin = new Thickness(0, 4, 0, 2);
        foreach (int value in new[] { 0, 30, 45, 60, 90 })
        {
            var button = VelinChrome.Button(value + "°", "Set guide to " + value + " degrees", () =>
            {
                Canvas.GuideAngle = value;
                RefreshFields(true);
                Canvas.DrawDraftingGuide();
            }, "SubtleBrush");
            button.Margin = new Thickness(0, 0, 3, 0);
            button.Padding = new Thickness(5, 1, 5, 1);
            button.MinHeight = 23;
            presets.Children.Add(button);
        }
        panel.Children.Add(presets);
        UI.Check(panel, "Only show the working edge", Canvas.GuideEdgeOnly, value =>
        {
            Canvas.GuideEdgeOnly = value;
            Canvas.DrawDraftingGuide();
        });
        var sizes = Row();
        var sizeLabel = VelinChrome.Text("Length", 11, bold: true);
        sizes.Children.Add(sizeLabel);
        sizes.Children.Add(VelinChrome.Button(Icon("minus", 12), "Shorten guide", () =>
        {
            Canvas.GuideSize = Math.Max(1, Canvas.GuideSize - 10);
            RefreshFields(true);
            Canvas.DrawDraftingGuide();
        }));
        sizes.Children.Add(sizeInput);
        sizes.Children.Add(VelinChrome.Text("mm", 10, muted: true));
        sizes.Children.Add(VelinChrome.Button(Icon("add", 12), "Lengthen guide", () =>
        {
            Canvas.GuideSize = Math.Min(10000, Canvas.GuideSize + 10);
            RefreshFields(true);
            Canvas.DrawDraftingGuide();
        }));
        sizeInput.LostKeyboardFocus += (_, _) => ApplySize();
        sizeInput.KeyDown += (_, e) => { if (e.Key == Key.Enter) { ApplySize(); e.Handled = true; } };
        panel.Children.Add(sizes);
        panel.Children.Add(VelinChrome.Button("Reset placement", "Reset guide placement", Canvas.ResetGuidePlacement));
        UI.Check(panel, "Snap pen and lines to the edge", Canvas.GuideSnapping, value => Canvas.GuideSnapping = value);
        var tip = VelinChrome.Text("Drag the handles to move, resize or rotate your guide.", 10, muted: true);
        tip.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(tip);
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedIndex < 0) return;
            guideIndex = picker.SelectedIndex;
            sizeLabel.Text = GuideNames[guideIndex] == "360° protractor" ? "Diameter" : "Length";
            Canvas.ShowDraftingGuide(GuideNames[guideIndex]);
        };
        var glass = VelinChrome.Surface(panel, "DockTintBrush", 14, 10, "DockRimBrush");
        glass.Width = 267;
        glass.Margin = new Thickness(12);
        glass.HorizontalAlignment = HorizontalAlignment.Left;
        glass.VerticalAlignment = VerticalAlignment.Top;
        glass.Visibility = Visibility.Collapsed;
        return glass;
    }

    private void OpenGuide(int index)
    {
        guideIndex = index;
        guidePicker.SelectedIndex = index;
        SetGuidePanelVisible(true);
    }

    private void SetGuidePanelVisible(bool visible)
    {
        guidePanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        Canvas.ShowDraftingGuide(visible ? GuideNames[guideIndex] : null);
        if (visible) guideButton.SetResourceReference(Control.BackgroundProperty, "ActiveBrush");
        else guideButton.ClearValue(Control.BackgroundProperty);
    }

    private static bool TryReadGuideNumber(string input, out double value) =>
        (double.TryParse(input, NumberStyles.Float, CultureInfo.CurrentCulture, out value)
        || double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) && double.IsFinite(value);
}
