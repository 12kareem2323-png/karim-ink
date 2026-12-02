using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace KarimEldamatyWindows;

public sealed partial class MainWindow
{
    private const double PreferredWindowWidth = 1370;
    private const double PreferredWindowHeight = 880;
    private ScreenFit.PixelRectangle windowedBounds;
    private Button? windowModeButton;
    private int? exitTouchId;
    private Point exitTouchStart;

    internal bool IsFullScreen { get; private set; }

    private void TrackWindowMode(bool startFullScreen)
    {
        Width = PreferredWindowWidth;
        Height = PreferredWindowHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ScreenFit.Track(this, 510, 330, () => IsFullScreen);
        PreviewTouchDown += OnExitTouchDown;
        PreviewTouchMove += OnExitTouchMove;
        PreviewTouchUp += (_, args) =>
        {
            if (exitTouchId == args.TouchDevice.Id) exitTouchId = null;
        };
        Loaded += OpenInitialWindow;

        void OpenInitialWindow(object sender, RoutedEventArgs args)
        {
            Loaded -= OpenInitialWindow;
            if (ScreenFit.TryGetMonitor(this, out var display))
                ScreenFit.Place(this, DefaultWindowBounds(display));
            if (startFullScreen) SetFullScreen(true);
        }
    }

    private Button BuildWindowModeButton()
    {
        windowModeButton = VelinChrome.Button("Full screen", "Full screen", () => SetFullScreen(!IsFullScreen));
        UpdateWindowModeButton();
        return windowModeButton;
    }

    private void UpdateWindowModeButton()
    {
        if (windowModeButton is null) return;
        string label = IsFullScreen ? "Exit full screen" : "Full screen";
        windowModeButton.Content = label;
        windowModeButton.ToolTip = IsFullScreen ? "Exit full screen (Esc or F11)" : "Enter full screen (F11)";
        AutomationProperties.SetName(windowModeButton, label);
    }

    internal void SetFullScreen(bool enabled)
    {
        if (enabled == IsFullScreen || !ScreenFit.TryGetMonitor(this, out var display)) return;
        Canvas.FinishStroke();
        if (enabled)
        {
            windowedBounds = WindowState == WindowState.Normal && ScreenFit.TryGetBounds(this, out var current)
                ? current
                : DefaultWindowBounds(display);
            IsFullScreen = true;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            if (!ScreenFit.Place(this, display.Bounds))
            {
                SetFullScreen(false);
                return;
            }
        }
        else
        {
            IsFullScreen = false;
            exitTouchId = null;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            ScreenFit.Place(this, windowedBounds.FitInside(display.Work));
        }
        UpdateWindowModeButton();
        WindowsTheme.ApplyNative(this, force: true);
    }

    private static ScreenFit.PixelRectangle DefaultWindowBounds(ScreenFit.MonitorArea display)
    {
        var work = display.Work;
        int width = Math.Min((int)(work.Width * .9), (int)(PreferredWindowWidth * display.Scale));
        int height = Math.Min((int)(work.Height * .9), (int)(PreferredWindowHeight * display.Scale));
        return new ScreenFit.PixelRectangle(0, 0, width, height).CenterInside(work);
    }

    private bool HandleWindowModeKey(KeyEventArgs args)
    {
        bool toggle = args.Key == Key.F11;
        bool exit = args.Key == Key.Escape && IsFullScreen &&
            (!editing || editorHeader.Visibility != Visibility.Collapsed);
        if (!toggle && !exit) return false;
        if (!args.IsRepeat) SetFullScreen(toggle && !IsFullScreen);
        args.Handled = true;
        return true;
    }

    private void OnExitTouchDown(object? sender, TouchEventArgs args)
    {
        if (!IsFullScreen) return;
        var position = args.GetTouchPoint(this).Position;
        if (position.Y < 0 || position.Y > 30) return;
        exitTouchId = args.TouchDevice.Id;
        exitTouchStart = position;
    }

    private void OnExitTouchMove(object? sender, TouchEventArgs args)
    {
        if (!IsFullScreen || exitTouchId != args.TouchDevice.Id) return;
        var delta = args.GetTouchPoint(this).Position - exitTouchStart;
        if (delta.Y < 52 || Math.Abs(delta.X) > 80) return;
        args.Handled = true;
        SetFullScreen(false);
    }
}
