using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenTrim.App;

/// <summary>Each monitor's desktop background, as a brush.</summary>
internal static class Wallpapers
{
    // Only the methods up to the last one used are declared; their order matters.
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string path);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out Native.RECT rect);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
    }

    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
    private class DesktopWallpaper;

    /// <summary>Falls back to the desktop colour, then to grey, when there is no readable picture.</summary>
    public static Brush For(string monitorId)
    {
        try
        {
            var desktop = (IDesktopWallpaper)new DesktopWallpaper();
            var path = desktop.GetWallpaper(monitorId);
            if (File.Exists(path)) return Picture(path);

            var color = desktop.GetBackgroundColor(); // 0x00BBGGRR
            return new SolidColorBrush(Color.FromRgb((byte)color, (byte)(color >> 8), (byte)(color >> 16)));
        }
        catch (Exception ex) when (ex is COMException or IOException or NotSupportedException
                                       or UnauthorizedAccessException or ArgumentException)
        {
            return Brushes.DimGray;
        }
    }

    private static ImageBrush Picture(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad; // do not keep the file open
        image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        image.DecodePixelWidth = 640;
        image.UriSource = new Uri(path);
        image.EndInit();
        image.Freeze();
        return new ImageBrush(image) { Stretch = Stretch.UniformToFill };
    }
}
