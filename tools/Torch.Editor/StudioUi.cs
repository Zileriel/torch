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
        if (flat) b.Style = (Style)Application.Current.FindResource("Flat");
        b.Click += (_, _) => action();
        return b;
    }
    public static FrameworkElement Icon(string kind, string color = "#A0AAB8", double size = 16)
    {
        var data = kind switch
        {
            "folder" => "M2,5 L7,5 9,7 18,7 18,16 2,16 Z",
            "scene" => "M10,2 L18,6 18,14 10,18 2,14 2,6 Z M2,6 L10,10 18,6 M10,10 L10,18",
            "script" => "M5,2 L13,2 17,6 17,18 5,18 Z M13,2 L13,6 17,6 M8,10 L14,10 M8,13 L14,13",
            "image" => "M2,3 L18,3 18,17 2,17 Z M3,15 L8,9 11,12 14,8 18,14 M6,6 L8,6 8,8 6,8 Z",
            "sound" => "M2,8 L6,8 10,4 10,16 6,12 2,12 Z M13,6 Q18,10 13,14",
            _ => "M10,2 L18,6 18,14 10,18 2,14 2,6 Z M2,6 L10,10 18,6 M10,10 L10,18"
        };
        return new Viewbox
        {
            Width = size, Height = size, Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data), Stroke = Color(color), StrokeThickness = 1.5,
                StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent
            }
        };
    }
    public static DockPanel Header(string title, params UIElement[] actions)
    {
        var panel = new DockPanel { Margin = new(10, 4, 8, 4), LastChildFill = true };
        var right = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var a in actions) right.Children.Add(a);
        DockPanel.SetDock(right, Dock.Right);
        panel.Children.Add(right);
        var label = Text(title, 13);
        label.FontWeight = FontWeights.SemiBold;
        panel.Children.Add(label);
        return panel;
    }
    public static Border PanelHeader(UIElement content) => new()
    {
        Background = Brush("Panel"), BorderBrush = Brush("Line"), BorderThickness = new(0, 0, 0, 1),
        MinHeight = 35, Child = content
    };
    public static StackPanel Stack() => new() { Margin = new(10), Orientation = Orientation.Vertical };
    public static void Section(StackPanel panel, string title)
    {
        var label = Text(title, 11, "#A0A6B1");
        label.FontWeight = FontWeights.SemiBold;
        label.Margin = new(0, 14, 0, 6);
        panel.Children.Add(label);
    }
    public static Border Surface(UIElement child) => new() { Background = Brush("Panel"), Child = child };
}
