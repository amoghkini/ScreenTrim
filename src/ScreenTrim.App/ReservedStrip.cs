using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using ScreenTrim.Core;
using static ScreenTrim.App.Native;

namespace ScreenTrim.App;

/// <summary>A borderless window registered as an AppBar, so maximized windows stay out of its area.</summary>
internal sealed class ReservedStrip : IDisposable
{
    private static readonly uint CallbackMessage = RegisterWindowMessage("ScreenTrim.AppBar");

    private readonly Window _window;
    private readonly IntPtr _handle;
    private readonly PixelRect _monitor;
    private readonly ScreenEdge _edge;
    private readonly int _thickness;
    private readonly int _taskbarRoom;
    private PixelRect? _reserved;
    private bool _disposed;

    public ReservedStrip(PixelRect monitor, ScreenEdge edge, int thickness, FrameworkElement content,
        int taskbarRoom = 0)
    {
        (_monitor, _edge, _thickness, _taskbarRoom) = (monitor, edge, thickness, taskbarRoom);
        _window = new Window
        {
            Title = $"ScreenTrim strip ({edge})",
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Background = Brushes.Black,
            Content = content,
        };

        _handle = new WindowInteropHelper(_window).EnsureHandle();
        HwndSource.FromHwnd(_handle)!.AddHook(WndProc);
        var style = GetWindowLongPtr(_handle, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(_handle, GWL_EXSTYLE, new IntPtr(style | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE));

        var data = Data();
        data.uCallbackMessage = CallbackMessage;
        SHAppBarMessage(ABM_NEW, ref data);
        _window.Show();
        Position();
    }

    private APPBARDATA Data() => new() { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = _handle, uEdge = (uint)_edge };

    private void Position()
    {
        if (_disposed) return;

        var data = Data();
        var total = _thickness + _taskbarRoom;
        data.rc = RECT.From(StripLayout.Reserve(_monitor, _monitor, _edge, total));
        SHAppBarMessage(ABM_QUERYPOS, ref data);
        var rect = StripLayout.Reserve(_monitor, data.rc.ToPixelRect(), _edge, total);

        // Unchanged means nothing to tell the shell; this also stops notification loops.
        if (rect != _reserved)
        {
            data.rc = RECT.From(rect);
            SHAppBarMessage(ABM_SETPOS, ref data);
            _reserved = data.rc.ToPixelRect();
        }
        Place(Covered);
    }

    // With the taskbar moved inward, the window covers the whole strip and leaves the taskbar free.
    private PixelRect Covered => _taskbarRoom > 0
        ? StripLayout.Reserve(_monitor, _monitor, _edge, _thickness)
        : _reserved!.Value;

    private void Place(PixelRect r) =>
        SetWindowPos(_handle, HWND_TOPMOST, r.Left, r.Top, r.Width, r.Height, SWP_NOACTIVATE);

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == (int)CallbackMessage)
        {
            if (wParam == ABN_POSCHANGED)
                _window.Dispatcher.BeginInvoke(Position);
            else if (wParam == ABN_FULLSCREENAPP)
                SetWindowPos(_handle, lParam != IntPtr.Zero ? HWND_BOTTOM : HWND_TOPMOST, 0, 0, 0, 0,
                    SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE);
            handled = true;
        }
        else if (message == WM_DPICHANGED && _reserved is not null)
        {
            // Keep our pixel size instead of letting WPF rescale the window.
            _window.Dispatcher.BeginInvoke(() => { if (!_disposed) Place(Covered); });
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var data = Data();
        SHAppBarMessage(ABM_REMOVE, ref data);
        (_window.Content as IDisposable)?.Dispose();
        _window.Close();
    }
}
