using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using Windows.Media.Control;

namespace ScreenTrim.App.Widgets;

internal static class MediaWidgets
{
    public static FrameworkElement NowPlaying(WidgetContext context, Color ink)
    {
        var card = context.NewCard(ink, 236, "\uE8D6", "Now playing");
        card.Value.FontSize = 17;
        card.Value.Height = 24;
        if (context.Settings.ClearText) (card.Value.FontSize, card.Value.Height) = (21, 30);
        GlobalSystemMediaTransportControlsSession? session = null;
        bool? shownPlaying = null;

        // Shows what a click will do: pause while playing, otherwise play.
        void ShowButtons(bool playing)
        {
            if (!context.Clickable || shownPlaying == playing) return;
            shownPlaying = playing;
            card.Buttons.Children.Clear();
            card.Buttons.Children.Add(Card.Button("\uE892", () => _ = session?.TrySkipPreviousAsync(), "Previous"));
            card.Buttons.Children.Add(Card.Button(playing ? "\uE769" : "\uE768", () => _ = Toggle(), "Play or pause"));
            card.Buttons.Children.Add(Card.Button("\uE893", () => _ = session?.TrySkipNextAsync(), "Next"));
        }

        async Task Refresh()
        {
            try
            {
                var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                session = manager.GetCurrentSession();
                ShowButtons(session?.GetPlaybackInfo()?.PlaybackStatus ==
                            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
                var media = session is null ? null : await session.TryGetMediaPropertiesAsync();
                if (string.IsNullOrEmpty(media?.Title)) card.Show("Nothing playing");
                else card.Show(media.Title, media.Artist ?? "");
            }
            catch (Exception) // the player can vanish between calls, with various WinRT errors
            {
                card.Show("Nothing playing");
                ShowButtons(false);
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

        card.Show("Nothing playing");
        // Every second, so that pausing from the player itself shows up quickly.
        context.Every(TimeSpan.FromSeconds(1), () => _ = Refresh());
        return card;
    }

    public static FrameworkElement Volume(WidgetContext context, Color ink)
    {
        var card = context.NewCard(ink, 136, "\uE767", "Volume");
        void Show()
        {
            try
            {
                var volume = Endpoint();
                volume.GetMasterVolumeLevelScalar(out var level);
                volume.GetMute(out var muted);
                card.Show(muted ? "Muted" : $"{level * 100:0}%");
                card.Level(muted ? 0 : level);
            }
            catch (COMException) { card.Show("–", "No audio device"); }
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
        if (context.Clickable)
        {
            card.Buttons.Children.Add(Card.Button("\uE738", () => Change(-0.05f), "Quieter"));
            card.Buttons.Children.Add(Card.Button("\uE710", () => Change(0.05f), "Louder"));
            card.Buttons.Children.Add(Card.Button("\uE74F", () => Change(0), "Mute or unmute"));
        }
        context.Every(TimeSpan.FromSeconds(1), Show);
        return card;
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
