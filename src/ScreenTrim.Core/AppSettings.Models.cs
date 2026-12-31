namespace ScreenTrim.Core;

/// <param name="Content">Written by earlier versions, like <paramref name="Widgets"/>.</param>
/// <param name="Enabled">Off keeps the values but reserves nothing.</param>
/// <param name="TimeZones">The city clocks, see <see cref="Core.City.Parse"/>.</param>
public sealed record MonitorSettings(MonitorMargins Margins, string Content = "Blank", bool MoveTaskbar = true,
    bool BlockMouse = true, bool Enabled = true, string Color = "Black", StripWidgets? Widgets = null,
    string City = "", string TimeZones = "", string CountdownTo = "", List<string>? Items = null,
    bool? Hour12 = null, bool WeatherEffects = true, string CountdownName = "", bool ClearText = false,
    List<Zone>? BadZones = null);

public sealed record WindowPlacement(double Width, double Height, bool Maximized);
