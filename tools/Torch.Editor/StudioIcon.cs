using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Torch.Editor;

/// <summary>Resolution-independent, consistently weighted editor icons.</summary>
public sealed class StudioIcon : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(string), typeof(StudioIcon), new FrameworkPropertyMetadata("scene", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty InkProperty = DependencyProperty.Register(
        nameof(Ink), typeof(Brush), typeof(StudioIcon), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public Brush Ink { get => (Brush)GetValue(InkProperty); set => SetValue(InkProperty, value); }

    private static readonly Dictionary<string, string> Paths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["scene"] = "M12,2 L21,7 L21,17 L12,22 L3,17 L3,7 Z M3,7 L12,12 L21,7 M12,12 L12,22",
        ["tree"] = "M5,3 L5,18 L10,18 M5,8 L10,8 M10,5 L19,5 L19,11 L10,11 Z M10,15 L19,15 L19,21 L10,21 Z",
        ["inspector"] = "M4,5 L20,5 M4,12 L20,12 M4,19 L20,19 M8,3 L8,7 M15,10 L15,14 M10,17 L10,21",
        ["folder"] = "M3,6 L9,6 L11,8 L21,8 L21,19 L3,19 Z",
        ["assets"] = "M3,4 L10,4 L10,11 L3,11 Z M14,4 L21,4 L21,11 L14,11 Z M3,15 L10,15 L10,22 L3,22 Z M14,15 L21,15 L21,22 L14,22 Z",
        ["script"] = "M6,2 L15,2 L20,7 L20,22 L6,22 Z M15,2 L15,7 L20,7 M9,12 L16,12 M9,16 L16,16",
        ["image"] = "M3,4 L21,4 L21,20 L3,20 Z M3,17 L9,11 L13,15 L16,12 L21,17 M8,7 L10,7 L10,9 L8,9 Z",
        ["sound"] = "M3,9 L7,9 L12,4 L12,20 L7,15 L3,15 Z M15,8 Q21,12 15,16 M18,5 Q26,12 18,19",
        ["shader"] = "M12,2 L21,7 L21,17 L12,22 L3,17 L3,7 Z M3,7 L21,17 M21,7 L3,17 M12,2 L12,22",
        ["console"] = "M3,5 L21,5 L21,19 L3,19 Z M6,9 L10,12 L6,15 M12,15 L17,15",
        ["profiler"] = "M3,19 L21,19 M5,16 L5,12 M10,16 L10,7 M15,16 L15,10 M20,16 L20,4",
        ["runtime"] = "M3,12 L7,12 L10,5 L14,19 L17,12 L21,12",
        ["open"] = "M3,18 L3,6 L9,6 L11,8 L19,8 L19,11 M3,19 L6,11 L22,11 L19,19 Z",
        ["save"] = "M4,3 L17,3 L21,7 L21,21 L3,21 L3,3 Z M7,3 L7,9 L16,9 L16,3 M7,21 L7,14 L17,14 L17,21",
        ["undo"] = "M9,5 L3,11 L9,16 M3,11 L14,11 Q21,11 21,19",
        ["redo"] = "M15,5 L21,11 L15,16 M21,11 L10,11 Q3,11 3,19",
        ["run"] = "M7,4 L20,12 L7,20 Z",
        ["stop"] = "M5,5 L19,5 L19,19 L5,19 Z",
        ["build"] = "M4,8 L12,3 L20,8 L20,17 L12,22 L4,17 Z M4,8 L12,13 L20,8 M12,13 L12,22",
        ["select"] = "M5,3 L19,13 L13,14 L16,20 L13,22 L10,15 L5,19 Z",
        ["move"] = "M12,2 L12,22 M2,12 L22,12 M9,5 L12,2 L15,5 M9,19 L12,22 L15,19 M5,9 L2,12 L5,15 M19,9 L22,12 L19,15",
        ["rotate"] = "M20,9 Q17,3 11,4 Q4,5 4,12 Q4,20 12,20 Q17,20 20,16 M16,9 L21,9 L21,4",
        ["scale"] = "M4,4 L11,4 M4,4 L4,11 M20,20 L13,20 M20,20 L20,13 M4,4 L20,20",
        ["frame"] = "M3,9 L3,3 L9,3 M15,3 L21,3 L21,9 M21,15 L21,21 L15,21 M9,21 L3,21 L3,15 M9,9 L15,9 L15,15 L9,15 Z",
        ["grid"] = "M3,3 L21,3 L21,21 L3,21 Z M9,3 L9,21 M15,3 L15,21 M3,9 L21,9 M3,15 L21,15",
        ["snap"] = "M4,4 L9,4 L9,13 Q12,18 15,13 L15,4 L20,4 L20,14 Q19,22 12,22 Q5,22 4,14 Z M4,9 L9,9 M15,9 L20,9",
        ["layers"] = "M12,3 L22,8 L12,13 L2,8 Z M3,12 L12,17 L21,12 M3,16 L12,21 L21,16",
        ["search"] = "M16,10 Q16,16 10,16 Q4,16 4,10 Q4,4 10,4 Q16,4 16,10 Z M15,15 L21,21",
        ["plus"] = "M12,4 L12,20 M4,12 L20,12",
        ["down"] = "M6,9 L12,15 L18,9",
        ["right"] = "M9,6 L15,12 L9,18",
        ["refresh"] = "M20,9 Q18,3 12,3 Q5,3 3,9 M3,15 Q5,21 12,21 Q19,21 21,15 M16,9 L21,9 L21,4 M8,15 L3,15 L3,20",
        ["import"] = "M12,3 L12,15 M7,10 L12,15 L17,10 M4,16 L4,21 L20,21 L20,16",
        ["duplicate"] = "M8,8 L21,8 L21,21 L8,21 Z M3,16 L3,3 L16,3",
        ["delete"] = "M4,6 L20,6 M9,6 L9,3 L15,3 L15,6 M6,6 L7,21 L17,21 L18,6 M10,10 L10,17 M14,10 L14,17"
    };
    private static readonly Dictionary<string, Geometry> Geometries = Paths.ToDictionary(p => p.Key, p => Geometry.Parse(p.Value), StringComparer.OrdinalIgnoreCase);
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (!Geometries.TryGetValue(Kind, out var geometry)) geometry = Geometries["scene"];
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        dc.PushTransform(new TranslateTransform((ActualWidth - size) / 2, (ActualHeight - size) / 2));
        dc.PushTransform(new ScaleTransform(size / 24, size / 24));
        var pen = new Pen(Ink, 1.65) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        dc.DrawGeometry(null, pen, geometry);
        dc.Pop(); dc.Pop();
    }
}
