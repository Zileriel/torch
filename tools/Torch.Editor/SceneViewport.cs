using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Torch.Editor.Core;
using Point = System.Windows.Point;

namespace Torch.Editor;

public sealed class SceneViewport : FrameworkElement
{
    private static readonly Dictionary<string, Brush> BrushesByColor = new();
    private readonly Dictionary<string, DrawingGroup> art = new();
    private Point pan;
    private Point centerWorld;
    private double zoom = 1;
    private bool autoFrame = true;
    private Point last;
    private Point start;
    private bool panning, dragging;
    private int? dragId;
    private double[] original = [0, 0];
    private Vector delta;
    public SceneDocument? Document { get; set; }
    public string? AssetRoot { get; set; }
    public int? SelectedId { get; set; }
    public string Tool { get; set; } = "Move";
    public bool ShowGrid { get; set; } = true;
    public bool Guides { get; set; } = true;
    public int SnapStep { get; set; } = 8;
    public Rect Room
    {
        get
        {
            var size=Pair(Document?.Root["sceneSize"]);
            var w=size[0]>0?size[0]:960;
            var h=size[1]>0?size[1]:540;
            return new Rect(-w/2,-h/2,w,h);
        }
    }
    public Rect CameraBounds
    {
        get
        {
            var camera=Document?.Root["camera"] as JsonObject;
            var view=camera?["viewport"] as JsonArray;
            var position=Pair(camera?["position"]);
            var z=Math.Max(.001,Num(camera?["zoom"],1));
            var w=(view is { Count:4 }?Math.Max(1,Num(view[2])):960)/z;
            var h=(view is { Count:4 }?Math.Max(1,Num(view[3])):540)/z;
            return new Rect(position[0]-w/2,position[1]-h/2,w,h);
        }
    }
    public bool Snap { get; set; } = true;
    internal Action<DrawingContext>? DrawStroke;
    internal string ActiveLayer { get; set; } = "All";
    public string Overlay { get; set; } = "Normal";
    public event Action<int?>? SelectionChanged;
    public event Action? Changed;
    public event Action<string>? ViewChanged;
    public SceneViewport() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (autoFrame && Document is not null && ActualWidth > 100 && ActualHeight > 100) Frame();
        else { InvalidateVisual(); Report(); }
    }

    private double Scale => Math.Max(.05, Math.Min((ActualWidth - 44) / 960, (ActualHeight - 80) / 520)) * zoom;
    private Point Center => new(ActualWidth / 2 + pan.X - centerWorld.X * Scale,
        ActualHeight / 2 + 12 + pan.Y - centerWorld.Y * Scale);
    internal Point ToWorld(Point p) => new((p.X - Center.X) / Scale, (p.Y - Center.Y) / Scale);
    public void Frame(bool selection = false)
    {
        autoFrame = !selection;
        pan = new(); zoom = 1; centerWorld = new();
        if (Document is not null)
        {
            var bounds = selection ? Rect.Empty : Room;
            if(!selection && Guides) bounds.Union(CameraBounds);
            foreach (var obj in Document.Objects.OfType<JsonObject>())
            {
                if (selection && obj["id"]?.GetValue<int>() != SelectedId) continue;
                var size = SizeOf(obj);
                var matrix = World(obj);
                var rect = new Rect(0, 0, Math.Max(1, size[0]), Math.Max(1, size[1]));
                rect.Transform(matrix);
                bounds.Union(rect);
            }
            if (!bounds.IsEmpty)
            {
                centerWorld = new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                if (ActualWidth > 100 && ActualHeight > 100)
                {
                    var fit = Math.Min((ActualWidth - 60) / Math.Max(1, bounds.Width), (ActualHeight - 80) / Math.Max(1, bounds.Height));
                    zoom = Math.Clamp(fit / Scale, .00001, 8);
                }
            }
        }
        InvalidateVisual(); Report();
    }
    public void Preset(string preset)
    {
        Frame();
        autoFrame = preset == "Normal";
        zoom *= preset switch { "Close" => 2, "Overview" => .75, _ => 1 };
        InvalidateVisual(); Report();
    }
    private void Report() => ViewChanged?.Invoke($"2D  ·  {Scale * 100:F0}%  ·  {Tool}");

    private static Brush BrushFor(string color)
    {
        if (!BrushesByColor.TryGetValue(color, out var brush))
        {
            brush = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            BrushesByColor[color] = brush;
        }
        return brush;
    }
    private static Pen PenFor(string color, double width = 1)
    {
        var pen = new Pen(BrushFor(color), width);
        pen.Freeze();
        return pen;
    }
    public static double Num(JsonNode? n, double fallback = 0) => n is null ? fallback :
        double.TryParse(n.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;
    public static double[] Pair(JsonNode? n, double fallback = 0) =>
        n is JsonArray a && a.Count >= 2 ? [Num(a[0], fallback), Num(a[1], fallback)] : [fallback, fallback];
    private static JsonObject? State(JsonObject obj) => obj["state"] as JsonObject;
    private static double[] SizeOf(JsonObject obj) => Pair(State(obj)?["size"], 32);
    private Matrix Local(JsonObject obj)
    {
        var pos = Pair(obj["position"]);
        var scale = Pair(obj["scale"], 1);
        var id = obj["id"]!.GetValue<int>();
        var active = dragging && dragId == id;
        var factor = active && Tool == "Scale" ? Math.Max(.1, 1 + delta.X / 100) : 1;
        var matrix = Matrix.Identity;
        matrix.Scale(scale[0] * factor, scale[1] * factor);
        matrix.Rotate(Num(obj["rotation"]) + (active && Tool == "Rotate" ? Math.Round(delta.X / 4) * 5 : 0));
        var move = active && Tool == "Move" ? LocalDelta(obj, delta) : new Vector();
        matrix.Translate(pos[0] + move.X, pos[1] + move.Y);
        return matrix;
    }
    private Vector LocalDelta(JsonObject obj, Vector movement)
    {
        if (obj["parent"] is { } p && Document?.Find(p.GetValue<int>()) is { } parent)
        {
            var matrix = World(parent);
            if (matrix.HasInverse) { matrix.Invert(); return matrix.Transform(movement); }
        }
        return movement;
    }
    private Matrix World(JsonObject obj, int depth = 0)
    {
        var matrix = Local(obj);
        if (depth < 100 && obj["parent"] is { } p && Document?.Find(p.GetValue<int>()) is { } parent)
            matrix.Append(World(parent, depth + 1));
        return matrix;
    }
    private DrawingGroup Artwork(JsonObject obj)
    {
        var size = SizeOf(obj);
        var state = State(obj);
        var kind = state?["kind"]?.GetValue<string>() ?? "shape";
        var seed = state?["seed"]?.GetValue<int>() ?? 1;
        var texture = state?["texture"]?.ToString();
        if (!string.IsNullOrWhiteSpace(texture) && AssetRoot is not null)
        {
            try
            {
                var full = Path.GetFullPath(Path.Combine(AssetRoot, texture));
                var relative = Path.GetRelativePath(AssetRoot, full);
                if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && File.Exists(full))
                {
                    var imageKey = state?["source"]?.ToString() + "/" + full + "/" + File.GetLastWriteTimeUtc(full).Ticks + "/" + size[0] + "/" + size[1];
                    if (art.TryGetValue(imageKey, out var imageCached)) return imageCached;
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit(); bitmap.CreateOptions=BitmapCreateOptions.IgnoreImageCache; bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.UriSource = new Uri(full); bitmap.EndInit(); bitmap.Freeze();
                    BitmapSource src=bitmap;
                    if(state?["source"] is JsonArray offset)
                        src=new CroppedBitmap(bitmap,new Int32Rect((int)Num(offset[0]),(int)Num(offset[1]),(int)size[0],(int)size[1]));
                    var imageGroup = new DrawingGroup();
                    using (var context = imageGroup.Open()) context.DrawImage(src, new(0, 0, size[0], size[1]));
                    imageGroup.Freeze(); art[imageKey] = imageGroup; return imageGroup;
                }
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException) { }
        }
        var key = $"{kind}/{size[0]}/{size[1]}/{seed}";
        if (art.TryGetValue(key, out var cached)) return cached;
        var group = new DrawingGroup();
        using (var dc = group.Open())
            foreach (var r in PixelArt.Build(kind, Math.Clamp(size[0], 1, 2000), Math.Clamp(size[1], 1, 2000), seed))
                if (r.Width > 0 && r.Height > 0) dc.DrawRectangle(BrushFor(r.Color), null, new(r.X, r.Y, r.Width, r.Height));
        group.Freeze();
        art[key] = group;
        return group;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(BrushFor("#191D24"), null, new(0, 0, ActualWidth, ActualHeight));
        var step = Math.Max(12, 32 * Scale);
        if (ShowGrid)
        {
            var pen = PenFor("#242B34");
            for (double x = ((Center.X % step) + step) % step; x < ActualWidth; x += step)
                dc.DrawLine(pen, new(x, 0), new(x, ActualHeight));
            for (double y = ((Center.Y % step) + step) % step; y < ActualHeight; y += step)
                dc.DrawLine(pen, new(0, y), new(ActualWidth, y));
        }
        if (Document is null) return;
        dc.PushClip(new RectangleGeometry(new(0, 0, ActualWidth, ActualHeight)));
        dc.PushTransform(new MatrixTransform(new Matrix(Scale, 0, 0, Scale, Center.X, Center.Y)));
        if(Document.Root["camera"] is JsonObject camera && camera["clearColor"] is JsonArray { Count:4 } c)
            dc.DrawRectangle(BrushFor($"#{(int)Num(c[0]):X2}{(int)Num(c[1]):X2}{(int)Num(c[2]):X2}"),null,CameraBounds);
        foreach (var obj in Document.Objects.OfType<JsonObject>().OrderBy(o => o["renderLayer"]?.GetValue<int>() ?? 0)
                     .ThenBy(o => o["drawOrder"]?.GetValue<int>() ?? 0))
        {
            if (obj["enabled"]?.GetValue<bool>() == false) continue;
            dc.PushTransform(new MatrixTransform(World(obj)));
            if (Overlay == "Overdraw")
            {
                var s = SizeOf(obj);
                dc.DrawRectangle(BrushFor("#B5D06A42"), PenFor("#EFAD70", 1 / Scale), new(0, 0, s[0], s[1]));
            }
            else dc.DrawDrawing(Artwork(obj));
            if (Overlay is "Collision" or "Navigation" or "Frustums")
            {
                var s = SizeOf(obj);
                var color = Overlay == "Collision" ? "#F29168" : Overlay == "Navigation" ? "#79C5AC" : "#8CAEEB";
                dc.DrawRectangle(null, PenFor(color, 2 / Scale), new(0, 0, s[0], s[1]));
            }
            if (SelectedId == obj["id"]!.GetValue<int>())
            {
                var size = SizeOf(obj);
                dc.DrawRectangle(null, PenFor("#FFAA73", 1.5 / Scale), new(0, 0, size[0], size[1]));
                foreach (var p in new[] { new Point(0, 0), new Point(size[0], 0), new Point(0, size[1]), new Point(size[0], size[1]) })
                    dc.DrawRectangle(BrushFor("#FFD3A7"), null, new(p.X - 2 / Scale, p.Y - 2 / Scale, 4 / Scale, 4 / Scale));
            }
            dc.Pop();
        }
        if(Guides)
        {
            dc.DrawRectangle(null,PenFor("#D6A36B",1.3/Scale),Room);
            var border=new Pen(BrushFor("#89C9FF"),1.4/Scale) { DashStyle=DashStyles.Dash };
            dc.DrawRectangle(null,border,CameraBounds);
        }
        DrawStroke?.Invoke(dc);
        dc.Pop(); dc.Pop();
        if (SelectedId is { } id && Document.Find(id) is { } selected)
        {
            var origin = World(selected).Transform(new Point(0, 0));
            var p = new Point(Center.X + origin.X * Scale, Center.Y + origin.Y * Scale);
            dc.DrawLine(PenFor("#F47961", 2), p, new(p.X + 33, p.Y));
            dc.DrawLine(PenFor("#79C59A", 2), p, new(p.X, p.Y + 33));
            dc.DrawEllipse(BrushFor("#F7C078"), null, p, 4, 4);
        }
        if (Overlay == "Lighting")
            dc.DrawRectangle(BrushFor("#38252848"), null, new(0, 0, ActualWidth, ActualHeight));
        if (Overlay == "Input") Label(dc, $"Pointer {Mouse.GetPosition(this).X:F0}, {Mouse.GetPosition(this).Y:F0}  ·  {Tool}", 12, ActualHeight - 28);
    }
    private static void Label(DrawingContext dc, string text, double x, double y)
    {
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 12, BrushFor("#D6DCE5"), 1);
        dc.DrawText(formatted, new(x, y));
    }
    private int? Hit(Point point)
    {
        if (Document is null) return null;
        var world = ToWorld(point);
        foreach (var obj in Document.Objects.OfType<JsonObject>().Where(o => o["enabled"]?.GetValue<bool>() != false)
                     .OrderByDescending(o => o["renderLayer"]?.GetValue<int>() ?? 0)
                     .ThenByDescending(o => o["drawOrder"]?.GetValue<int>() ?? 0))
        {
            if (ActiveLayer!="All" && SceneDocument.LayerOf(obj)!=ActiveLayer) continue;
            var matrix = World(obj);
            if (!matrix.HasInverse) continue;
            matrix.Invert();
            var p = matrix.Transform(world);
            var s = SizeOf(obj);
            if (p.X >= 0 && p.Y >= 0 && p.X <= s[0] && p.Y <= s[1]) return obj["id"]!.GetValue<int>();
        }
        return null;
    }
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        autoFrame = false;
        var p = e.GetPosition(this);
        var world = ToWorld(p);
        zoom = Math.Clamp(zoom * (e.Delta > 0 ? 1.15 : 1 / 1.15), .00001, 8);
        pan = new(p.X - ActualWidth / 2 - (world.X - centerWorld.X) * Scale,
            p.Y - ActualHeight / 2 - 12 - (world.Y - centerWorld.Y) * Scale);
        InvalidateVisual(); Report(); e.Handled = true;
    }
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if(e.Handled) return;
        Focus();
        last = start = e.GetPosition(this);
        if (e.ChangedButton is WpfMouseButton.Middle or WpfMouseButton.Right)
        {
            autoFrame = false; panning = true; CaptureMouse(); return;
        }
        if (e.ChangedButton != WpfMouseButton.Left) return;
        SelectedId = Hit(start);
        SelectionChanged?.Invoke(SelectedId);
        if (Tool != "Select" && SelectedId is { } id && Document?.Find(id) is { } obj)
        {
            dragId = id; original = Pair(obj["position"]); dragging = true; delta = new(); CaptureMouse();
        }
        InvalidateVisual();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (panning) { var d = p - last; pan.Offset(d.X, d.Y); last = p; InvalidateVisual(); }
        if (dragging) { delta = (p - start) / Scale; InvalidateVisual(); }
        if (Overlay == "Input") InvalidateVisual();
    }
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (panning) { panning = false; ReleaseMouseCapture(); }
        if (dragging)
        {
            var change = delta;
            var id = dragId;
            dragging = false; dragId = null; ReleaseMouseCapture();
            if (id is { } selected && Document is not null && change.Length > .5)
            {
                double SnapValue(double v) => Snap ? Math.Round(v / SnapStep) * SnapStep : v;
                if (Tool == "Move" && Document.Find(selected) is { } moved)
                {
                    var local = LocalDelta(moved, change);
                    Document.Set(selected, "position", new JsonArray(SnapValue(original[0] + local.X), SnapValue(original[1] + local.Y)));
                }
                else if (Tool == "Rotate" && Document.Find(selected) is { } o)
                    Document.Set(selected, "rotation", JsonValue.Create(Num(o["rotation"]) + Math.Round(change.X / 4) * 5));
                else if (Tool == "Scale" && Document.Find(selected) is { } scaled)
                {
                    var s = Pair(scaled["scale"], 1);
                    var factor = Math.Max(.1, 1 + change.X / 100);
                    Document.Set(selected, "scale", new JsonArray(s[0] * factor, s[1] * factor));
                }
                Changed?.Invoke();
            }
            delta = new(); InvalidateVisual();
        }
    }
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        panning = dragging = false; dragId = null; delta = new(); InvalidateVisual();
    }
}
