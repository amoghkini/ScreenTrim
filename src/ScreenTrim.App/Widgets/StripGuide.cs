using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

/// <summary>What the settings window shows on the real strips while the damaged spots are being dealt with.</summary>
internal static class StripGuide
{
    public static event Action? Changed;

    /// <summary>The background being tried on every strip, or null.</summary>
    public static string? Testing { get; private set; }

    /// <summary>The monitor whose marks are shown, its marks, and where the pointer is along the strip.</summary>
    public static (string Monitor, IReadOnlyList<Zone> Zones, double? Pointer)? Marks { get; private set; }

    public static void Test(string? background)
    {
        Testing = background;
        Changed?.Invoke();
    }

    public static void Mark(string monitorId, IReadOnlyList<Zone> zones, double? pointer)
    {
        Marks = (monitorId, zones, pointer);
        Changed?.Invoke();
    }

    public static void StopMarking()
    {
        if (Marks is null) return;
        Marks = null;
        Changed?.Invoke();
    }
}
