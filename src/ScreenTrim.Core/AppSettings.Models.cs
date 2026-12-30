namespace ScreenTrim.Core;

/// <param name="Content">Written by earlier versions; only read when <paramref name="Widgets"/> is missing.</param>
/// <param name="Enabled">Off keeps the values but reserves nothing.</param>
public sealed record MonitorSettings(MonitorMargins Margins, string Content = "Blank", bool MoveTaskbar = true,
    bool BlockMouse = true, bool Enabled = true, string Color = "Black", StripWidgets? Widgets = null,
    string TextSize = "Medium", string City = "", string TimeZones = "", string CountdownTo = "")
{
    public StripWidgets EffectiveWidgets() =>
        Widgets?.Copy() ?? (Content == "Clock" ? new StripWidgets { Center = ["Clock", "Date"] } : new StripWidgets());
}

public sealed record WindowPlacement(double Width, double Height, bool Maximized);
