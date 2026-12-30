namespace ScreenTrim.Core;

public enum SkyKind { Clear, Cloudy, Fog, Rain, Snow, Thunder }

public static class Sky
{
    /// <summary>Wind speed in km/h from which the strip shows it.</summary>
    public const double Windy = 20;

    /// <summary>From a WMO weather code, as Open-Meteo reports it.</summary>
    public static SkyKind FromCode(int code) => code switch
    {
        0 or 1 => SkyKind.Clear,
        2 or 3 => SkyKind.Cloudy,
        45 or 48 => SkyKind.Fog,
        >= 51 and <= 67 or >= 80 and <= 82 => SkyKind.Rain,
        >= 71 and <= 77 or 85 or 86 => SkyKind.Snow,
        >= 95 => SkyKind.Thunder,
        _ => SkyKind.Cloudy,
    };
}
