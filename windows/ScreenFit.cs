using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace KarimEldamatyWindows;

internal static class ScreenFit
{
    public static void Track(Window window, double minimumWidth, double minimumHeight)
    {
        window.MinWidth = minimumWidth;
        window.MinHeight = minimumHeight;
        bool closed = false;
        void Constrain()
        {
            if (closed || new WindowInteropHelper(window).Handle == IntPtr.Zero) return;
            var area = WorkArea(window);
            window.MinWidth = Math.Min(minimumWidth, area.Width);
            window.MinHeight = Math.Min(minimumHeight, area.Height);
            if (window.WindowState != WindowState.Normal) return;
            if (window.Width > area.Width) window.Width = area.Width;
            if (window.Height > area.Height) window.Height = area.Height;
        }

        window.SourceInitialized += (_, _) => Constrain();
        window.LocationChanged += (_, _) => Constrain();
        window.StateChanged += (_, _) => Constrain();
        window.DpiChanged += (_, _) => window.Dispatcher.InvokeAsync(Constrain, DispatcherPriority.Loaded);
        void OnDisplayChanged(object? sender, EventArgs args) =>
            window.Dispatcher.InvokeAsync(Constrain, DispatcherPriority.Loaded);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        window.Closed += (_, _) =>
        {
            closed = true;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        };
    }

    public static Size WorkArea(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle != IntPtr.Zero)
        {
            var monitor = MonitorFromWindow(handle, 2);
            var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
            var dpi = GetDpiForWindow(handle);
            if (monitor != IntPtr.Zero && dpi > 0 && GetMonitorInfo(monitor, ref info))
                return new((info.Work.Right - info.Work.Left) * 96d / dpi,
                    (info.Work.Bottom - info.Work.Top) * 96d / dpi);
        }
        return SystemParameters.WorkArea.Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorRect { public int Left, Top, Right, Bottom; }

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
}
