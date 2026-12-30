using ScreenTrim.Core;

namespace ScreenTrim.Core.Tests;

public class CoreTests
{
    private static readonly PixelRect Second = new(1920, 0, 3840, 1080);

    [Fact]
    public void Bottom_fifth_of_1080p_is_216_pixels() =>
        Assert.Equal(216, StripLayout.Thickness(Second, ScreenEdge.Bottom, 20));

    [Fact]
    public void Taskbar_inside_the_strip_is_not_added_on_top()
    {
        var aboveTaskbar = Second with { Bottom = 1032 };
        var rect = StripLayout.Reserve(Second, aboveTaskbar, ScreenEdge.Bottom, 216);
        Assert.Equal(new PixelRect(1920, 864, 3840, 1032), rect);
    }

    [Fact]
    public void Strip_thinner_than_the_taskbar_reserves_nothing()
    {
        var rect = StripLayout.Reserve(Second, Second with { Bottom = 1032 }, ScreenEdge.Bottom, 20);
        Assert.Equal(0, rect.Height);
    }

    [Fact]
    public void Left_strip_starts_at_the_monitor_edge() =>
        Assert.Equal(new PixelRect(1920, 0, 2112, 1080), StripLayout.Reserve(Second, Second, ScreenEdge.Left, 192));

    [Fact]
    public void Opposite_margins_leave_the_monitor_usable()
    {
        var margins = new MonitorMargins(Left: -5, Top: 50, Right: double.NaN, Bottom: 50).Normalized();
        Assert.Equal(new MonitorMargins(0, 50, 0, 10), margins);
    }

    [Fact]
    public void Settings_round_trip_and_survive_a_corrupt_file()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var store = new SettingsStore(Path.Combine(dir.FullName, "settings.json"));
            var settings = new AppSettings();
            settings.Monitors["A"] = new MonitorSettings(new MonitorMargins(Bottom: 20), "Clock");
            store.Save(settings);
            Assert.Equal(settings.Monitors["A"], store.Load().Monitors["a"]);

            File.WriteAllText(store.Path, "{ not json");
            Assert.Empty(store.Load().Monitors);
            Assert.True(File.Exists(store.Path + ".bad"));
        }
        finally { dir.Delete(recursive: true); }
    }
}

public class TaskbarLayoutTests
{
    private static readonly PixelRect Monitor = new(1920, 0, 3840, 1080);
    private static readonly PixelRect Home = new(1920, 1032, 3840, 1080);

    [Fact]
    public void Taskbar_moves_to_sit_directly_above_the_strip()
    {
        var moved = TaskbarLayout.Place(Monitor, Home, ScreenEdge.Bottom, 216);
        Assert.Equal(new PixelRect(1920, 816, 3840, 864), moved);
        Assert.Equal(ScreenEdge.Bottom, TaskbarLayout.EdgeOf(Monitor, moved));
        Assert.Equal(Home, TaskbarLayout.Place(Monitor, moved, ScreenEdge.Bottom, 0));
    }

    [Fact]
    public void Reservation_includes_room_for_the_moved_taskbar()
    {
        var rect = StripLayout.Reserve(Monitor, Monitor with { Bottom = 1032 }, ScreenEdge.Bottom, 216 + 48);
        Assert.Equal(new PixelRect(1920, 816, 3840, 1032), rect);
    }
}

public class ClockTimingTests
{
    [Theory]
    [InlineData(0, 1000)]
    [InlineData(250, 750)]
    [InlineData(999, 1)]
    public void Next_tick_lands_on_the_second_change(int millisecond, int wait) =>
        Assert.Equal(TimeSpan.FromMilliseconds(wait),
            ClockTiming.UntilNextSecond(new DateTime(2026, 12, 31, 10, 0, 5, millisecond)));
}

public class CursorGuardTests
{
    private static readonly PixelRect First = new(0, 0, 1920, 1080);
    private static readonly PixelRect Second = new(1920, 0, 3840, 1080);
    private static readonly PixelRect[] Both = [First, Second];
    private static readonly BlockedStrip[] Bottom = [new(Second, ScreenEdge.Bottom, Second with { Top = 864 })];
    private static readonly BlockedStrip[] Left = [new(Second, ScreenEdge.Left, Second with { Right = 2112 })];

    [Theory]
    [InlineData(2500, 800, 2500, 900, 2500, 863)]   // down into the strip
    [InlineData(1900, 1000, 1925, 1000, 1925, 863)] // sideways from the other screen
    public void Pointer_stays_above_a_bottom_strip(int fromX, int fromY, int toX, int toY, int x, int y) =>
        Assert.Equal(new PixelPoint(x, y), CursorGuard.Redirect(Bottom, Both, new(fromX, fromY), new(toX, toY)));

    [Fact]
    public void Moves_outside_the_strip_are_left_alone() =>
        Assert.Null(CursorGuard.Redirect(Bottom, Both, new(2500, 500), new(2500, 863)));

    [Fact]
    public void A_strip_between_two_screens_is_jumped_both_ways()
    {
        Assert.Equal(new PixelPoint(2112, 500), CursorGuard.Redirect(Left, Both, new(1919, 500), new(1925, 500)));
        Assert.Equal(new PixelPoint(1919, 500), CursorGuard.Redirect(Left, Both, new(2112, 500), new(2100, 500)));
    }
}

public class MapLayoutTests
{
    [Fact]
    public void Keeps_the_arrangement_including_screens_left_of_and_above_the_primary()
    {
        var map = MapLayout.Fit([new(0, 0, 1920, 1080), new(-1920, -1080, 0, 0)], 384, 300);
        Assert.Equal(new MapRect(192, 150, 192, 108), map[0]);
        Assert.Equal(new MapRect(0, 42, 192, 108), map[1]);
    }

    [Fact]
    public void Settings_saved_before_enable_and_colour_existed_load_as_enabled_and_black()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, """{"Monitors":{"A":{"Margins":{"Bottom":20},"Content":"Clock"}}}""");
            var loaded = new SettingsStore(file).Load().Monitors["A"];
            Assert.True(loaded.Enabled);
            Assert.Equal("Black", loaded.Color);
        }
        finally { File.Delete(file); }
    }
}
