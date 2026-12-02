using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace KarimEldamatyWindows;

internal static class WindowsWindowChecks
{
    private const uint NonClientHitTest = 0x0084;
    private const int CaptionHit = 2;

    internal static async Task RunAsync(MainWindow window)
    {
        // Monitor layouts can include negative coordinates for displays left of or above the primary one.
        var laptopWork = new ScreenFit.PixelRectangle(-1920, -900, -480, -40);
        var oversizedWindow = new ScreenFit.PixelRectangle(-2000, -1250, -460, 150);
        if (oversizedWindow.FitInside(laptopWork) != laptopWork)
            throw new InvalidOperationException("A window larger than the available area must fit within the monitor work area.");

        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
        if (!ScreenFit.TryGetMonitor(window, out var display) || !ScreenFit.TryGetBounds(window, out var initialBounds))
            throw new InvalidOperationException("The current Windows monitor and window bounds must be measurable.");
        if (initialBounds != initialBounds.FitInside(display.Work))
            throw new InvalidOperationException("The startup window was positioned outside the usable display.");

        try
        {
            PressKey(window, Key.F11);
            await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.Loaded);
            if (!window.IsFullScreen || window.WindowStyle != WindowStyle.None ||
                !ScreenFit.TryGetBounds(window, out var fullBounds) || !fullBounds.IsWithin(display.Bounds, 1))
                throw new InvalidOperationException("F11 did not fill the current monitor.");

            PressKey(window, Key.Escape);
            await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.Loaded);
            if (window.IsFullScreen || window.WindowStyle != WindowStyle.SingleBorderWindow ||
                window.ResizeMode != ResizeMode.CanResize || window.WindowState != WindowState.Normal ||
                !ScreenFit.TryGetBounds(window, out var restored) || !restored.IsWithin(initialBounds, 1))
                throw new InvalidOperationException("Esc did not restore the native window within its original bounds.");

            var handle = new WindowInteropHelper(window).Handle;
            int titleX = restored.Left + restored.Width / 2;
            int titleY = restored.Top + (int)Math.Ceiling(18 * display.Scale);
            int point = unchecked((int)((uint)(ushort)titleY << 16)) | (ushort)titleX;
            if (SendMessage(handle, NonClientHitTest, IntPtr.Zero, new IntPtr(point)).ToInt64() != CaptionHit)
                throw new InvalidOperationException("The restored window's title bar did not report a native drag target.");
        }
        finally
        {
            if (window.IsFullScreen) window.SetFullScreen(false);
        }
    }

    private static void PressKey(Window window, Key key)
    {
        var source = PresentationSource.FromVisual(window) ??
            throw new InvalidOperationException("The Windows test window does not have a presentation source.");
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
        };
        window.RaiseEvent(args);
        if (!args.Handled) throw new InvalidOperationException($"{key} was not handled by the window.");
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
