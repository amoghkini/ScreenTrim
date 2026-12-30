using System.Windows.Threading;
using ScreenTrim.Core;
using static ScreenTrim.App.Native;

namespace ScreenTrim.App;

internal sealed record Taskbar(IntPtr Handle, PixelRect Bounds);

/// <summary>
/// Moves taskbars out of reserved strips. Windows has no API for this, so the window is moved
/// directly and put back whenever Explorer returns it.
/// </summary>
internal sealed class TaskbarMover : IDisposable
{
    private readonly List<(IntPtr Handle, PixelRect Monitor, ScreenEdge Edge, int Inset)> _moved = [];
    private readonly DispatcherTimer _keep = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public TaskbarMover() => _keep.Tick += (_, _) => Enforce();

    public static Taskbar? On(PixelRect monitor)
    {
        // An auto-hiding taskbar slides around by itself, so leave it alone.
        var data = new APPBARDATA { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<APPBARDATA>() };
        if (((ulong)SHAppBarMessage(ABM_GETSTATE, ref data) & ABS_AUTOHIDE) != 0) return null;

        foreach (var className in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            var handle = IntPtr.Zero;
            while ((handle = FindWindowEx(IntPtr.Zero, handle, className, null)) != IntPtr.Zero)
            {
                if (!IsWindowVisible(handle) || !GetWindowRect(handle, out var rect)) continue;
                var bar = rect.ToPixelRect();
                var x = (bar.Left + bar.Right) / 2;
                var y = (bar.Top + bar.Bottom) / 2;
                if (x >= monitor.Left && x < monitor.Right && y >= monitor.Top && y < monitor.Bottom)
                    return new Taskbar(handle, bar);
            }
        }
        return null;
    }

    public void Move(Taskbar bar, PixelRect monitor, ScreenEdge edge, int inset)
    {
        _moved.Add((bar.Handle, monitor, edge, inset));
        _keep.Start();
        Enforce();
    }

    private void Enforce()
    {
        foreach (var (handle, monitor, edge, inset) in _moved) Put(handle, monitor, edge, inset);
    }

    private static void Put(IntPtr handle, PixelRect monitor, ScreenEdge edge, int inset)
    {
        if (!GetWindowRect(handle, out var rect)) return;
        var current = rect.ToPixelRect();
        var wanted = TaskbarLayout.Place(monitor, current, edge, inset);
        if (wanted != current)
            SetWindowPos(handle, IntPtr.Zero, wanted.Left, wanted.Top, 0, 0,
                SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    public void Restore()
    {
        _keep.Stop();
        foreach (var (handle, monitor, edge, _) in _moved) Put(handle, monitor, edge, 0);
        _moved.Clear();
    }

    public void Dispose() => Restore();
}
