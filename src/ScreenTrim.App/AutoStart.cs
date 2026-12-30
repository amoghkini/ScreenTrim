using Microsoft.Win32;

namespace ScreenTrim.App;

/// <summary>Start with Windows, using the current user's Run key (no administrator rights needed).</summary>
internal static class AutoStart
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "ScreenTrim";

    public static bool IsEnabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(Key);
            return run?.GetValue(Name) is string;
        }
    }

    public static void Set(bool enabled)
    {
        using var run = Registry.CurrentUser.CreateSubKey(Key);
        if (enabled) run.SetValue(Name, $"\"{Environment.ProcessPath}\" --background");
        else run.DeleteValue(Name, throwOnMissingValue: false);
    }
}
