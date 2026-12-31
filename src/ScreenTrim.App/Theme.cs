using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace ScreenTrim.App;

/// <summary>The app's colours, light or dark as Windows is set. Styles refer to them by key.</summary>
internal static class Theme
{
    public static bool IsDark { get; private set; }

    public static void Apply(Application app) => Apply(app, WindowsUsesDark());

    public static void Apply(Application app, bool dark)
    {
        IsDark = dark;
        void Set(string key, string light, string darkValue)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? darkValue : light));
            brush.Freeze();
            app.Resources[key] = brush;
        }

        Set("Window", "#F4F4F4", "#141414");
        Set("Sidebar", "#EBEBEB", "#0D0D0D");
        Set("Surface", "#FFFFFF", "#1E1E1E");
        Set("SurfaceAlt", "#F7F7F7", "#282828");
        Set("Hover", "#14000000", "#1AFFFFFF");
        Set("Line", "#E3E3E3", "#303030");
        Set("LineStrong", "#CACACA", "#484848");
        Set("Text", "#161616", "#EFEFEF");
        Set("Muted", "#666666", "#A3A3A3");
        Set("Accent", "#FF6600", "#FF6600");
        Set("AccentHover", "#B84A00", "#FF8533");
        Set("AccentSoft", "#FFEADB", "#3D2414");
        Set("OnAccent", "#141414", "#141414");
        Set("Trim", "#FF6600", "#FF6600");
        Set("TrimSoft", "#FFEFE3", "#33241A");
    }

    private static bool WindowsUsesDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0;
    }
}
