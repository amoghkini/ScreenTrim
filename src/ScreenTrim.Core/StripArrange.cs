namespace ScreenTrim.Core;

/// <summary>Where one card starts along the strip.</summary>
public readonly record struct Slot(int Item, double At);

/// <summary>The clock's position and the cards of each page. More than one page means they rotate.</summary>
public sealed record StripPlan(double HeroAt, IReadOnlyList<IReadOnlyList<Slot>> Pages);

public static class StripArrange
{
    /// <summary>
    /// Places cards along a strip. With <paramref name="centred"/>, the hero stays in the exact middle,
    /// the first <paramref name="near"/> items gather beside it and the rest sit at the two ends, both
    /// sides filled evenly. Otherwise everything follows the hero from the start (side strips).
    /// </summary>
    public static StripPlan Arrange(double length, double hero, IReadOnlyList<double> items, int near,
        double gap, bool centred, IReadOnlyList<(double From, double To)>? blocked = null)
    {
        if (blocked is { Count: > 0 }) return Around(length, hero, items, near, gap, centred, blocked);

        var heroAt = !centred ? gap : Math.Max(0, (length - hero) / 2);
        var pages = new List<IReadOnlyList<Slot>>();
        // Room for cards on one side of the hero, with a gap before each card and at the strip's end.
        var room = centred
            ? (hero > 0 ? (length - hero) / 2 : length / 2) - gap
            : length - gap - (hero > 0 ? hero + gap : 0) - gap;

        var waiting = Enumerable.Range(0, items.Count).Where(i => items[i] + gap <= room + 0.001).ToList();
        while (waiting.Count > 0)
        {
            var sides = new[] { new List<int>(), new List<int>() };
            var used = new double[2];
            var taken = 0;
            foreach (var item in waiting)
            {
                var need = items[item] + gap;
                var side = centred && used[1] < used[0] ? 1 : 0;
                if (used[side] + need > room + 0.001) break;
                sides[side].Add(item);
                used[side] += need;
                taken++;
            }
            waiting.RemoveRange(0, taken);
            pages.Add(centred ? Centred(sides) : Following(sides[0]));
        }
        if (pages.Count == 0) pages.Add([]);
        return new StripPlan(heroAt, pages);

        List<Slot> Following(List<int> line)
        {
            var at = hero > 0 ? heroAt + hero + gap : gap;
            var slots = new List<Slot>();
            foreach (var item in line)
            {
                slots.Add(new Slot(item, at));
                at += items[item] + gap;
            }
            return slots;
        }

        List<Slot> Centred(List<int>[] sides)
        {
            var slots = new List<Slot>();
            var middle = length / 2;
            var half = hero > 0 ? hero / 2 : 0;
            for (var side = 0; side < 2; side++)
            {
                var direction = side == 0 ? -1 : 1;
                // Distances are measured outwards from the middle, then mirrored for the left side.
                void Add(int item, double from) =>
                    slots.Add(new Slot(item, direction < 0 ? middle - from - items[item] : middle + from));

                var inner = half + gap;
                foreach (var item in sides[side].Where(i => i < near || hero <= 0))
                {
                    if (hero <= 0 && inner == gap) inner = gap / 2;
                    Add(item, inner);
                    inner += items[item] + gap;
                }
                var outer = length / 2 - gap;
                foreach (var item in sides[side].Where(i => i >= near && hero > 0))
                {
                    outer -= items[item];
                    Add(item, outer);
                    outer -= gap;
                }
            }
            return slots;
        }
    }

    /// <summary>
    /// The same, keeping clear of damaged stretches: the hero goes to the free place nearest the middle,
    /// near items as close to it as they can and the rest as far out. An item with no room is left off.
    /// </summary>
    private static StripPlan Around(double length, double hero, IReadOnlyList<double> items, int near,
        double gap, bool centred, IReadOnlyList<(double From, double To)> blocked)
    {
        var open = new List<(double From, double To)> { (gap, length - gap) };
        foreach (var (from, to) in blocked) Take(open, from, to);

        var middle = length / 2;
        var heroAt = centred ? middle - hero / 2 : gap;
        if (hero > 0)
        {
            // With no stretch wide enough, the clock stays where it would be.
            heroAt = Best(open, hero, x => centred ? Math.Abs(x + hero / 2 - middle) : x,
                centred ? middle - hero / 2 : gap) ?? heroAt;
            Take(open, heroAt - gap, heroAt + hero + gap);
        }
        var heroMiddle = hero > 0 ? heroAt + hero / 2 : middle;

        var waiting = Enumerable.Range(0, items.Count).ToList();
        var pages = new List<IReadOnlyList<Slot>>();
        while (waiting.Count > 0)
        {
            var free = open.ToList();
            var slots = new List<Slot>();
            var used = new double[2];
            foreach (var item in waiting.ToList())
            {
                var width = items[item];
                double Cost(double x)
                {
                    if (!centred) return x;
                    var centre = x + width / 2;
                    if (item < near && hero > 0) return Math.Abs(centre - heroMiddle);
                    // Far items go to the ends, to the emptier side first.
                    var side = centre < middle ? 0 : 1;
                    return Math.Min(x, length - x - width) + (used[side] > used[1 - side] ? length : 0);
                }
                var wanted = !centred ? gap : item < near && hero > 0 ? heroMiddle - width / 2 : double.NaN;
                if (Best(free, width, Cost, wanted) is not { } at) continue;
                slots.Add(new Slot(item, at));
                used[at + width / 2 < middle ? 0 : 1] += width;
                Take(free, at - gap, at + width + gap);
                waiting.Remove(item);
            }
            if (slots.Count == 0) break;
            pages.Add(slots);
        }
        if (pages.Count == 0) pages.Add([]);
        return new StripPlan(heroAt, pages);
    }

    private static void Take(List<(double From, double To)> free, double from, double to)
    {
        for (var i = free.Count - 1; i >= 0; i--)
        {
            var (a, b) = free[i];
            if (to <= a || from >= b) continue;
            free.RemoveAt(i);
            if (to < b) free.Insert(i, (to, b));
            if (from > a) free.Insert(i, (a, from));
        }
    }

    /// <summary>The cheapest start for something this wide: an end of a free stretch, or the wanted spot.</summary>
    private static double? Best(List<(double From, double To)> free, double width, Func<double, double> cost,
        double wanted)
    {
        double? best = null;
        foreach (var (from, to) in free)
        {
            var last = to - width;
            if (last < from - 0.001) continue;
            last = Math.Max(from, last);
            double[] tries = double.IsNaN(wanted) ? [from, last] : [from, last, Math.Clamp(wanted, from, last)];
            foreach (var x in tries)
                if (best is null || cost(x) < cost(best.Value)) best = x;
        }
        return best;
    }
}
