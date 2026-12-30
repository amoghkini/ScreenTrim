using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ScreenTrim.App.Widgets;
using ScreenTrim.Core;

namespace ScreenTrim.App;

/// <summary>The three lists of widgets on a strip: add, remove, and drag or right-click to arrange.</summary>
internal sealed class WidgetAreas(Panel host, Action changed)
{
    private static readonly string[] Titles = ["Left / top", "Centre", "Right / bottom"];
    private const string Format = "ScreenTrim.Widget";

    private StripWidgets _widgets = new();
    private Point _pressed;

    private sealed record Source(List<string> List, int Index);

    private List<string>[] Lists => [_widgets.Left, _widgets.Center, _widgets.Right];

    public void Show(StripWidgets widgets)
    {
        _widgets = widgets;
        Draw();
    }

    private void Change()
    {
        Draw();
        changed();
    }

    private void Draw()
    {
        host.Children.Clear();
        for (var i = 0; i < 3; i++) host.Children.Add(Area(i));
    }

    private Border Area(int area)
    {
        var names = Lists[area];
        var panel = new StackPanel();

        var title = new TextBlock { Text = Titles[area], Margin = new Thickness(2, 0, 0, 8) };
        title.SetResourceReference(FrameworkElement.StyleProperty, "Hint");
        panel.Children.Add(title);

        for (var i = 0; i < names.Count; i++) panel.Children.Add(Chip(area, i));
        panel.Children.Add(AddButton(names));

        var box = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8),
            Margin = new Thickness(5, 0, 5, 0),
            MinHeight = 110,
            AllowDrop = true,
            Child = panel,
        };
        box.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        Accept(box, names, () => names.Count);
        return box;
    }

    private Button Chip(int area, int index)
    {
        var names = Lists[area];
        var info = WidgetCatalog.Find(names[index]);

        var row = new DockPanel();
        var remove = new Button { ToolTip = "Remove", Padding = new Thickness(5, 3, 5, 3), Content = Glyph("\uE711", 9) };
        remove.SetResourceReference(FrameworkElement.StyleProperty, "Ghost");
        remove.Click += (_, _) => { names.RemoveAt(index); Change(); };
        DockPanel.SetDock(remove, Dock.Right);
        row.Children.Add(remove);
        var icon = Glyph(info?.Icon ?? "\uE9CE", 14);
        icon.Margin = new Thickness(0, 0, 8, 0);
        icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(new TextBlock
        {
            Text = names[index],
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });

        var chip = new Button
        {
            Content = row,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(10, 3, 4, 3),
            Margin = new Thickness(0, 0, 0, 6),
            Cursor = Cursors.SizeAll,
            AllowDrop = true,
            ContextMenu = ChipMenu(area, index),
            ToolTip = "Drag to move, right-click for more",
        };
        System.Windows.Automation.AutomationProperties.SetName(chip, names[index]);

        chip.PreviewMouseLeftButtonDown += (_, e) => _pressed = e.GetPosition(null);
        chip.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || remove.IsMouseOver) return;
            var moved = e.GetPosition(null) - _pressed;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            DragDrop.DoDragDrop(chip, new DataObject(Format, new Source(names, index)), DragDropEffects.Move);
        };
        Accept(chip, names, () => index);
        return chip;
    }

    /// <summary>Lets a dragged widget be dropped here, before the position given.</summary>
    private void Accept(UIElement target, List<string> into, Func<int> position)
    {
        target.DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(Format) ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        };
        target.Drop += (_, e) =>
        {
            if (e.Data.GetData(Format) is not Source source) return;
            e.Handled = true;
            Move(source, into, position());
        };
    }

    private void Move(Source source, List<string> into, int at)
    {
        var name = source.List[source.Index];
        source.List.RemoveAt(source.Index);
        into.Insert(Math.Clamp(at, 0, into.Count), name);
        Change();
    }

    // The same moves as dragging, for the keyboard.
    private ContextMenu ChipMenu(int area, int index)
    {
        var names = Lists[area];
        var menu = new ContextMenu();
        void Add(string header, bool enabled, Action action)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        Add("Move up", index > 0, () => Move(new Source(names, index), names, index - 1));
        Add("Move down", index < names.Count - 1, () => Move(new Source(names, index), names, index + 1));
        for (var other = 0; other < 3; other++)
        {
            if (other == area) continue;
            var target = Lists[other];
            Add($"Move to {Titles[other].ToLowerInvariant()}", true, () => Move(new Source(names, index), target, target.Count));
        }
        menu.Items.Add(new Separator());
        Add("Remove", true, () => { names.RemoveAt(index); Change(); });
        return menu;
    }

    private Button AddButton(List<string> names)
    {
        var label = new StackPanel { Orientation = Orientation.Horizontal };
        label.Children.Add(Glyph("\uE710", 11));
        label.Children.Add(new TextBlock { Text = "Add widget", Margin = new Thickness(8, 0, 0, 0) });
        var button = new Button { Content = label };
        button.SetResourceReference(FrameworkElement.StyleProperty, "Ghost");

        button.Click += (_, _) =>
        {
            var popup = new Popup
            {
                PlacementTarget = button,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
            };
            popup.Child = Gallery(name =>
            {
                popup.IsOpen = false;
                names.Add(name);
                Change();
            });
            popup.IsOpen = true;
        };
        return button;
    }

    /// <summary>All widgets by group, as tiles.</summary>
    private static Border Gallery(Action<string> pick)
    {
        var groups = new StackPanel();
        foreach (var group in WidgetCatalog.All.GroupBy(w => w.Group))
        {
            var title = new TextBlock { Text = group.Key, Margin = new Thickness(6, 8, 0, 4) };
            title.SetResourceReference(FrameworkElement.StyleProperty, "Hint");
            groups.Children.Add(title);

            var tiles = new UniformGrid { Columns = 2 };
            foreach (var widget in group)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                var icon = Glyph(widget.Icon, 14);
                icon.Width = 26;
                icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                row.Children.Add(icon);
                row.Children.Add(new TextBlock { Text = widget.Name, VerticalAlignment = VerticalAlignment.Center });
                var tile = new Button { Content = row, HorizontalContentAlignment = HorizontalAlignment.Left };
                tile.SetResourceReference(FrameworkElement.StyleProperty, "Ghost");
                tile.Click += (_, _) => pick(widget.Name);
                tiles.Children.Add(tile);
            }
            groups.Children.Add(tiles);
        }

        var card = new Border
        {
            Width = 330,
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 2, 8, 8),
            Child = new ScrollViewer { Content = groups, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
        };
        card.SetResourceReference(Border.BackgroundProperty, "Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
        card.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Text");
        return card;
    }

    private static TextBlock Glyph(string code, double size)
    {
        var text = new TextBlock { Text = code, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        text.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        return text;
    }
}
