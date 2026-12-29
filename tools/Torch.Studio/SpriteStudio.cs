using SkiaSharp;
namespace Studio;

sealed class SpriteStudio : UserControl
{
    sealed class Layer(string name, SKBitmap image)
    {
        public string Name = name;
        public SKBitmap Pixels = image;
        public bool Visible = true;
        public bool Locked;
    }
    sealed class Frame { public List<Layer> Layers = []; }
    readonly List<Frame> frames = [];
    readonly StackPanel strip = V(), layers = V();
    readonly WrapPanel tools = new(), palette = new();
    readonly TextBox hex = new() { Text = "#E95B61", Width = 98 };
    readonly TextBlock counter = T(""), zoomText = T("", 12, Muted);
    readonly string file;
    string SourceFile => Path.Combine(Path.GetDirectoryName(file)!, ".torch-editor", Path.GetFileName(file) + ".frames.json");
    readonly CanvasView view;
    readonly DispatcherTimer timer = new();
    readonly int w, h;
    int index, layerIndex, fps = 12;
    string origin = "Center", tool = "pen";
    bool loop = true;
    Frame Current => frames[index];
    Layer Active => Current.Layers[layerIndex];
    public bool Dirty { get; private set; }
    readonly Stack<(Layer Layer, SKBitmap Image)> undo = new(), redo = new();
    public static Image Thumbnail(SKBitmap image, int size)
    {
        using var data = image.Encode(SKEncodedImageFormat.Png, 100); using var stream = data.AsStream();
        var result = new Image { Source = new Bitmap(stream), Width = size, Height = size, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapInterpolationMode(result, Avalonia.Media.Imaging.BitmapInterpolationMode.None); return result;
    }
    SKBitmap Empty() { var bmp = new SKBitmap(w, h); bmp.Erase(SKColors.Transparent); return bmp; }
    void Composite(SKCanvas c, Frame frame)
    {
        foreach (var layer in frame.Layers.AsEnumerable().Reverse()) if (layer.Visible) c.DrawBitmap(layer.Pixels, 0, 0);
    }
    SKBitmap Flatten(Frame frame)
    {
        var image = Empty(); using var c = new SKCanvas(image); Composite(c, frame); return image;
    }
    public SpriteStudio(string path)
    {
        file = path; var source = SKBitmap.Decode(path) ?? throw new InvalidDataException("Invalid sprite image.");
        w = source.Width; h = source.Height;
        if (File.Exists(SourceFile) && Read(SourceFile) is { } data && S(data["hash"]) == Digest())
        {
            fps = (int)N(data["fps"], 12); origin = S(data["origin"], "Center"); loop = data["loop"]?.GetValue<bool>() ?? true;
            foreach (var f in data["frames"]!.AsArray())
            {
                var frame = new Frame(); frames.Add(frame);
                foreach (var item in f!.AsArray()) frame.Layers.Add(new Layer(S(item!["name"]), SKBitmap.Decode(Convert.FromBase64String(S(item["png"])))) { Visible = item["visible"]!.GetValue<bool>(), Locked = item["locked"]!.GetValue<bool>() });
            }
            source.Dispose();
        }
        else frames.Add(new Frame { Layers = [new Layer("Layer 1", source)] });
        view = new(this);
        Unloaded += (_, _) => timer.Stop();
        timer.Tick += (_, _) => { if (index == frames.Count - 1 && !loop) { timer.Stop(); return; } Select((index + 1) % frames.Count); };
        var playback = Icon("run", "Play or pause", () => { if (timer.IsEnabled) timer.Stop(); else { timer.Interval = TimeSpan.FromSeconds(1.0 / fps); timer.Start(); } });
        foreach (var (id, name) in new[] { ("pen", "Pencil"), ("erase", "Eraser"), ("search", "Sample color"), ("fill", "Flood fill"), ("line", "Line"), ("stop", "Rectangle"), ("circle", "Ellipse"), ("move", "Move layer"), ("hand", "Pan") })
        {
            var b = Icon(id, name, () => { tool = id; foreach (var btn in tools.Children.OfType<Button>()) btn.Classes.Set("active", Equals(btn.Tag, tool)); });
            b.Tag = id; b.Margin = new(3); b.Classes.Set("active", tool == id); tools.Children.Add(b);
        }
        foreach (var shade in new[] { "#151223", "#382A48", "#6E425F", "#986776", "#F6B396", "#FFE2BB", "#FFF6DF", "#93283B", "#E94B57", "#F69745", "#FFD764", "#66C578", "#508CBC", "#7A63A4", "#202840", "#46536C", "#8093AF", "#C8C5DC" })
        {
            var b = Btn("", () => hex.Text = shade); b.Background = B(shade); b.Width = 25; b.Height = 25; b.MinHeight = 25; b.Margin = new(2); palette.Children.Add(b);
        }
        var side = V(Head("Tools"), tools, Head("Palette"), palette, Box(H(T("Color", 12, Muted), hex), Ui.Panel, 6), Head("Layers", Icon("plus", "Add layer", () => { Current.Layers.Insert(0, new Layer("Layer " + (Current.Layers.Count + 1), Empty())); layerIndex = 0; Modified(); })), layers);
        var timeline = Rows("39,*", H(playback, Icon("plus", "Add blank frame", () => { frames.Add(new Frame { Layers = [new Layer("Layer 1", Empty())] }); Select(frames.Count - 1); Modified(); }), Icon("duplicate", "Duplicate frame", () => { frames.Insert(index + 1, new Frame { Layers = Current.Layers.Select(l => new Layer(l.Name, l.Pixels.Copy()) { Visible = l.Visible, Locked = l.Locked }).ToList() }); Select(index + 1); Modified(); })), Scroll(strip));
        var bar = H(Icon("undo", "Undo brush stroke", () => Restore(undo, redo)), Icon("redo", "Redo brush stroke", () => Restore(redo, undo)), Icon("minus", "Zoom out", () => view.Zoom(.8)), Icon("plus", "Zoom in", () => view.Zoom(1.25)), Icon("frame", "Fit sprite", view.Fit), zoomText);
        var bottom = H(Icon("undo", "Previous frame", () => Select((index + frames.Count - 1) % frames.Count)), counter, Icon("redo", "Next frame", () => Select((index + 1) % frames.Count)), Icon("delete", "Delete frame", () => { if (frames.Count > 1) { frames.RemoveAt(index); Select(0); Modified(); } }));
        Content = Cols("117,*,205", Box(timeline, Ui.Panel, 5), Rows("38,*,38", Box(bar, Bar, 4), view, Box(bottom, Bar, 4)), Scroll(Box(side, Ui.Panel, 5)));
        Rebuild();
    }
    readonly TextBlock frameCount = T("");
    public Control Settings()
    {
        if (frameCount.Parent is Grid grid) grid.Children.Remove(frameCount);
        return V(Field("Size", T($"{w} × {h} px")), Field("Origin", Choice(["Center", "Top left", "Bottom center"], origin, s => { origin = s; Dirty = true; })), Field("Frames", frameCount), Number("FPS", fps, n => { fps = (int)n; timer.Interval = TimeSpan.FromSeconds(1.0 / fps); Dirty = true; }, 1, 120), Field("Playback", Choice(["Loop", "Once"], loop ? "Loop" : "Once", s => { loop = s == "Loop"; Dirty = true; })));
    }
    void Select(int n) { index = n; layerIndex = 0; Rebuild(); }
    void Modified() { Dirty = true; Rebuild(); }
    void Rebuild()
    {
        frameCount.Text = frames.Count.ToString(); counter.Text = $"{index + 1} / {frames.Count}"; strip.Children.Clear(); layers.Children.Clear();
        for (int i = 0; i < frames.Count; i++)
        {
            int n = i; using var flat = Flatten(frames[i]); var frame = Box(H(T(n.ToString(), 11, Muted), Thumbnail(flat, 67)), n == index ? "#40365E" : "#1E1E30", 5);
            frame.CornerRadius = new(6); frame.BorderBrush = B(n == index ? Accent : Line); frame.BorderThickness = new(1);
            frame.Tapped += (_, _) => Select(n); Source(frame, "frame:" + n); Target(frame, x => x.StartsWith("frame:"), (x, p) => { var f = frames[int.Parse(x[6..])]; Editing.MoveBefore(frames, f, frames[n], p.Y > frame.Bounds.Height / 2); index = frames.IndexOf(f); Modified(); });
            strip.Children.Add(frame);
        }
        for (int i = 0; i < Current.Layers.Count; i++)
        {
            int n = i; var item = Current.Layers[i];
            var eye = Icon("eye", "Visibility", () => { item.Visible = !item.Visible; Modified(); }); eye.Opacity = item.Visible ? 1 : .4;
            var row = Box(Cols("32,28,*,30,30", eye, Thumbnail(item.Pixels, 24), T(item.Name, 12), Icon("stop", "Lock pixels", () => { item.Locked = !item.Locked; Modified(); }, item.Locked), Icon("delete", "Remove layer", () => { if (Current.Layers.Count > 1) { Current.Layers.Remove(item); layerIndex = 0; Modified(); } })), n == layerIndex ? "#40365E" : "#202033", 2);
            row.Tapped += (_, _) => { layerIndex = n; Rebuild(); }; Source(row, "plane:" + n);
            Target(row, x => x.StartsWith("plane:"), (x, p) => { var l = Current.Layers[int.Parse(x[6..])]; Editing.MoveBefore(Current.Layers, l, item, p.Y > row.Bounds.Height / 2); layerIndex = Current.Layers.IndexOf(l); Modified(); }); layers.Children.Add(row);
        }
        view.InvalidateVisual();
    }
    public void History(bool forward) { if (forward) Restore(redo, undo); else Restore(undo, redo); }
    void Restore(Stack<(Layer Layer, SKBitmap Image)> from, Stack<(Layer Layer, SKBitmap Image)> to)
    {
        if (!from.TryPop(out var entry)) return;
        to.Push((entry.Layer, entry.Layer.Pixels)); entry.Layer.Pixels = entry.Image; Modified();
    }
    string Digest() => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)));
    public void Save()
    {
        var data = new JsonArray();
        foreach (var frame in frames)
        {
            var list = new JsonArray(); data.Add(list);
            foreach (var l in frame.Layers) { using var png = l.Pixels.Encode(SKEncodedImageFormat.Png, 100); list.Add(new JsonObject { ["name"] = l.Name, ["visible"] = l.Visible, ["locked"] = l.Locked, ["png"] = Convert.ToBase64String(png.ToArray()) }); }
        }
        using var image = Flatten(frames[0]);
        using var encoded = image.Encode(file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg, 98);
        if (file.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)) throw new IOException("Convert BMP to PNG before editing.");
        var temp = file + "." + Guid.NewGuid() + ".tmp";
        File.WriteAllBytes(temp, encoded.ToArray()); File.Move(temp, file, true);
        Write(SourceFile, new JsonObject { ["hash"] = Digest(), ["origin"] = origin, ["fps"] = fps, ["loop"] = loop, ["frames"] = data }); Dirty = false;
    }
    public void Close() { timer.Stop(); foreach (var f in frames) foreach (var layer in f.Layers) layer.Pixels.Dispose(); foreach (var entry in undo.Concat(redo)) entry.Image.Dispose(); }
    sealed class CanvasView(SpriteStudio owner) : Surface
    {
        double zoom = 1; Point pan, origin, start, previous; bool drawing, panning;
        double Scale => Math.Max(.01, Math.Min((Bounds.Width - 28) / owner.w, (Bounds.Height - 28) / owner.h) * zoom);
        Point Offset => new((Bounds.Width - owner.w * Scale) / 2 + pan.X, (Bounds.Height - owner.h * Scale) / 2 + pan.Y);
        Point Pixel(Point p) { var v = (p - Offset) / Scale; return new(Math.Floor(v.X), Math.Floor(v.Y)); }
        public void Zoom(double factor) { zoom = Math.Clamp(zoom * factor, .1, 64); InvalidateVisual(); }
        public void Fit() { zoom = 1; pan = new(); InvalidateVisual(); }
        protected override void Draw(SKCanvas c)
        {
            var o = Offset; float scale = (float)Scale;
            c.Translate((float)o.X, (float)o.Y); c.ClipRect(SKRect.Create(owner.w * scale, owner.h * scale));
            c.Clear(SKColor.Parse("#2B2B40")); using var check = Paint("#404056");
            for (int y = Math.Max(0, (int)(-o.Y / 12)); y < Math.Min(owner.h * scale, Bounds.Height - o.Y) / 12; y++)
                for (int x = Math.Max(0, (int)(-o.X / 12)); x < Math.Min(owner.w * scale, Bounds.Width - o.X) / 12; x++) if ((x + y) % 2 == 0) c.DrawRect(x * 12, y * 12, 12, 12, check);
            c.Scale(scale); owner.Composite(c, owner.Current);
            var text = $"{Scale:P0}"; if (owner.zoomText.Text != text) Dispatcher.UIThread.Post(() => owner.zoomText.Text = text);
        }
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e) { Zoom(e.Delta.Y > 0 ? 1.2 : .833333); e.Handled = true; }
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            var pos = e.GetPosition(this);
            if (owner.tool == "hand" || e.GetCurrentPoint(this).Properties.IsMiddleButtonPressed) { panning = true; origin = pos - pan; e.Pointer.Capture(this); return; }
            owner.timer.Stop(); start = previous = Pixel(pos);
            if (start.X < 0 || start.Y < 0 || start.X >= owner.w || start.Y >= owner.h || owner.Active.Locked) return;
            if (owner.tool == "search") { owner.hex.Text = "#" + owner.Active.Pixels.GetPixel((int)start.X, (int)start.Y).ToString()[3..]; return; }
            if (owner.hex.Text is not { Length: 7 } value || !SKColor.TryParse(value, out _)) return;
            owner.undo.Push((owner.Active, owner.Active.Pixels.Copy())); foreach (var r in owner.redo) r.Image.Dispose(); owner.redo.Clear();
            drawing = true; e.Pointer.Capture(this); Stroke(start);
        }
        void Stroke(Point p)
        {
            var image = owner.Active.Pixels; using var c = new SKCanvas(image);
            using var brush = Paint(owner.hex.Text!, 1); brush.BlendMode = SKBlendMode.Src;
            if (owner.tool == "erase") brush.Color = SKColors.Transparent;
            var a = start + new Point(.5, .5); var b = p + new Point(.5, .5);
            if (owner.tool is "line" or "stop" or "circle" or "move")
            {
                c.Clear(); c.DrawBitmap(owner.undo.Peek().Image, owner.tool == "move" ? (float)(p.X - start.X) : 0, owner.tool == "move" ? (float)(p.Y - start.Y) : 0);
            }
            var rect = new SKRect((float)Math.Min(a.X, b.X), (float)Math.Min(a.Y, b.Y), (float)Math.Max(a.X, b.X), (float)Math.Max(a.Y, b.Y));
            switch (owner.tool)
            {
                case "move": break;
                case "stop": c.DrawRect(rect, brush); break;
                case "circle": c.DrawOval(rect, brush); break;
                case "fill":
                    var old = image.GetPixel((int)start.X, (int)start.Y); var queue = new Stack<(int, int)>(); queue.Push(((int)start.X, (int)start.Y));
                    if (old == brush.Color) break;
                    while (queue.TryPop(out var pixel))
                    {
                        var (x, y) = pixel; if (x < 0 || y < 0 || x >= owner.w || y >= owner.h || image.GetPixel(x, y) != old) continue;
                        image.SetPixel(x, y, brush.Color); queue.Push((x + 1, y)); queue.Push((x - 1, y)); queue.Push((x, y + 1)); queue.Push((x, y - 1));
                    }
                    break;
                default:
                    var from = owner.tool == "line" ? start : previous;
                    c.DrawLine((float)from.X + .5f, (float)from.Y + .5f, (float)b.X, (float)b.Y, brush); c.DrawPoint((float)b.X, (float)b.Y, brush); break;
            }
            previous = p; owner.Dirty = true; InvalidateVisual();
        }
        protected override void OnPointerMoved(PointerEventArgs e) { if (panning) { pan = e.GetPosition(this) - origin; InvalidateVisual(); } else if (drawing && owner.tool != "fill") Stroke(Pixel(e.GetPosition(this))); }
        protected override void OnPointerReleased(PointerReleasedEventArgs e) { if (drawing) owner.Rebuild(); drawing = panning = false; e.Pointer.Capture(null); }
        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { drawing = panning = false; }
    }
}
