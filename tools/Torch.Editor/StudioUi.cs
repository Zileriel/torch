using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Torch.Editor;

internal static class StudioUi
{
    public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);
    public static SolidColorBrush Color(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    public static TextBlock Text(string text, double size = 13, string? color = null) => new()
    {
        Text = text, FontSize = size, Foreground = color is null ? Brush("Text") : Color(color),
        TextTrimming = TextTrimming.CharacterEllipsis
    };
    public static Button Button(string text, Action action, bool flat = true)
    {
        var b = new Button { Content = text, Margin = new(2), Padding = new(8, 4, 8, 4) };
        var icon = text switch
        {
            "+" or "Add" or "Group" => "plus", "Import" => "import", "Folder" => "folder",
            "Refresh" => "refresh", "Delete" => "delete", "Duplicate" => "duplicate",
            "Open" => "open", "Clear" => "delete", "Export CSV" => "save", _ => null
        };
        if (icon is not null)
        {
            b.Tag = icon; b.Style = (Style)Application.Current.FindResource("IconButton");
        }
        else if (flat) b.Style = (Style)Application.Current.FindResource("Flat");
        b.Click += (_, _) => action();
        return b;
    }
    public static FrameworkElement Icon(string kind, string color = "#A0AAB8", double size = 16)
    {
        return new StudioIcon { Kind = kind, Ink = Color(color), Width = size, Height = size };
    }
    public static StackPanel IconLabel(string title, string icon)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(Icon(icon, "#A7B3C4", 17));
        var label = Text(title, 13); label.FontWeight = FontWeights.SemiBold; label.Margin = new(8, 0, 0, 0);
        row.Children.Add(label);
        return row;
    }
    public static DockPanel Header(string title, params UIElement[] actions)
    {
        var panel = new DockPanel { Margin = new(12, 4, 8, 4), LastChildFill = true };
        var right = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var a in actions) right.Children.Add(a);
        DockPanel.SetDock(right, Dock.Right);
        panel.Children.Add(right);
        var icon = title switch { "Scene tree" => "tree", "Inspector" => "inspector", "Assets" => "assets", _ => "layers" };
        panel.Children.Add(IconLabel(title, icon));
        return panel;
    }
    public static Border PanelHeader(UIElement content) => new()
    {
        Background = Color("#252A34"), BorderBrush = Brush("Line"), BorderThickness = new(0, 0, 0, 1),
        MinHeight = 38, Child = content
    };
    public static StackPanel Stack() => new() { Margin = new(10), Orientation = Orientation.Vertical };
    public static void Section(StackPanel panel, string title)
    {
        var divider = new DockPanel { Margin = new(0, 15, 0, 6), LastChildFill = true };
        var label = Text(title, 10, "#AAB5C5");
        label.FontWeight = FontWeights.SemiBold;
        label.Margin = new(0, 0, 8, 0);
        DockPanel.SetDock(label, Dock.Left); divider.Children.Add(label);
        divider.Children.Add(new Border { Height = 1, Background = Brush("Line"), VerticalAlignment = VerticalAlignment.Center });
        panel.Children.Add(divider);
    }
    public static Border Surface(UIElement child) => new() { Background = Brush("Panel"), Child = child };
}
