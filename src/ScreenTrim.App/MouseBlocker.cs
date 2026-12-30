using System.Runtime.InteropServices;
using ScreenTrim.Core;
using static ScreenTrim.App.Native;

namespace ScreenTrim.App;

/// <summary>
/// Keeps the pointer out of strips with a low-level mouse hook. ClipCursor allows only one
/// rectangle, which cannot describe several screens. Windows does not call the hook while an
/// elevated (administrator) window has focus, unless this app is elevated too.
/// </summary>
internal sealed class MouseBlocker : IDisposable
{
    private readonly LowLevelMouseProc _proc; // held so the delegate is not collected
    private BlockedStrip[] _strips = [];
    private PixelRect[] _monitors = [];
    private IntPtr _hook;

    public MouseBlocker() => _proc = OnMouse;

    public void Block(IEnumerable<BlockedStrip> strips, IEnumerable<PixelRect> monitors)
    {
        Release();
        _strips = strips.ToArray();
        _monitors = monitors.ToArray();
        if (_strips.Length > 0)
            _hook = SetWindowsHookEx(WH_MOUSE_LL, _proc, GetModuleHandle(null), 0);
    }

    public void Release()
    {
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    private IntPtr OnMouse(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && message == WM_MOUSEMOVE && GetCursorPos(out var current))
        {
            // The structure starts with the point the pointer is about to move to.
            var next = Marshal.PtrToStructure<POINT>(data);
            var target = CursorGuard.Redirect(_strips, _monitors, new(current.X, current.Y), new(next.X, next.Y));
            if (target is { } point)
            {
                SetCursorPos(point.X, point.Y);
                return 1; // swallow the original move
            }
        }
        return CallNextHookEx(_hook, code, message, data);
    }

    public void Dispose() => Release();
}
