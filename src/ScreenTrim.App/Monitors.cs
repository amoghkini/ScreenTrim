using System.Runtime.InteropServices;
using ScreenTrim.Core;
using static ScreenTrim.App.Native;

namespace ScreenTrim.App;

/// <param name="Id">Stays the same across restarts, used as the settings key.</param>
internal sealed record MonitorDevice(string Id, string Name, PixelRect Bounds, PixelRect WorkArea, bool IsPrimary);

internal static class Monitors
{
    public static IReadOnlyList<MonitorDevice> All()
    {
        var names = Names();
        var result = new List<MonitorDevice>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, _, _, _) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (!GetMonitorInfo(handle, ref info)) return true;

            var (id, name) = names.TryGetValue(info.szDevice, out var found) ? found : (info.szDevice, "Display");
            result.Add(new MonitorDevice(id, name, info.rcMonitor.ToPixelRect(), info.rcWork.ToPixelRect(),
                (info.dwFlags & 1) != 0));
            return true;
        }, IntPtr.Zero);

        return result.OrderBy(m => m.Bounds.Left).ThenBy(m => m.Bounds.Top).ToList();
    }

    /// <summary>Maps a GDI name such as \\.\DISPLAY1 to the monitor's device path and friendly name.</summary>
    private static Dictionary<string, (string Id, string Name)> Names()
    {
        var names = new Dictionary<string, (string, string)>();
        if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out var pathCount, out var modeCount) != 0) return names;
        var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
        if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
            return names;

        foreach (var path in paths.Take((int)pathCount))
        {
            var source = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
            {
                header = new() { type = 1, size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
                    adapterId = path.sourceAdapterId, id = path.sourceId },
            };
            var target = new DISPLAYCONFIG_TARGET_DEVICE_NAME
            {
                header = new() { type = 2, size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                    adapterId = path.targetAdapterId, id = path.targetId },
            };
            if (DisplayConfigGetDeviceInfo(ref source) != 0 || DisplayConfigGetDeviceInfo(ref target) != 0) continue;

            var name = !string.IsNullOrWhiteSpace(target.monitorFriendlyDeviceName) ? target.monitorFriendlyDeviceName
                : target.outputTechnology == OUTPUT_TECHNOLOGY_INTERNAL ? "Built-in display" : "Display";
            var id = string.IsNullOrEmpty(target.monitorDevicePath) ? source.viewGdiDeviceName : target.monitorDevicePath;
            names[source.viewGdiDeviceName] = (id, name);
        }
        return names;
    }
}
