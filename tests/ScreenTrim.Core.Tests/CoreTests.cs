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

public class StripArrangeTests
{
    [Fact]
    public void Clock_stays_in_the_middle_with_cities_beside_it_and_other_cards_at_the_ends()
    {
        var plan = StripArrange.Arrange(1000, 200, [100, 100, 100, 100], near: 2, gap: 10, centred: true);
        Assert.Equal(400, plan.HeroAt);
        var at = Assert.Single(plan.Pages).ToDictionary(s => s.Item, s => s.At);
        Assert.Equal(290, at[0]); // cities hug the clock
        Assert.Equal(610, at[1]);
        Assert.Equal(10, at[2]);  // the rest sit at the ends
        Assert.Equal(890, at[3]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cards_that_do_not_fit_move_to_further_pages_without_overlapping(bool centred)
    {
        double[] items = [150, 150, 150, 150, 150, 150, 150];
        var plan = StripArrange.Arrange(800, 260, items, near: 2, gap: 10, centred);
        Assert.True(plan.Pages.Count > 1);
        Assert.Equal(Enumerable.Range(0, items.Length), plan.Pages.SelectMany(p => p).Select(s => s.Item).Order());
        foreach (var page in plan.Pages)
        {
            var spans = page.Select(s => (From: s.At, To: s.At + items[s.Item]))
                .Append((plan.HeroAt, plan.HeroAt + 260)).OrderBy(s => s.Item1).ToList();
            Assert.True(spans[0].Item1 >= 0 && spans[^1].Item2 <= 800);
            for (var i = 1; i < spans.Count; i++) Assert.True(spans[i].Item1 >= spans[i - 1].Item2);
        }
    }
}

public class CountdownTimerTests
{
    private static readonly DateTime Now = new(2026, 12, 31, 10, 0, 0);

    [Fact]
    public void Pausing_holds_the_time_left_and_finishing_is_reported_once()
    {
        var timer = new CountdownTimer();
        timer.Start(TimeSpan.FromMinutes(5), Now);
        timer.Toggle(Now.AddMinutes(2));
        Assert.Equal(TimeSpan.FromMinutes(3), timer.Left(Now.AddHours(1)));

        timer.Toggle(Now.AddHours(1));
        timer.Add(TimeSpan.FromMinutes(1), Now.AddHours(1));
        Assert.False(timer.Tick(Now.AddHours(1).AddMinutes(3)));
        Assert.True(timer.Tick(Now.AddHours(1).AddMinutes(4)));
        Assert.False(timer.Tick(Now.AddHours(1).AddMinutes(5)));
        Assert.Equal(TimerState.Finished, timer.State);
    }
}

public class StripSettingsTests
{
    [Fact]
    public void Widgets_saved_by_areas_carry_over_with_date_and_12_hour_folded_into_the_clock()
    {
        var old = new MonitorSettings(new MonitorMargins(Bottom: 13),
            Widgets: new StripWidgets { Left = ["CPU"], Center = ["Clock (12-hour)", "Date"] });
        Assert.Equal(["CPU", "Clock"], StripItems.From(old));
        Assert.True(StripItems.Uses12Hour(old));
    }

    [Fact]
    public void City_clocks_keep_their_names_and_read_plain_time_zones()
    {
        var cities = City.Parse("Europe/London, Mumbai|Asia/Kolkata");
        Assert.Equal([new City("London", "Europe/London"), new City("Mumbai", "Asia/Kolkata")], cities);
        Assert.Equal(cities, City.Parse(City.Format(cities)));
        Assert.All(City.Known, c => Assert.True(TimeZoneInfo.TryFindSystemTimeZoneById(c.Zone, out _), c.Zone));
    }
}

public class BadZoneTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void No_card_is_placed_on_a_damaged_stretch(bool centred)
    {
        double[] items = [120, 120, 120, 120, 120, 120];
        (double, double)[] bad = [(180, 260), (480, 540), (900, 1000)];
        var plan = StripArrange.Arrange(1200, 200, items, near: 2, gap: 10, centred, bad);

        Assert.Equal(Enumerable.Range(0, items.Length), plan.Pages.SelectMany(p => p).Select(s => s.Item).Order());
        foreach (var page in plan.Pages)
        {
            var spans = page.Select(s => (From: s.At, To: s.At + items[s.Item]))
                .Append((From: plan.HeroAt, To: plan.HeroAt + 200)).OrderBy(s => s.From).ToList();
            Assert.All(spans, s => Assert.All(bad, z => Assert.True(s.To <= z.Item1 || s.From >= z.Item2)));
            for (var i = 1; i < spans.Count; i++) Assert.True(spans[i].From >= spans[i - 1].To);
        }
    }

    [Fact]
    public void Marks_that_touch_become_one() =>
        Assert.Equal([new Zone(0.1, 0.4), new Zone(0.7, 0.8)],
            Zone.Add([new Zone(0.7, 0.8), new Zone(0.1, 0.2)], new Zone(0.15, 0.4)));
}
