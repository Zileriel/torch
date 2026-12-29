global using PixelRect = Torch.Editor.Core.PixelRect;
using SkiaSharp;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Studio;

abstract class Surface : Control
{
    WriteableBitmap? buffer;
    public override void Render(DrawingContext dc)
    {
        var size = new Avalonia.PixelSize((int)Bounds.Width, (int)Bounds.Height);
        if (size.Width < 1 || size.Height < 1) return;
        if (buffer?.PixelSize != size) { buffer?.Dispose(); buffer = new(size, new(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul); }
        using (var frame = buffer.Lock())
        using (var surface = SKSurface.Create(new SKImageInfo(frame.Size.Width, frame.Size.Height, SKColorType.Bgra8888, SKAlphaType.Premul), frame.Address, frame.RowBytes))
        {
            surface.Canvas.Clear(SKColor.Parse("#0E0E19")); Draw(surface.Canvas); surface.Canvas.Flush();
        }
        dc.DrawImage(buffer, new Rect(Bounds.Size));
    }
    protected abstract void Draw(SKCanvas c);
    protected static SKPaint Paint(string color, float stroke = 0) => new() { Color = SKColor.Parse(color), Style = stroke > 0 ? SKPaintStyle.Stroke : SKPaintStyle.Fill, StrokeWidth = stroke, FilterQuality = SKFilterQuality.None };
}

sealed class Stage : Surface
{
    public SceneDocument Doc = SceneDocument.Create();
    public string Root = "", Layer = "All";
    string mode = "Select";
    public Action<string>? ModeChanged;
    public string Mode { get => mode; set { mode = value; ModeChanged?.Invoke(value); } }
    public State Vm = new();
    public Action Changed = () => { }, Selection = () => { };
    public Action<Point>? Brush;
    public bool GridVisible = true, Guides = true;
    public int Widget = -1;
    public HashSet<string> Hidden = [];
    public readonly Dictionary<string, SKBitmap> Images = new();
    public void ClearCache() { foreach (var i in Images.Values) i.Dispose(); Images.Clear(); InvalidateVisual(); }
    public SKBitmap? ImageAt(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        if (Images.TryGetValue(file, out var cached)) return cached;
        var full = Path.GetFullPath(Path.Combine(Root, file)); var relative = Path.GetRelativePath(Root, full);
        if (relative.StartsWith("..") || Path.IsPathRooted(relative) || !File.Exists(full)) return null;
        var bitmap = SKBitmap.Decode(full); if (bitmap != null) Images[file] = bitmap; return bitmap;
    }
    Point pan, press, anchor, original, preview;
    bool panning, dragging, painting;
    double zoom = 1;
    public double WidthWorld => N((Doc.Root["sceneSize"] as JsonArray)?[0], 960);
    public double HeightWorld => N((Doc.Root["sceneSize"] as JsonArray)?[1], 540);
    public double Scale => Math.Max(.00001, Math.Min((Bounds.Width - 86) / WidthWorld, (Bounds.Height - 50) / HeightWorld) * zoom);
    Point Center => new(Bounds.Width / 2 + pan.X + 14, Bounds.Height / 2 + pan.Y);
    public Point World(Point p) => new((p.X - Center.X) / Scale, (p.Y - Center.Y) / Scale);
    public Point Snapped(Point p) => new(Editing.Snap(p.X, Vm.Interval, Vm.Snap), Editing.Snap(p.Y, Vm.Interval, Vm.Snap));
    public void Frame() { zoom = 1; pan = new(); InvalidateVisual(); }
    public void Zoom(double factor, Point cursor)
    {
        var before = World(cursor); zoom = Math.Clamp(zoom * factor, .04, 48);
        pan += cursor - (Center + before * Scale); InvalidateVisual();
    }
    public IEnumerable<JsonObject> Objects => Doc.Objects.OfType<JsonObject>().Where(o => o["enabled"]?.GetValue<bool>() != false && !Hidden.Contains(Editing.Layer(o))).OrderBy(o => N(o["renderLayer"])).ThenBy(o => N(o["drawOrder"]));
    public Point Pair(JsonNode? n, double d = 0) => n is JsonArray a && a.Count >= 2 ? new(N(a[0], d), N(a[1], d)) : new(d, d);
    Point Pos(JsonObject o) => dragging && Widget < 0 && N(o["id"]) == Vm.Selected ? preview : Pair(o["position"]);
    Point SizeOf(JsonObject o) => Pair((o["state"] as JsonObject)?["size"], 32);
    JsonObject? ParentOf(JsonObject o) => o["parent"] is { } p ? Doc.Find((int)N(p)) : null;
    Point Local(JsonObject o, Point p)
    {
        if (ParentOf(o) is { } parent) p = Local(parent, p);
        var a = -N(o["rotation"]) * Math.PI / 180; var v = p - Pos(o); var scale = Pair(o["scale"], 1);
        return new((v.X * Math.Cos(a) - v.Y * Math.Sin(a)) / scale.X, (v.Y * Math.Cos(a) + v.X * Math.Sin(a)) / scale.Y);
    }
    void TransformObject(SKCanvas c, JsonObject o)
    {
        if (ParentOf(o) is { } parent) TransformObject(c, parent);
        var pos = Pos(o); var scale = Pair(o["scale"], 1); c.Translate((float)pos.X, (float)pos.Y); c.RotateDegrees((float)N(o["rotation"])); c.Scale((float)scale.X, (float)scale.Y);
    }
    public Point Resolution => Doc.Root["camera"]?["viewport"] is JsonArray a ? new(N(a[2]), N(a[3])) : new(960, 540);
    double CameraZoom => Math.Max(.001, N(Doc.Root["camera"]?["zoom"], 1));
    Point CameraTop => Pair(Doc.Root["camera"]?["position"]) - Resolution / (2 * CameraZoom);
    public Point ScreenUI(Point p) => (p - CameraTop) * CameraZoom;
    public JsonArray Widgets => Doc.Root["ui"] as JsonArray ?? new();
    public Point WidgetPos(JsonNode w) => new(N(w["x"]), N(w["y"]));
    protected override void Draw(SKCanvas c)
    {
        float s = (float)Scale; c.Translate((float)Center.X, (float)Center.Y); c.Scale(s);
        float w = (float)WidthWorld, h = (float)HeightWorld;
        using var field = Paint("#222337"); c.DrawRect(-w / 2, -h / 2, w, h, field);
        using var outline = Paint("#B69BFF", 1.5f / s);
        using var ink = Paint("#FFFFFF");
        foreach (var o in Objects)
        {
            c.Save(); TransformObject(c, o);
            var state = o["state"] as JsonObject; var size = SizeOf(o);
            var box = new SKRect(0, 0, (float)size.X, (float)size.Y);
            if (ImageAt(S(state?["texture"])) is { } img)
            {
                if (state?["source"] is JsonArray src) c.DrawBitmap(img, SKRect.Create((float)N(src[0]), (float)N(src[1]), box.Width, box.Height), box, ink);
                else c.DrawBitmap(img, box, ink);
            }
            else
            {
                foreach (var r in PixelArt.Build(S(state?["kind"], "shape"), Math.Clamp(size.X, 1, 2000), Math.Clamp(size.Y, 1, 2000), (int)N(state?["seed"], 1)))
                { field.Color = SKColor.Parse(r.Color); c.DrawRect((float)r.X, (float)r.Y, (float)r.Width, (float)r.Height, field); }
            }
            if (N(o["id"]) == Vm.Selected)
            {
                c.DrawRect(box, outline);
                foreach (float x in new[] { 0, box.Width }) foreach (float y in new[] { 0, box.Height }) c.DrawRect(x - 3 / s, y - 3 / s, 6 / s, 6 / s, ink);
            }
            c.Restore();
        }
        if (GridVisible)
        {
            using var grid = Paint("#224D4979", 1 / s);
            double interval = Vm.Interval; while (interval * s < 12) interval *= 2;
            var a = World(new Point()); var b = World(new Point(Bounds.Width, Bounds.Height));
            for (double x = Math.Floor(a.X / interval) * interval; x < b.X; x += interval) c.DrawLine((float)x, (float)a.Y, (float)x, (float)b.Y, grid);
            for (double y = Math.Floor(a.Y / interval) * interval; y < b.Y; y += interval) c.DrawLine((float)a.X, (float)y, (float)b.X, (float)y, grid);
        }
        if (Guides) c.DrawRect(-w / 2, -h / 2, w, h, outline);
        c.Translate((float)CameraTop.X, (float)CameraTop.Y); c.Scale((float)(1 / CameraZoom));
        if (Guides) { outline.Color = SKColor.Parse("#B8E6FF"); c.DrawRect(0, 0, (float)Resolution.X, (float)Resolution.Y, outline); }
        if (!Hidden.Contains("UI")) for (int i = 0; i < Widgets.Count; i++)
        {
            var item = Widgets[i]!; var p = dragging && Widget == i ? preview : WidgetPos(item);
            var box = SKRect.Create((float)p.X, (float)p.Y, (float)N(item["width"]), (float)N(item["height"]));
            field.Color = SKColor.Parse(S(item["type"]) == "Button" ? "#654AA8" : "#BC222239");
            if (S(item["type"]) != "Label") c.DrawRoundRect(box, 5, 5, field);
            ink.TextSize = 16; ink.IsAntialias = true; c.DrawText(S(item["text"]), box.Left + 8, box.MidY + 5, ink);
            if (Widget == i) c.DrawRect(box, outline);
        }
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e) { Zoom(e.Delta.Y > 0 ? 1.15 : 1 / 1.15, e.GetPosition(this)); e.Handled = true; }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Focus(); press = e.GetPosition(this); anchor = pan; e.Pointer.Capture(this);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || Mode == "Pan") { panning = true; return; }
        var p = World(press);
        if ((Mode == "Paint" || Mode == "Erase tiles") && Brush != null) { painting = true; Run(() => Brush(p)); return; }
        Vm.Selected = null; Vm.Resource = null; Widget = -1;
        if (Layer is "All" or "UI" && !Hidden.Contains("UI"))
            for (int i = Widgets.Count - 1; i >= 0; i--)
            {
                var item = Widgets[i]!; var pos = WidgetPos(item);
                if (!new Rect(pos, new Size(N(item["width"]), N(item["height"]))).Contains(ScreenUI(p))) continue;
                Widget = i; original = pos; break;
            }
        if (Widget < 0) foreach (var o in Objects.Reverse())
        {
            if (Layer != "All" && Editing.Layer(o) != Layer || Layer == "All" && Editing.Layer(o) == "Background") continue;
            var pt = Local(o, p); var size = SizeOf(o);
            if (pt.X < 0 || pt.Y < 0 || pt.X > size.X || pt.Y > size.Y) continue;
            Vm.Selected = (int)N(o["id"]); original = Pair(o["position"]); break;
        }
        preview = original; dragging = Widget >= 0 || Vm.Selected != null; Selection(); InvalidateVisual();
    }
    void Move(Point at)
    {
        var a = World(press); var b = World(at);
        if (Widget >= 0) { a = ScreenUI(a); b = ScreenUI(b); }
        else if (Vm.Selected is int id && Doc.Find(id) is { } obj && ParentOf(obj) is { } parent) { a = Local(parent, a); b = Local(parent, b); }
        preview = Snapped(original + (b - a)); Vm.Status = $"X {preview.X:0.##}    Y {preview.Y:0.##}    •    {(Vm.Snap ? Vm.Interval + " px snap" : "Free")}";
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var at = e.GetPosition(this); if (panning) pan = anchor + (at - press);
        else if (painting) Run(() => Brush?.Invoke(World(at)));
        else if (dragging) Move(at); else return;
        InvalidateVisual();
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        var at = e.GetPosition(this);
        if (dragging && ((Vector)(at - press)).Length > 1)
        {
            Move(at);
            if (Widget >= 0) Doc.Edit(_ => { Widgets[Widget]!["x"] = preview.X; Widgets[Widget]!["y"] = preview.Y; });
            else if (Vm.Selected is int id) Doc.Set(id, "position", new JsonArray(preview.X, preview.Y));
            Changed();
        }
        panning = painting = dragging = false; e.Pointer.Capture(null); InvalidateVisual();
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { panning = painting = dragging = false; InvalidateVisual(); }
}
