using System.Text.Json;

namespace ScreenTrim.Core;

public sealed class AppSettings
{
    /// <summary>Keyed by a stable monitor ID.</summary>
    public Dictionary<string, MonitorSettings> Monitors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <param name="Enabled">Off keeps the values but reserves nothing.</param>
public sealed record MonitorSettings(MonitorMargins Margins, string Content = "Blank", bool MoveTaskbar = true,
    bool BlockMouse = true, bool Enabled = true, string Color = "Black");

public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Path { get; } = path;

    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenTrim", "settings.json");

    /// <summary>A missing or unreadable file gives empty settings; an unreadable one is kept as .bad.</summary>
    public AppSettings Load()
    {
        if (!File.Exists(Path)) return new AppSettings();
        try
        {
            var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Path), Options);
            var result = new AppSettings();
            foreach (var (id, monitor) in loaded?.Monitors ?? [])
            {
                if (monitor?.Margins is null) continue;
                result.Monitors[id] = monitor with { Margins = monitor.Margins.Normalized() };
            }
            return result;
        }
        catch (JsonException)
        {
            File.Copy(Path, Path + ".bad", overwrite: true);
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
        var temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, Path, overwrite: true);
    }
}
