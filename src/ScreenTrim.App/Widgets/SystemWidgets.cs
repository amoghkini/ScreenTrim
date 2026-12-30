using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using Forms = System.Windows.Forms;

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

    private static FrameworkElement Every(WidgetContext context, Color ink, string icon, string caption, int seconds,
        Action<Card> read)
    {
        var card = context.NewCard(ink, 128, icon, caption);
        context.Every(TimeSpan.FromSeconds(seconds), () => read(card));
        return card;
    }

    public static FrameworkElement Battery(WidgetContext context, Color ink) => Every(context, ink, "\uE83F", "Battery", 5, card =>
    {
        var power = Forms.SystemInformation.PowerStatus;
        if (power.BatteryChargeStatus.HasFlag(Forms.BatteryChargeStatus.NoSystemBattery))
        {
            card.Show("–", "No battery");
            return;
        }
        var plugged = power.PowerLineStatus == Forms.PowerLineStatus.Online;
        card.Show($"{power.BatteryLifePercent * 100:0}%", plugged ? "⚡ Plugged in" : "On battery");
        card.Level(power.BatteryLifePercent);
    });

    public static FrameworkElement Cpu(WidgetContext context, Color ink)
    {
        long lastIdle = 0, lastTotal = 0;
        return Every(context, ink, "\uE950", "CPU", 2, card =>
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user)) { card.Show("–"); return; }
            var total = kernel + user; // kernel time includes idle time
            var used = total > lastTotal && lastTotal > 0 ? 1 - (double)(idle - lastIdle) / (total - lastTotal) : 0;
            (lastIdle, lastTotal) = (idle, total);
            card.Show($"{Math.Clamp(used, 0, 1) * 100:0}%");
            card.Level(used);
        });
    }

    public static FrameworkElement Memory(WidgetContext context, Color ink) => Every(context, ink, "\uE964", "Memory", 3, card =>
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status)) { card.Show("–"); return; }
        var used = status.TotalPhysical - status.AvailablePhysical;
        card.Show($"{used * 100.0 / status.TotalPhysical:0}%", $"{used / Gb:0.0} of {status.TotalPhysical / Gb:0.0} GB");
        card.Level((double)used / status.TotalPhysical);
    });

    public static FrameworkElement Disk(WidgetContext context, Color ink) => Every(context, ink, "\uEDA2", "Disk", 30, card =>
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            card.Show($"{drive.AvailableFreeSpace / Gb:0} GB", $"free on {drive.Name.TrimEnd('\\')}");
            card.Level(1 - (double)drive.AvailableFreeSpace / drive.TotalSize);
        }
        catch (IOException) { card.Show("–"); }
    });

    public static FrameworkElement Network(WidgetContext context, Color ink)
    {
        long lastDown = 0, lastUp = 0;
        var clock = new Stopwatch();
        return Every(context, ink, "\uE968", "Network", 2, card =>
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
            card.Show($"↓ {Rate(downRate)}", $"↑ {Rate(upRate)}");
            card.Value.FontSize = context.Settings.ClearText ? 25 : 21;
            card.Value.Padding = new Thickness(0, 5, 0, 0);
        });

        static string Rate(double bytes) =>
            bytes >= 1024 * 1024 ? $"{bytes / (1024 * 1024):0.0} MB/s" : $"{bytes / 1024:0} KB/s";
    }

    public static FrameworkElement Gpu(WidgetContext context, Color ink)
    {
        var last = new Dictionary<string, CounterSample>();
        var reading = false;
        var card = context.NewCard(ink, 128, "\uE7F4", "GPU");
        card.Show("–");
        context.Every(TimeSpan.FromSeconds(3), async () =>
        {
            if (reading) return;
            reading = true;
            try
            {
                // Reading these counters is slow, so it runs off the UI thread.
                var percent = await Task.Run(() => ReadGpu(last));
                if (percent is { } value)
                {
                    card.Show($"{Math.Min(value, 100):0}%");
                    card.Level(value / 100);
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                                           or UnauthorizedAccessException)
            {
                card.Show("–");
            }
            finally { reading = false; }
        });
        return card;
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
