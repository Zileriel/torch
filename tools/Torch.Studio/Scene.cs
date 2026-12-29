using SkiaSharp;
namespace Studio;

sealed partial class Shell
{
    readonly string[] defaults = ["UI", "Instances", "Assets", "Tiles", "Background"];
    string[] LayerNames => doc.Root["layerOrder"]?.Deserialize<string[]>() ?? defaults;
    string? tileset;
    int tileX, tileY;
    readonly ComboBox snapSteps = new() { Width = 94 };
    void SetInterval(int n)
    {
        if (vm.Interval != n) vm.Interval = n;
        var option = n + " px";
        if (snapSteps.SelectedItem as string != option)
        {
            if (!snapSteps.Items.Contains(option)) snapSteps.Items.Add(option);
            snapSteps.SelectedItem = option;
        }
        stage.InvalidateVisual();
    }
    Control StagePanel()
    {
        stage.Vm = vm; stage.Focusable = true; stage.Changed = Refresh; stage.Selection = () => { Inspect(); Layers(); Activate(inspector); };
        var modes = V();
        stage.ModeChanged = selected =>
        {
            foreach (var b in modes.Children.OfType<Button>()) b.Classes.Set("active", Equals(b.Tag, selected));
        };
        foreach (var (mode, icon) in new[] { ("Select", "select"), ("Pan", "hand"), ("Paint", "pen"), ("Erase tiles", "erase") })
        {
            var button = IconButton(icon, mode, () => { stage.Mode = mode; if (mode == "Paint" && tileset == null) Log("Select a tile set to choose a brush."); });
            button.Tag = mode; button.Classes.Set("active", mode == "Select"); modes.Children.Add(button);
        }
        var snap = IconButton("snap", "Snap to world grid", () => { }); snap.Classes.Add("active");
        snap.Click += (_, _) => { vm.Snap = !vm.Snap; snap.Classes.Set("active", vm.Snap); vm.Status = vm.Snap ? "Snapping enabled" : "Free movement"; };
        var grid = IconButton("grid", "Toggle grid", () => { }); grid.Classes.Add("active");
        grid.Click += (_, _) => { stage.GridVisible = !stage.GridVisible; grid.Classes.Set("active", stage.GridVisible); stage.InvalidateVisual(); };
        foreach (var n in new[] { 1, 4, 8, 16, 32, 64 }) snapSteps.Items.Add(n + " px");
        SetInterval(16);
        snapSteps.SelectionChanged += (_, _) => { if (snapSteps.SelectedItem is string s) SetInterval(int.Parse(s.Split(' ')[0])); };
        var bar = Cols("*,Auto", H(IconButton("frame", "Frame scene   F", stage.Frame), Spacer(), snap, snapSteps, grid, IconButton("eye", "Camera bounds", () => { stage.Guides = !stage.Guides; stage.InvalidateVisual(); })), H(IconButton("minus", "Zoom out", () => stage.Zoom(.8, new Point(stage.Bounds.Width / 2, stage.Bounds.Height / 2))), IconButton("plus", "Zoom in", () => stage.Zoom(1.25, new Point(stage.Bounds.Width / 2, stage.Bounds.Height / 2))), IconButton("layers", "Show layers", () => Activate(layerPage))));
        var overlay = Box(modes, "#E51F1E30", 4); overlay.HorizontalAlignment = HorizontalAlignment.Left; overlay.VerticalAlignment = VerticalAlignment.Top; overlay.Margin = new(9); overlay.CornerRadius = new(7);
        Target(stage, x => x.StartsWith("ui:") || SceneDocument.LayerFor(ProjectIndex.Kind(x)) is { } l && (stage.Layer == "All" || l == stage.Layer), (x, p) => Place(x, stage.World(p)));
        stage.Brush = p => Paint(p, stage.Mode == "Erase tiles");
        var coords = T("2D", 12, Muted); stage.PointerMoved += (_, e) => { var p = stage.World(e.GetPosition(stage)); coords.Text = $"X {p.X:0}    Y {p.Y:0}     ·     {stage.Scale:P0}"; };
        return Rows("43,*,27", Box(bar, Bar, 6), new Grid { Children = { stage, overlay } }, Box(Cols("*,Auto", coords, T("Wheel to zoom   ·   Middle drag to pan", 11, Muted)), Ui.Panel, 5));
    }
    void Paint(Point p, bool erase)
    {
        if (tileset == null) return;
        var data = Definition(tileset); var size = Math.Max(1, (int)N(data["tileSize"], 16)); var path = S(data["texture"]);
        if (stage.ImageAt(path) == null) throw new InvalidDataException("Assign a sprite to this tile set.");
        int x = (int)Math.Floor(p.X / size) * size, y = (int)Math.Floor(p.Y / size) * size;
        var existing = doc.Objects.OfType<JsonObject>().FirstOrDefault(o => Editing.Layer(o) == "Tiles" && stage.Pair(o["position"]) == new Point(x, y));
        if (erase && existing == null || !erase && existing != null && S(existing["state"]?["resource"]) == tileset && stage.Pair(existing["state"]?["source"]) == new Point(tileX, tileY)) return;
        doc.PaintTiles(tileset, path, size, tileX, tileY, [(x, y)], erase); stage.InvalidateVisual(); Layers(); scenePage.Title = NameOf(sceneFile) + "  •";
    }
    internal void Place(string path, Point p)
    {
        Activate(scenePage); vm.Resource = null; vm.Selected = null; stage.Widget = -1; stage.Mode = "Select";
        if (path.StartsWith("ui:"))
        {
            var q = stage.Snapped(stage.ScreenUI(p)); Editing.AddWidget(doc, path[3..], (int)q.X, (int)q.Y); stage.Widget = stage.Widgets.Count - 1;
        }
        else
        {
            var kind = ProjectIndex.Kind(path);
            if (kind == "Tileset") { tileset = path; tileX = tileY = 0; stage.Mode = "Paint"; Paint(p, false); InspectFile(path); Activate(inspector); return; }
            var state = kind == "Image" ? new JsonObject() : Definition(path);
            if (kind == "Image") Attach(state, path);
            state["resource"] = path; state["resourceKind"] = kind;
            var pt = stage.Snapped(p - stage.Pair(state["size"], 32) * .5);
            if (kind == "Object")
            {
                var batch = SceneDocument.Create();
                batch.Root["objects"] = doc.Objects.DeepClone();
                var parents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int Spawn(string file, JsonObject definition, Point position, int? parent)
                {
                    if (!parents.Add(file) || parents.Count > 32) throw new InvalidDataException("Cyclic or too deeply nested object: " + file);
                    definition["resource"] = file; definition["resourceKind"] = "Object";
                    var id = batch.Add(S(definition["name"], NameOf(file)), S(definition["type"], "editor.shape"), position.X, position.Y, definition, Depth("Instances"));
                    if (parent != null) batch.Find(id)!["parent"] = parent.Value;
                    foreach (var child in definition["children"] as JsonArray ?? new JsonArray())
                    {
                        var reference = S(child?["object"]);
                        if (reference is "" or "None") continue;
                        if (ProjectIndex.Kind(reference) != "Object") throw new InvalidDataException("Expected child object.");
                        Spawn(reference, Definition(reference), new Point(N(child!["x"]), N(child["y"])), id);
                    }
                    parents.Remove(file); return id;
                }
                var placed = Spawn(path, state, pt, null);
                doc.Edit(r => r["objects"] = batch.Objects.DeepClone()); vm.Selected = placed;
            }
            else vm.Selected = doc.Add(NameOf(path), "editor.shape", pt.X, pt.Y, state, Depth("Assets"));
        }
        Refresh(); Activate(inspector);
    }
    int Depth(string layer) => LayerNames.Length - Array.IndexOf(LayerNames, layer) - 1;
    JsonObject Definition(string path) => models.TryGetValue(path, out var data) ? data.DeepClone().AsObject() : Read(Full(path));
    void Attach(JsonObject obj, string path)
    {
        var image = stage.ImageAt(path) ?? throw new InvalidDataException("Cannot decode sprite.");
        Editing.Attach(obj, path, image.Width, image.Height);
    }
    void SceneProperties() { Activate(scenePage); vm.Resource = null; vm.Selected = null; stage.Widget = -1; stage.Mode = "Select"; Refresh(); Activate(inspector); }
    void AddShape() { SceneProperties(); vm.Selected = doc.Add("Object", "editor.shape"); Refresh(); }
    void Duplicate()
    {
        if (stage.Widget >= 0) { var w = stage.Widgets[stage.Widget]!.DeepClone(); w["name"] = S(w["name"]) + " copy"; doc.Edit(_ => stage.Widgets.Add(w)); stage.Widget = stage.Widgets.Count - 1; }
        else if (vm.Selected is int id && doc.Find(id) is { } o)
        {
            var copy = o.DeepClone(); int next = doc.Objects.Max(x => (int)N(x!["id"])) + 1; copy["id"] = next; copy["name"] = S(copy["name"]) + " copy"; doc.Edit(_ => doc.Objects.Add(copy)); vm.Selected = next;
        }
        Refresh();
    }
    void Delete()
    {
        if (stage.Widget >= 0) { doc.Edit(_ => stage.Widgets.RemoveAt(stage.Widget)); stage.Widget = -1; }
        else if (vm.Selected is int id) { doc.Delete(id); vm.Selected = null; }
        Refresh();
    }
    void Layers()
    {
        layers.Children.Clear(); layers.Children.Add(Btn("Camera   /   " + NameOf(sceneFile), SceneProperties, true));
        foreach (var name in LayerNames)
        {
            var closed = folded.Contains("layer:" + name);
            var eye = IconButton("eye", "Toggle layer visibility", () => { if (!stage.Hidden.Add(name)) stage.Hidden.Remove(name); stage.InvalidateVisual(); Layers(); });
            eye.Opacity = stage.Hidden.Contains(name) ? .3 : 1;
            var header = Row(Cols("*,Auto", H(I(closed ? "right" : "down", Muted, 13), I("folder"), T(name, 13, "#EBE8F7", true)), eye), 0, stage.Layer == name);
            layers.Children.Add(header); Source(header, "layer:" + name);
            header.Tapped += (_, e) =>
            {
                if (e.GetPosition(header).X < 28) { Fold("layer:" + name, Layers); return; }
                stage.Layer = stage.Layer == name ? "All" : name;
                stage.Mode = "Select";
                vm.Status = stage.Layer == "All" ? "All layers" : stage.Layer + " layer selected";
                Layers();
            };
            Target(header, x => x.StartsWith("layer:") || SceneDocument.LayerFor(ProjectIndex.Kind(x)) == name || name == "UI" && x.StartsWith("ui:"), (x, p) =>
            {
                if (!x.StartsWith("layer:")) { Place(x, new()); return; }
                var names = LayerNames.ToList(); Editing.MoveBefore(names, x[6..], name, p.Y > header.Bounds.Height / 2);
                doc.Edit(r => { r["layerOrder"] = JsonSerializer.SerializeToNode(names); foreach (var o in doc.Objects.OfType<JsonObject>()) o["renderLayer"] = names.Count - names.IndexOf(Editing.Layer(o)) - 1; }); Refresh();
            });
            if (closed) continue;
            if (name == "UI")
            {
                var palette = H();
                foreach (var type in new[] { "Label", "Button", "Panel" })
                {
                    var tag = Row(T(type, 11, Accent, true), 0); tag.Background = B(Bar); Source(tag, "ui:" + type);
                    tag.DoubleTapped += (_, _) => Place("ui:" + type, new()); palette.Children.Add(tag);
                }
                layers.Children.Add(palette);
                for (int i = 0; i < stage.Widgets.Count; i++)
                {
                    int n = i; var line = Row(H(I("assets", Accent), T(S(stage.Widgets[n]!["name"]))), 1, stage.Widget == n);
                    Source(line, "widget:" + n); Target(line, x => x.StartsWith("widget:"), (x, p) =>
                    {
                        var item = stage.Widgets[int.Parse(x[7..])]; var target = stage.Widgets[n];
                        doc.Edit(_ => Editing.MoveBefore<JsonNode?>(stage.Widgets, item, target, p.Y > line.Bounds.Height / 2)); stage.Widget = stage.Widgets.IndexOf(item); Refresh();
                    });
                    line.Tapped += (_, _) => { vm.Selected = null; stage.Widget = n; Refresh(); Activate(inspector); }; layers.Children.Add(line);
                }
            }
            foreach (var o in doc.Objects.OfType<JsonObject>().Where(o => Editing.Layer(o) == name).OrderByDescending(o => N(o["renderLayer"])).ThenByDescending(o => N(o["drawOrder"])))
            {
                int id = (int)N(o["id"]); var line = Row(H(I(name == "Instances" ? "scene" : "image", Muted), T(S(o["name"]))), o["parent"] == null ? 1 : 2, vm.Selected == id);
                line.Tapped += (_, _) => { stage.Widget = -1; vm.Selected = id; Refresh(); Activate(inspector); };
                Source(line, "object:" + id); Target(line, x => x.StartsWith("object:") && doc.Find(int.Parse(x[7..])) is { } src && Editing.Layer(src) == name, (x, p) => { Editing.Reorder(doc, int.Parse(x[7..]), id, p.Y > line.Bounds.Height / 2); Refresh(); });
                layers.Children.Add(line);
            }
        }
    }
    Control SpriteSlot(JsonObject state, Action<string> assign)
    {
        var path = S(state["texture"]);
        var box = Box(H(I("image", Accent), T(path == "" ? "Drop sprite here" : NameOf(path), 12)), "#12121F", 8);
        box.BorderBrush = B("#5D517F"); box.BorderThickness = new(1); box.CornerRadius = new(4);
        Target(box, x => ProjectIndex.Kind(x) == "Image", (x, _) => assign(x));
        box.Tapped += (_, _) => Popup(box, assets.Where(a => a.Kind == "Image").Select(a => (NameOf(a.RelativePath), (Action)(() => assign(a.RelativePath)))).ToArray());
        return box;
    }
    void Inspect()
    {
        properties.Children.Clear(); void Add(Control c) => properties.Children.Add(c);
        void Edit(Action<JsonObject> action) { doc.Edit(action); Refresh(); }
        if (stage.Widget >= stage.Widgets.Count) stage.Widget = -1;
        if (stage.Widget >= 0)
        {
            var w = stage.Widgets[stage.Widget]!.AsObject(); Add(Head("UI   /   " + S(w["type"])));
            foreach (var k in new[] { "name", "text" }) Add(Field(k, Input(S(w[k]), s => Edit(_ => w[k] = s))));
            foreach (var k in new[] { "x", "y", "width", "height" }) Add(Number(k, N(w[k]), v => Edit(_ => w[k] = v), k is "width" or "height" ? 1 : -100000));
            return;
        }
        if (vm.Selected is int id && doc.Find(id) is { } obj)
        {
            Add(Head(S(obj["name"]))); Add(Field("Name", Input(S(obj["name"]), s => Edit(_ => obj["name"] = s))));
            Add(Field("Type", T(S(obj["type"]), 12, Muted)));
            if (obj["state"] is JsonObject definition && S(definition["resource"]) is { Length: > 0 } reference)
                Add(Btn("Edit " + NameOf(reference), () => Open(reference), true));
            if (obj["state"] is JsonObject st && Editing.Layer(obj) != "Tiles") Add(Field("Sprite", SpriteSlot(st, x => Edit(_ => Attach(st, x)))));
            Add(Head("Transform"));
            foreach (var k in new[] { "position", "scale" }) for (int i = 0; i < 2; i++) { int j = i; Add(Number(k + (i == 0 ? " X" : " Y"), N(obj[k]![i]), v => Edit(_ => obj[k]![j] = v))); }
            Add(Number("Rotation", N(obj["rotation"]), v => Edit(_ => obj["rotation"] = v)));
            Add(Number("Order", N(obj["drawOrder"]), v => Edit(_ => obj["drawOrder"] = (int)v)));
            var enabled = new CheckBox { Content = "Enabled", IsChecked = obj["enabled"]?.GetValue<bool>() ?? true, Margin = new(8) }; enabled.Click += (_, _) => Edit(_ => obj["enabled"] = enabled.IsChecked == true); Add(enabled);
            Add(H(Btn("Duplicate", Duplicate), Btn("Delete", Delete))); return;
        }
        Add(Head("Scene   /   " + NameOf(sceneFile)));
        Add(Number("Width", stage.WidthWorld, v => Edit(r => r["sceneSize"] = new JsonArray((int)v, stage.HeightWorld)), 1));
        Add(Number("Height", stage.HeightWorld, v => Edit(r => r["sceneSize"] = new JsonArray(stage.WidthWorld, (int)v)), 1));
        Add(Head("Camera resolution"));
        void Resolution(double w, double h) => Edit(r => { r["camera"] ??= SceneDocument.Create().Root["camera"]!.DeepClone(); r["camera"]!["viewport"] = new JsonArray(0, 0, (int)w, (int)h); });
        Add(Number("Width px", stage.Resolution.X, v => Resolution(v, stage.Resolution.Y), 1, 8192));
        Add(Number("Height px", stage.Resolution.Y, v => Resolution(stage.Resolution.X, v), 1, 8192));
        Add(Field("Preset", Choice(["Custom", "640 × 360", "960 × 540", "1280 × 720", "1920 × 1080", "2560 × 1440", "3840 × 2160"], "Custom", s => { if (s != "Custom") { var a = s.Split('×'); Resolution(int.Parse(a[0]), int.Parse(a[1])); } })));
        if (doc.Root["camera"] is JsonObject cam)
        {
            Add(Head("Camera transform"));
            for (int i = 0; i < 2; i++) { int j = i; Add(Number(i == 0 ? "Center X" : "Center Y", N(cam["position"]?[i]), v => Edit(_ => cam["position"]![j] = v))); }
            Add(Number("Zoom", N(cam["zoom"], 1), v => Edit(_ => cam["zoom"] = v), .001, 1000));
            Add(Number("Snap step", vm.Interval, v => SetInterval((int)v), 1, 4096));
        }
        Add(Head("UI layer", IconButton("plus", "Add UI elements", () => { folded.Remove("layer:UI"); Layers(); Activate(layerPage); })));
        Add(Box(T("Drag controls from Layers → UI", 12, Muted), Ui.Panel, 8));
    }
}
