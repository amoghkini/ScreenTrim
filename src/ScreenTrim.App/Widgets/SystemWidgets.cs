using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using Forms = System.Windows.Forms;
using static ScreenTrim.App.Widgets.WidgetContext;

namespace ScreenTrim.App.Widgets;

internal static class SystemWidgets
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
            TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    private const double Gb = 1024 * 1024 * 1024;

    private static FrameworkElement Every(WidgetContext context, string icon, int seconds, Func<string> read)
    {
        var text = Text(22);
        context.Every(TimeSpan.FromSeconds(seconds), () => text.Text = read());
        return Labelled(icon, text);
    }

    public static FrameworkElement Battery(WidgetContext context) => Every(context, "\uE83F", 5, () =>
    {
        var power = Forms.SystemInformation.PowerStatus;
        if (power.BatteryChargeStatus.HasFlag(Forms.BatteryChargeStatus.NoSystemBattery)) return "No battery";
        var plugged = power.PowerLineStatus == Forms.PowerLineStatus.Online ? " ⚡" : "";
        return $"Battery {power.BatteryLifePercent:P0}{plugged}";
    });

    public static FrameworkElement Cpu(WidgetContext context)
    {
        long lastIdle = 0, lastTotal = 0;
        return Every(context, "\uE950", 2, () =>
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user)) return "CPU –";
            var total = kernel + user; // kernel time includes idle time
            var used = total > lastTotal && lastTotal > 0 ? 1 - (double)(idle - lastIdle) / (total - lastTotal) : 0;
            (lastIdle, lastTotal) = (idle, total);
            return $"CPU {Math.Clamp(used, 0, 1):P0}";
        });
    }

    public static FrameworkElement Memory(WidgetContext context) => Every(context, "\uE964", 3, () =>
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status)) return "Memory –";
        return $"Memory {(status.TotalPhysical - status.AvailablePhysical) / Gb:0.0} / {status.TotalPhysical / Gb:0.0} GB";
    });

    public static FrameworkElement Disk(WidgetContext context) => Every(context, "\uEDA2", 30, () =>
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            return $"{drive.Name.TrimEnd('\\')} {drive.AvailableFreeSpace / Gb:0} GB free";
        }
        catch (IOException) { return "Disk –"; }
    });

    public static FrameworkElement Network(WidgetContext context)
    {
        long lastDown = 0, lastUp = 0;
        var clock = new Stopwatch();
        return Every(context, "\uE968", 2, () =>
        {
            long down = 0, up = 0;
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                // Virtual adapters repeat the real traffic; real ones have a gateway.
                if (adapter.GetIPProperties().GatewayAddresses.Count == 0) continue;
                var stats = adapter.GetIPStatistics();
                down += stats.BytesReceived;
                up += stats.BytesSent;
            }
            var seconds = clock.Elapsed.TotalSeconds;
            var first = !clock.IsRunning;
            var downRate = first ? 0 : Math.Max(0, down - lastDown) / seconds;
            var upRate = first ? 0 : Math.Max(0, up - lastUp) / seconds;
            (lastDown, lastUp) = (down, up);
            clock.Restart();
            return $"↓ {Rate(downRate)}  ↑ {Rate(upRate)}";
        });

        static string Rate(double bytes) =>
            bytes >= 1024 * 1024 ? $"{bytes / (1024 * 1024):0.0} MB/s" : $"{bytes / 1024:0} KB/s";
    }

    public static FrameworkElement Gpu(WidgetContext context)
    {
        var last = new Dictionary<string, CounterSample>();
        var reading = false;
        var text = Text(22);
        text.Text = "GPU –";
        context.Every(TimeSpan.FromSeconds(3), async () =>
        {
            if (reading) return;
            reading = true;
            try
            {
                // Reading these counters is slow, so it runs off the UI thread.
                var percent = await Task.Run(() => ReadGpu(last));
                if (percent is { } value) text.Text = $"GPU {Math.Min(value, 100):0}%";
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                                           or UnauthorizedAccessException)
            {
                text.Text = "GPU –";
            }
            finally { reading = false; }
        });
        return Labelled("\uE7F4", text);
    }

    /// <summary>3D engine use of the busiest graphics card. Null on the first call.</summary>
    private static double? ReadGpu(Dictionary<string, CounterSample> last)
    {
        var counters = new PerformanceCounterCategory("GPU Engine").ReadCategory()["Utilization Percentage"];
        if (counters is null) return null;
        var first = last.Count == 0;
        var perCard = new Dictionary<string, double>();
        foreach (InstanceData instance in counters.Values)
        {
            var name = instance.InstanceName;
            if (!name.EndsWith("engtype_3D", StringComparison.OrdinalIgnoreCase)) continue;
            var sample = instance.Sample;
            if (last.TryGetValue(name, out var before))
            {
                var start = name.IndexOf("luid_", StringComparison.Ordinal);
                var card = start >= 0 && name.Length >= start + 27 ? name.Substring(start, 27) : "";
                perCard[card] = perCard.GetValueOrDefault(card) + CounterSample.Calculate(before, sample);
            }
            last[name] = sample;
        }
        return first ? null : perCard.Values.DefaultIfEmpty(0).Max();
    }
}
