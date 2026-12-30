using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ScreenTrim.Core;

namespace ScreenTrim.App.Widgets;

/// <summary>
/// Lays the cards out for the strip's size: scaled to its thickness, the clock in the middle and the
/// rest around it. What still does not fit after shrinking a little takes turns, page by page.
/// </summary>
internal sealed class CardsPanel(bool vertical) : Panel
{
    private const double Gap = 10;
    private int _page, _pages = 1;

    /// <summary>The clock, if it is on the strip. Must also be a child.</summary>
    public FrameworkElement? Hero { get; set; }
    /// <summary>How many of the other cards, from the first, belong beside the clock.</summary>
    public int Near { get; set; }
    /// <summary>Damaged stretches that get no card.</summary>
    public IReadOnlyList<Zone> Blocked { get; set; } = [];

    public void NextPage()
    {
        if (_pages < 2) return;
        _page = (_page + 1) % _pages;
        InvalidateArrange();
    }

    protected override Size MeasureOverride(Size available)
    {
        foreach (UIElement child in Children) child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return new Size(double.IsInfinity(available.Width) ? 0 : available.Width,
            double.IsInfinity(available.Height) ? 0 : available.Height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        var items = Children.OfType<FrameworkElement>().Where(c => c != Hero).ToList();
        if (size.Width <= 0 || size.Height <= 0 || Children.Count == 0) return size;

        var widest = Children.OfType<FrameworkElement>().Max(c => c.DesiredSize.Width);
        var full = Math.Min(2.4, vertical ? size.Width / (widest + Gap * 2) : size.Height / (Card.DesignHeight + Gap));

        double Length(FrameworkElement card) => vertical ? card.DesiredSize.Height : card.DesiredSize.Width;
        StripPlan Plan(double scale)
        {
            var length = (vertical ? size.Height : size.Width) / scale;
            return StripArrange.Arrange(length, Hero is null ? 0 : Length(Hero), items.Select(Length).ToList(),
                Near, Gap, centred: !vertical, Blocked.Select(z => (z.From * length, z.To * length)).ToList());
        }
        // Fewer cards left off matters more than fewer pages.
        (int, int) Cost(StripPlan p) => (items.Count - p.Pages.Sum(page => page.Count), p.Pages.Count);

        var scale = full;
        var plan = Plan(scale);
        for (var step = 1; Cost(plan).CompareTo((0, 1)) > 0 && step <= 6; step++)
        {
            var smaller = full * (1 - step * 0.05);
            var tried = Plan(smaller);
            if (Cost(tried).CompareTo(Cost(plan)) < 0) (scale, plan) = (smaller, tried);
        }
        _pages = plan.Pages.Count;
        _page %= _pages;

        var shown = plan.Pages[_page].ToDictionary(s => items[s.Item], s => s.At);
        if (Hero is not null) shown[Hero] = plan.HeroAt;

        foreach (FrameworkElement card in Children)
        {
            var want = card.DesiredSize;
            var visible = shown.TryGetValue(card, out var at);
            var x = vertical ? (size.Width - want.Width * scale) / 2 : at * scale;
            var y = vertical ? at * scale : (size.Height - want.Height * scale) / 2;
            card.RenderTransform = new ScaleTransform(scale, scale);
            card.Arrange(new Rect(new Point(x, y), want));

            // Faded rather than collapsed, which would measure again from within arranging.
            if (card.IsHitTestVisible == visible) continue;
            card.IsHitTestVisible = visible;
            card.BeginAnimation(OpacityProperty, new DoubleAnimation(visible ? 1 : 0, TimeSpan.FromMilliseconds(350)));
        }
        return size;
    }
}
