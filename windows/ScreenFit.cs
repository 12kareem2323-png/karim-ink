using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace KarimEldamatyWindows;

internal static class ScreenFit
{
    private const int ExitSizeMove = 0x0232;
    private const uint NearestMonitor = 2;
    private const uint KeepZOrderAndActivation = 0x0004 | 0x0010;

    public static void Track(Window window, double minimumWidth, double minimumHeight,
        Func<bool>? fullScreen = null)
    {
        window.MinWidth = minimumWidth;
        window.MinHeight = minimumHeight;
        HwndSource? source = null;
        bool closed = false;

        void Constrain(bool keepSnapMargins = false)
        {
            if (closed || !TryGetMonitor(window, out var display)) return;
            window.MinWidth = Math.Min(minimumWidth, display.Work.Width / display.Scale);
            window.MinHeight = Math.Min(minimumHeight, display.Work.Height / display.Scale);
            if (window.WindowState != WindowState.Normal || !TryGetBounds(window, out var current)) return;
            if (fullScreen?.Invoke() == true)
            {
                if (current != display.Bounds) Place(window, display.Bounds);
                return;
            }

            var fitted = current.FitInside(display.Work);
            // Native snapping can leave the invisible resize border just outside the work area.
            int border = keepSnapMargins ? (int)Math.Ceiling(8 * display.Scale) : 0;
            if (!current.IsWithin(fitted, border)) Place(window, fitted);
        }

        IntPtr AfterMove(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == ExitSizeMove)
                window.Dispatcher.InvokeAsync(() => Constrain(keepSnapMargins: true), DispatcherPriority.Loaded);
            return IntPtr.Zero;
        }

        window.SourceInitialized += (_, _) =>
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
            source?.AddHook(AfterMove);
        };
        window.Loaded += (_, _) => Constrain();
        window.StateChanged += (_, _) => window.Dispatcher.InvokeAsync(() => Constrain(keepSnapMargins: true), DispatcherPriority.Loaded);
        window.DpiChanged += (_, _) => window.Dispatcher.InvokeAsync(() => Constrain(keepSnapMargins: true), DispatcherPriority.Loaded);
        void OnDisplayChanged(object? sender, EventArgs args) =>
            window.Dispatcher.InvokeAsync(() => Constrain(), DispatcherPriority.Loaded);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        window.Closed += (_, _) =>
        {
            closed = true;
            if (source is { IsDisposed: false }) source.RemoveHook(AfterMove);
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        };
    }

    public static Size WorkArea(Window window) => TryGetMonitor(window, out var display)
        ? new Size(display.Work.Width / display.Scale, display.Work.Height / display.Scale)
        : SystemParameters.WorkArea.Size;

    internal static bool TryGetMonitor(Window window, out MonitorArea display)
    {
        display = default;
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return false;
        var monitor = MonitorFromWindow(hwnd, NearestMonitor);
        var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        uint dpi = GetDpiForWindow(hwnd);
        if (monitor == IntPtr.Zero || dpi == 0 || !GetMonitorInfo(monitor, ref info)) return false;
        var bounds = info.Bounds.Rectangle;
        var work = info.Work.Rectangle;
        if (bounds.Width <= 0 || bounds.Height <= 0 || work.Width <= 0 || work.Height <= 0)
            return false;
        display = new MonitorArea(bounds, work, dpi / 96d);
        return true;
    }

    internal static bool TryGetBounds(Window window, out PixelRectangle bounds)
    {
        bounds = default;
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var rect)) return false;
        bounds = rect.Rectangle;
        return bounds.Width > 0 && bounds.Height > 0;
    }

    internal static bool Place(Window window, PixelRectangle bounds)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        return hwnd != IntPtr.Zero && SetWindowPos(hwnd, IntPtr.Zero, bounds.Left, bounds.Top,
            bounds.Width, bounds.Height, KeepZOrderAndActivation);
    }

    internal readonly record struct MonitorArea(PixelRectangle Bounds, PixelRectangle Work, double Scale);

    internal readonly record struct PixelRectangle(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;
        public int Height => Bottom - Top;

        public PixelRectangle FitInside(PixelRectangle work)
        {
            int width = Math.Min(Width, work.Width);
            int height = Math.Min(Height, work.Height);
            int left = Math.Clamp(Left, work.Left, work.Right - width);
            int top = Math.Clamp(Top, work.Top, work.Bottom - height);
            return new(left, top, left + width, top + height);
        }

        public PixelRectangle CenterInside(PixelRectangle work)
        {
            int width = Math.Min(Width, work.Width);
            int height = Math.Min(Height, work.Height);
            int left = work.Left + (work.Width - width) / 2;
            int top = work.Top + (work.Height - height) / 2;
            return new(left, top, left + width, top + height);
        }

        public bool IsWithin(PixelRectangle other, int tolerance) =>
            Math.Abs(Left - other.Left) <= tolerance && Math.Abs(Top - other.Top) <= tolerance &&
            Math.Abs(Right - other.Right) <= tolerance && Math.Abs(Bottom - other.Bottom) <= tolerance;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorRect
    {
        public int Left, Top, Right, Bottom;
        public readonly PixelRectangle Rectangle => new(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public MonitorRect Bounds, Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out MonitorRect bounds);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
