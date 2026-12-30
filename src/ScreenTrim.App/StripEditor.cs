using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ScreenTrim.App.Widgets;
using ScreenTrim.Core;

namespace ScreenTrim.App;

/// <summary>Choosing what is on a strip: a switch for each item, and the list of city clocks.</summary>
internal sealed class StripEditor
{
    private readonly Dictionary<string, ToggleButton> _toggles = [];
    private readonly Panel _cityHost;
    private readonly Action _changed;
    private List<City> _cities = [];

    public StripEditor(Panel togglesHost, Panel cityHost, Action changed)
    {
        (_cityHost, _changed) = (cityHost, changed);
        foreach (var group in WidgetCatalog.All.GroupBy(w => w.Group))
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
            var title = new TextBlock { Text = group.Key, Width = 82, Margin = new Thickness(0, 7, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            title.SetResourceReference(FrameworkElement.StyleProperty, "Hint");
            row.Children.Add(title);

            var tiles = new WrapPanel();
            foreach (var widget in group)
            {
                var label = new StackPanel { Orientation = Orientation.Horizontal };
                var icon = Glyph(widget.Icon, 13);
                icon.Margin = new Thickness(0, 0, 7, 0);
                label.Children.Add(icon);
                label.Children.Add(new TextBlock { Text = widget.Name });
                var toggle = new ToggleButton { Content = label };
                toggle.SetResourceReference(FrameworkElement.StyleProperty, "Chip");
                System.Windows.Automation.AutomationProperties.SetName(toggle, widget.Name);
                toggle.Click += (_, _) => _changed();
                tiles.Children.Add(_toggles[widget.Name] = toggle);
            }
            row.Children.Add(tiles);
            togglesHost.Children.Add(row);
        }
    }

    public List<string> Items => WidgetCatalog.All.Select(w => w.Name).Where(Has).ToList();
    public string Cities => City.Format(_cities);
    public bool Has(string name) => _toggles[name].IsChecked == true;
    public bool NeedsClicks => WidgetCatalog.All.Any(w => w.NeedsClicks && Has(w.Name));

    public void Show(MonitorSettings settings)
    {
        var on = StripItems.From(settings);
        foreach (var (name, toggle) in _toggles) toggle.IsChecked = on.Contains(name);
        _cities = City.Parse(settings.TimeZones);
        DrawCities();
    }

    private void DrawCities()
    {
        _cityHost.Children.Clear();
        foreach (var city in _cities)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = city.Name, VerticalAlignment = VerticalAlignment.Center });
            var cross = Glyph("\uE711", 9);
            cross.Margin = new Thickness(9, 0, 0, 0);
            row.Children.Add(cross);
            var chip = new Button { Content = row, ToolTip = $"Remove {city.Name} ({city.Zone})", Margin = new Thickness(0, 0, 6, 6) };
            System.Windows.Automation.AutomationProperties.SetName(chip, $"Remove {city.Name}");
            chip.Click += (_, _) => { _cities.Remove(city); DrawCities(); _changed(); };
            _cityHost.Children.Add(chip);
        }

        var add = new Button { Content = "+  Add city", Margin = new Thickness(0, 0, 0, 6) };
        add.SetResourceReference(FrameworkElement.StyleProperty, "Primary");
        add.Click += (_, _) => PickCity(add);
        _cityHost.Children.Add(add);
    }

    /// <summary>A search box over the known cities; a time zone ID such as Asia/Kathmandu works too.</summary>
    private void PickCity(UIElement anchor)
    {
        var search = new TextBox { ToolTip = "Type a city or a time zone ID" };
        var list = new ListBox
        {
            Height = 240,
            Margin = new Thickness(0, 6, 0, 0),
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            DisplayMemberPath = nameof(City.Name),
        };
        list.SetResourceReference(Control.ForegroundProperty, "Text");
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);

        var panel = new StackPanel();
        panel.Children.Add(search);
        panel.Children.Add(list);
        var card = new Border { Width = 240, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(8), Child = panel };
        card.SetResourceReference(Border.BackgroundProperty, "Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, Child = card };

        void Filter()
        {
            var text = search.Text.Trim();
            var found = City.Known.Where(c => c.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                                              && _cities.All(have => have.Name != c.Name)).ToList();
            if (found.Count == 0 && text.Contains('/') && TimeZoneInfo.TryFindSystemTimeZoneById(text, out _))
                found = City.Parse(text);
            list.ItemsSource = found;
            list.SelectedIndex = found.Count > 0 ? 0 : -1;
        }
        void Add()
        {
            if (list.SelectedItem is not City city) return;
            popup.IsOpen = false;
            _cities.Add(city);
            _toggles[StripItems.WorldClocks].IsChecked = true;
            DrawCities();
            _changed();
        }

        search.TextChanged += (_, _) => Filter();
        search.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Down && list.SelectedIndex < list.Items.Count - 1) list.SelectedIndex++;
            else if (e.Key == Key.Up && list.SelectedIndex > 0) list.SelectedIndex--;
            else if (e.Key == Key.Enter) Add();
            else if (e.Key == Key.Escape) popup.IsOpen = false;
            else return;
            list.ScrollIntoView(list.SelectedItem);
            e.Handled = true;
        };
        list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(list, (DependencyObject)e.OriginalSource) is ListBoxItem) Add();
        };
        Filter();
        popup.Opened += (_, _) => search.Focus();
        popup.IsOpen = true;
    }

    private static TextBlock Glyph(string code, double size) => new()
    {
        Text = code,
        FontSize = size,
        VerticalAlignment = VerticalAlignment.Center,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
    };
}
