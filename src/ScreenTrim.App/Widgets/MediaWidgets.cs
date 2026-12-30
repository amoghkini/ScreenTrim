using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Windows.Media.Control;
using static ScreenTrim.App.Widgets.WidgetContext;

namespace ScreenTrim.App.Widgets;

internal static class MediaWidgets
{
    public static FrameworkElement NowPlaying(WidgetContext context)
    {
        var title = Text(20);
        title.MaxWidth = 420;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var artist = Text(15, 0.7);
        GlobalSystemMediaTransportControlsSession? session = null;

        // Shows what a click will do: pause while playing, otherwise play.
        TextBlock playPause = null!;
        void ShowState() => playPause.Text = PlayPauseIcon(
            session?.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);

        async Task Refresh()
        {
            try
            {
                var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                session = manager.GetCurrentSession();
                ShowState();
                var media = session is null ? null : await session.TryGetMediaPropertiesAsync();
                title.Text = string.IsNullOrEmpty(media?.Title) ? "Nothing playing" : media.Title;
                artist.Text = media?.Artist ?? "";
            }
            catch (Exception) // the player can vanish between calls, with various WinRT errors
            {
                title.Text = "Nothing playing";
                artist.Text = "";
                playPause.Text = PlayPauseIcon(false);
            }
        }

        async Task Toggle()
        {
            try
            {
                if (session is null || !await session.TryTogglePlayPauseAsync()) return;
                await Task.Delay(250); // the player reports its new state a moment later
                await Refresh();
            }
            catch (Exception) { await Refresh(); }
        }

        playPause = Button(PlayPauseIcon(false), () => _ = Toggle(), "Play or pause");
        // Every second, so that pausing from the player itself shows up quickly.
        context.Every(TimeSpan.FromSeconds(1), () => _ = Refresh());

        return Row(
            Button("\uE892", () => _ = session?.TrySkipPreviousAsync(), "Previous"),
            playPause,
            Button("\uE893", () => _ = session?.TrySkipNextAsync(), "Next"),
            Column(title, artist));
    }

    private static string PlayPauseIcon(bool playing) => playing ? "\uE769" : "\uE768";

    public static FrameworkElement Volume(WidgetContext context)
    {
        var text = Text(22);
        void Show()
        {
            try
            {
                var volume = Endpoint();
                volume.GetMasterVolumeLevelScalar(out var level);
                volume.GetMute(out var muted);
                text.Text = muted ? "Muted" : $"Volume {level:P0}";
            }
            catch (COMException) { text.Text = "No audio device"; }
        }
        void Change(float step)
        {
            try
            {
                var volume = Endpoint();
                volume.GetMasterVolumeLevelScalar(out var level);
                var none = Guid.Empty;
                if (step == 0) { volume.GetMute(out var muted); volume.SetMute(!muted, ref none); }
                else volume.SetMasterVolumeLevelScalar(Math.Clamp(level + step, 0, 1), ref none);
            }
            catch (COMException) { }
            Show();
        }
        context.Every(TimeSpan.FromSeconds(1), Show);
        return Row(Button("\uE738", () => Change(-0.05f), "Quieter"), text,
            Button("\uE710", () => Change(0.05f), "Louder"), Button("\uE74F", () => Change(0), "Mute or unmute"));
    }

    /// <summary>The default playback device, looked up each time so that switching devices is followed.</summary>
    private static IAudioEndpointVolume Endpoint()
    {
        var devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        devices.GetDefaultAudioEndpoint(0 /* playback */, 1 /* multimedia */, out var device);
        var iid = typeof(IAudioEndpointVolume).GUID;
        device.Activate(ref iid, 1 /* in process */, IntPtr.Zero, out var volume);
        return (IAudioEndpointVolume)volume;
    }

    // Core Audio. Methods are listed in interface order, up to the last one used.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int state, out IntPtr devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr notify);
        void UnregisterControlChangeNotify(IntPtr notify);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float level, ref Guid context);
        void SetMasterVolumeLevelScalar(float level, ref Guid context);
        void GetMasterVolumeLevel(out float level);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint channel, float level, ref Guid context);
        void SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        void GetChannelVolumeLevel(uint channel, out float level);
        void GetChannelVolumeLevelScalar(uint channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
