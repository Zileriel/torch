using AvaloniaEdit;
using AvaloniaEdit.Highlighting;
using NAudio.Wave;
using System.Diagnostics;
using SkiaSharp;
namespace Studio;

sealed partial class Shell
{
    readonly Dictionary<string, TextEditor> editors = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, JsonObject> models = new();
    readonly Dictionary<string, Action> rebuild = new();
    readonly Dictionary<string, SpriteStudio> sprites = new();
    async void CloseTab()
    {
        if (center.ActiveDockable is not Page page || page == scenePage) return;
        if (page.Dirty?.Invoke() == true && !await Confirm("Discard changes to " + page.Title + "?")) return;
        RemovePage(page);
    }
    void RemovePage(Page page)
    {
        page.Cleanup?.Invoke(); var key = page.Id!;
        pages.Remove(key); editors.Remove(key); sprites.Remove(key); models.Remove(key); rebuild.Remove(key); factory.RemoveDockable(page, false);
    }
    internal async void Open(string path)
    {
        if (ProjectIndex.Kind(path) == "Scene" && doc.Dirty && !await Confirm("Discard unsaved scene changes?")) return;
        Run(() =>
        {
            var kind = ProjectIndex.Kind(path); vm.Resource = path;
            if (kind == "Scene") { LoadScene(path); return; }
            if (pages.TryGetValue(path, out var old)) { Activate(old); InspectFile(path); return; }
            var host = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
            var bar = H(I(Glyph(kind), Accent), T(Path.GetFileName(path), 12, "#D8D4EA", true));
            var page = Make(NameOf(path) + "   /   " + (kind == "Image" ? "Sprite" : kind), Rows("39,*", Box(Cols("*,Auto", bar, H(IconButton("save", "Save resource", Save), IconButton("close", "Close editor", CloseTab))), Bar, 4), host)); page.Id = path;
            var file = Full(path); var stamp = File.GetLastWriteTimeUtc(file);
            if (kind == "Image")
            {
                var sprite = new SpriteStudio(file); sprites[path] = sprite; host.Content = sprite;
                page.Dirty = () => sprite.Dirty; page.SaveFile = sprite.Save; page.Cleanup = sprite.Close;
            }
            else if (kind == "Audio") host.Content = Sound(file, page);
            else if (kind is "Object" or "Tileset" or "Timeline" or "State machine" or "Audio mixer" or "Tile map")
            {
                var model = models[path] = Read(file); string original = model.ToJsonString();
                rebuild[path] = () => host.Content = Structured(path, model);
                rebuild[path]();
                page.Dirty = () => model.ToJsonString() != original; page.SaveFile = () => { Write(file, model); original = model.ToJsonString(); };
            }
            else host.Content = Code(path, page);
            if (page.SaveFile is { } save) page.SaveFile = () =>
            {
                if (File.GetLastWriteTimeUtc(file) != stamp) throw new IOException("Changed outside Studio. Reopen this file before saving.");
                save(); stamp = File.GetLastWriteTimeUtc(file); Scan(); InspectFile(path); Log("Saved " + path);
            };
            pages[path] = page; factory.AddDockable(center, page); Activate(page); Activate(inspector); InspectFile(path);
        });
    }
    static string Glyph(string kind) => kind switch { "Image" => "image", "Script" => "script", "Shader" => "shader", "Tileset" or "Tile map" => "grid", "Audio" or "Audio mixer" => "sound", _ => "scene" };
    void InspectFile(string path)
    {
        var file = Full(path); if (!File.Exists(file)) return;
        var kind = ProjectIndex.Kind(path);
        if (kind == "Scene" && file == sceneFile) { Inspect(); return; }
        properties.Children.Clear(); void Add(Control c) => properties.Children.Add(c);
        Add(Box(H(I(Glyph(kind), Accent, 28), V(T(NameOf(path), 15, "#F4F2FF", true), T(kind == "Image" ? "Sprite" : kind, 12, Muted))), Ui.Panel, 14));
        Add(Head("Properties"));
        Add(Field("File", T(Path.GetFileName(file), 12)));
        if (kind == "Image")
        {
            if (sprites.TryGetValue(path, out var sprite)) Add(sprite.Settings());
            else if (stage.ImageAt(path) is { } img) { Add(Field("Size", T($"{img.Width} × {img.Height} px"))); Add(Preview(path)); }
        }
        if (kind is "Object" or "Tileset")
        {
            var data = models.GetValueOrDefault(path) ?? Read(file);
            void Update(string x)
            {
                Attach(data, x);
                if (models.ContainsKey(path)) rebuild[path](); else { Write(file, data); Scan(); }
                InspectFile(path); Log("Assigned " + NameOf(x) + " to " + NameOf(path));
            }
            Add(Field("Sprite", SpriteSlot(data, Update)));
            var texture = S(data["texture"]);
            if (stage.ImageAt(texture) is { } atlas)
            {
                if (kind == "Tileset")
                {
                    int size = Math.Max(1, (int)N(data["tileSize"], 16)); var wrap = new WrapPanel();
                    for (int y = 0; y + size <= atlas.Height && wrap.Children.Count < 512; y += size)
                        for (int x = 0; x + size <= atlas.Width && wrap.Children.Count < 512; x += size)
                        {
                            int sx = x, sy = y; var button = Btn("", () =>
                            {
                                if (pages.TryGetValue(path, out var p) && p.Dirty?.Invoke() == true) p.SaveFile?.Invoke();
                                Activate(scenePage); tileset = path; tileX = sx; tileY = sy; stage.Mode = "Paint"; stage.Layer = "Tiles"; Log("Painting " + NameOf(path) + "   ·   Esc to finish");
                            });
                            using var tile = new SKBitmap(size, size); atlas.ExtractSubset(tile, new SKRectI(x, y, x + size, y + size));
                            button.Content = SpriteStudio.Thumbnail(tile, 36); button.Padding = new(3); wrap.Children.Add(button);
                        }
                    Add(Head("Paint tiles")); Add(wrap);
                }
                else Add(Preview(texture));
            }
            if (kind == "Object")
            {
                foreach (var k in new[] { "children", "events" }) Add(Field(k, T(((data[k] as JsonArray)?.Count ?? 0).ToString())));
            }
        }
        if (center.ActiveDockable?.Id != path) Add(Box(Btn("Open editor", () => Open(path)), Ui.Panel, 6)); Add(Head("Project"));
        var relative = T(path, 12, Muted); relative.TextWrapping = TextWrapping.Wrap; Add(Box(relative, Ui.Panel, 8));
        Add(Field("File size", T($"{new FileInfo(file).Length / 1024.0:0.##} KB")));
        Add(Field("Tags", Input(string.Join(", ", assets.FirstOrDefault(a => a.RelativePath == path)?.Tags ?? []), s => { ProjectIndex.SetTags(root, path, s.Split(',')); Scan(); })));
        foreach (var item in assets.Where(a => a.Dependencies.Contains(path))) Add(Btn("Used by  " + NameOf(item.RelativePath), () => Open(item.RelativePath), true));
    }
    Control Preview(string path)
    {
        if (stage.ImageAt(path) is not { } image) return T("No sprite", 12, Muted);
        return Box(SpriteStudio.Thumbnail(image, 104), "#12121D", 12);
    }
    Control Structured(string path, JsonObject model)
    {
        string kind = ProjectIndex.Kind(path);
        Control Reference(JsonNode item, string key, string[] options, string expected)
        {
            void Set(string file) { item[key] = file; rebuild[path](); }
            var slot = Box(Choice(options, S(item[key], "None"), Set), Ui.Panel, 3);
            Target(slot, x => ProjectIndex.Kind(x) == expected && x != path, SetDrop);
            void SetDrop(string x, Point point) => Set(x);
            return slot;
        }
        var body = V();
        void Add(Control c) => body.Children.Add(c);
        void Redraw() { rebuild[path](); InspectFile(path); }
        void List(string key, string title, Func<JsonNode> create, Func<JsonNode, Control> render)
        {
            var items = model[key] as JsonArray ?? new JsonArray();
            Add(Head(title, IconButton("plus", "Add " + title, () => { model[key] ??= items; items.Add(create()); Redraw(); })));
            if (items.Count == 0)
            {
                var hint = Box(H(I("plus", Muted, 14), T(key switch { "children" => "Drop an object here or add a child", "events" => "Drop a script to add an event", "properties" => "Add a named value for this object", _ => "Add an item to get started" }, 12, Muted)), "#141420", 12);
                if (key is "children" or "events") Target(hint, x => ProjectIndex.Kind(x) == (key == "children" ? "Object" : "Script") && x != path, (x, _) =>
                {
                    var item = create(); item[key == "children" ? "object" : "script"] = x; model[key] ??= items; items.Add(item); Redraw();
                });
                Add(hint);
            }
            for (int i = 0; i < items.Count; i++)
            {
                var n = i; var item = items[i]!;
                var grip = Row(I("layers", Muted), 0); Source(grip, "list:" + key + ":" + i);
                var row = Box(Cols("36,*,36", grip, render(item), IconButton("delete", "Remove", () => { items.RemoveAt(n); Redraw(); })), "#1A192A", 6);
                Target(row, x => x.StartsWith("list:" + key + ":"), (x, p) => { Editing.MoveBefore<JsonNode?>(items, items[int.Parse(x.Split(':')[2])], item, p.Y > row.Bounds.Height / 2); Redraw(); });
                Add(row);
            }
        }
        if (kind is "Object" or "Tileset")
        {
            var preview = Preview(S(model["texture"]));
            Target(preview, x => ProjectIndex.Kind(x) == "Image", (x, _) => { Attach(model, x); Redraw(); InspectFile(path); });
            Add(Cols("180,*", preview, V(Head(kind == "Object" ? "Object properties" : "Tile atlas"), Field("Name", Input(S(model["name"], NameOf(path)), s => model["name"] = s)), Field("Sprite", SpriteSlot(model, x => { Attach(model, x); Redraw(); InspectFile(path); })))));
            if (kind == "Tileset") Add(Number("Tile size", N(model["tileSize"], 16), n => { model["tileSize"] = (int)n; InspectFile(path); }, 1, 4096));
            else
            {
                Add(Field("Type ID", Input(S(model["type"], "editor.shape"), s => model["type"] = s)));
                var objects = assets.Where(a => a.Kind == "Object" && a.RelativePath != path).Select(a => a.RelativePath).Prepend("None").ToArray();
                var scripts = assets.Where(a => a.Kind == "Script").Select(a => a.RelativePath).Prepend("None").ToArray();
                List("children", "Children", () => new JsonObject { ["object"] = "None" }, child => V(Field("Object", Reference(child, "object", objects, "Object")), Cols("*,*", Number("Offset X", N(child["x"]), v => child["x"] = v), Number("Offset Y", N(child["y"]), v => child["y"] = v))));
                List("events", "Events", () => new JsonObject { ["event"] = "Create", ["script"] = "None" }, evt => Cols("155,*", Choice(["Create", "Update", "Draw", "Collision", "Destroy", "Input"], S(evt["event"]), v => evt["event"] = v), Reference(evt, "script", scripts, "Script")));
                List("properties", "Variables", () => new JsonObject { ["name"] = "property", ["value"] = "0" }, prop => Cols("*,*", Input(S(prop["name"]), s => prop["name"] = s), Input(S(prop["value"]), s => prop["value"] = s)));
            }
        }
        if (kind == "Audio mixer") List("buses", "Mixer buses", () => new JsonObject { ["name"] = "Bus", ["volume"] = 1, ["parent"] = "Master" }, bus =>
        {
            var slider = new Slider { Maximum = 1, Value = N(bus["volume"], 1) }; var gain = T(slider.Value.ToString("P0")); slider.ValueChanged += (_, _) => { gain.Text = slider.Value.ToString("P0"); bus["volume"] = slider.Value; };
            var mute = new CheckBox { Content = "Mute", IsChecked = bus["muted"]?.GetValue<bool>() ?? false }; mute.Click += (_, _) => bus["muted"] = mute.IsChecked == true;
            return Cols("134,*,64,90", Input(S(bus["name"]), s => bus["name"] = s), slider, gain, mute);
        });
        if (kind == "State machine")
        {
            var states = model["states"]!.AsArray(); string[] Names() => states.Select(n => S(n)).ToArray();
            Add(Field("Initial state", Choice(Names(), S(model["initial"]), s => model["initial"] = s)));
            List("states", "States", () => JsonValue.Create("State" + states.Count)!, state => Input(S(state), s =>
            {
                var old = S(state); if (Names().Contains(s)) throw new ArgumentException("State exists.");
                states[states.IndexOf(state)] = s; if (S(model["initial"]) == old) model["initial"] = s;
                foreach (var edge in model["transitions"]!.AsArray()) foreach (var k in new[] { "from", "to" }) if (S(edge![k]) == old) edge[k] = s; Redraw();
            }));
            List("transitions", "Transitions", () => new JsonObject { ["from"] = Names().First(), ["to"] = Names().Last(), ["condition"] = "Condition" }, t => Cols("*,30,*,*", Choice(Names(), S(t["from"]), s => t["from"] = s), I("right"), Choice(Names(), S(t["to"]), s => t["to"] = s), Input(S(t["condition"]), s => t["condition"] = s)));
        }
        if (kind == "Timeline")
        {
            Add(Number("Duration", N(model["duration"]), v => model["duration"] = v, .001));
            List("tracks", "Animation tracks", () => new JsonObject { ["binding"] = "Position", ["kind"] = "Vector2", ["keys"] = new JsonArray() }, track =>
            {
                var keys = track["keys"]!.AsArray(); var rows = V(Cols("*,Auto", Input(S(track["binding"]), s => track["binding"] = s), Btn("+ Key", () => { keys.Add(new JsonObject { ["time"] = N(model["duration"]), ["x"] = 0, ["y"] = 0, ["easing"] = "Linear" }); Redraw(); })));
                foreach (var k in keys) rows.Children.Add(Cols("*,*,*,34", Number("Time", N(k!["time"]), n => k["time"] = n, 0), Number("X", N(k["x"]), n => k["x"] = n), Number("Y", N(k["y"]), n => k["y"] = n), IconButton("delete", "Remove key", () => { keys.Remove(k); Redraw(); })));
                return rows;
            });
        }
        if (kind == "Tile map")
        {
            var tiles = (model["Tiles"] ?? model["tiles"])!.AsArray(); int width = (int)N(model["Width"] ?? model["width"]); int brush = 1;
            var palette = H(); string[] colors = ["#27263C", "#76AB66", "#6386B8", "#A16B53", "#E1B777", "#AC81CE"];
            for (int i = 0; i < colors.Length; i++) { var n = i; var b = Btn(n.ToString(), () => brush = n); b.Background = B(colors[n]); palette.Children.Add(b); }
            Add(Head("Tile brush")); Add(palette);
            var map = new Avalonia.Controls.Primitives.UniformGrid { Columns = width, Width = width * 30, HorizontalAlignment = HorizontalAlignment.Left };
            for (int i = 0; i < tiles.Count; i++)
            {
                int n = i; var b = Box(T(S(tiles[n]), 11), colors[Math.Abs((int)N(tiles[n])) % 6], 5); b.Margin = new(1); b.Height = 29;
                void Paint() { tiles[n] = brush; b.Child = T(brush.ToString(), 11); b.Background = B(colors[brush]); }
                b.PointerPressed += (_, _) => Paint(); b.PointerEntered += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) Paint(); }; map.Children.Add(b);
            }
            Add(map);
        }
        return new ScrollViewer { Content = Box(body, Ui.Panel, 12), HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    }
    Control Sound(string file, Page page)
    {
        var input = new AudioFileReader(file); var device = new WaveOutEvent(); device.Init(input);
        var seek = new Slider { Maximum = input.TotalTime.TotalSeconds }; var volume = new Slider { Maximum = 1, Value = 1 };
        var stamp = T("", 18); bool updating = false; var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        clock.Tick += (_, _) => { updating = true; seek.Value = input.CurrentTime.TotalSeconds; stamp.Text = $"{seek.Value:F2} / {seek.Maximum:F2} s"; updating = false; }; clock.Start();
        seek.ValueChanged += (_, _) => { if (!updating) input.CurrentTime = TimeSpan.FromSeconds(seek.Value); }; volume.ValueChanged += (_, _) => input.Volume = (float)volume.Value;
        page.Cleanup = () => { clock.Stop(); device.Dispose(); input.Dispose(); };
        return Box(V(Head("Sound preview"), stamp, seek, H(Btn("Play", device.Play), Btn("Pause", device.Pause), Btn("Stop", () => { device.Stop(); input.Position = 0; })), Field("Volume", volume)), Ui.Panel, 20);
    }
    Control Code(string path, Page page)
    {
        var file = Full(path); var baseline = File.ReadAllText(file);
        var editor = editors[path] = new TextEditor { ShowLineNumbers = true, Text = baseline, FontFamily = new("Cascadia Mono, Consolas"), FontSize = 14, Background = B("#13131F"), Foreground = B("#ECEAF8"), LineNumbersForeground = B("#87849D") };
        var syntax = HighlightingManager.Instance.GetDefinition("C#");
        foreach (var color in syntax.NamedHighlightingColors)
        {
            var name = color.Name.ToLowerInvariant();
            var hex = name.Contains("comment") ? "#83B69A" : name.Contains("string") || name.Contains("char") ? "#F2C182" :
                name.Contains("number") ? "#F4A079" : name.Contains("method") || name.Contains("call") ? "#90CDF5" :
                name.Contains("type") ? "#7CDACE" : "#C7A7FF";
            color.Foreground = new SimpleHighlightingBrush(Color.Parse(hex));
        }
        editor.SyntaxHighlighting = syntax;
        page.Dirty = () => editor.Text != baseline; page.SaveFile = () => { AtomicFile.Write(file, editor.Text); baseline = editor.Text; };
        async void Analyze(string command)
        {
            try
            {
                var position = editor.CaretOffset; var buffers = editors.Where(e => e.Key.EndsWith(".cs")).ToDictionary(e => Full(e.Key), e => e.Value.Text, StringComparer.OrdinalIgnoreCase);
                var projectDir = root;
                using var service = await Task.Run(() => new Torch.Editor.CSharpServices(projectDir, buffers));
                if (command == "Completion")
                {
                    var items = await service.Complete(file, position); if (root != projectDir || !editors.ContainsKey(path) || editor.CaretOffset != position || editor.Text != buffers[file]) return;
                    if (items.Count == 0) { Log("No completions at caret"); return; }
                    var menu = new ContextMenu { Placement = PlacementMode.Pointer };
                    foreach (var item in items) { var opt = new MenuItem { Header = item.Label }; opt.Click += (_, _) => { editor.Document.Replace(item.Start, item.Length, item.Text); editor.CaretOffset = item.Start + item.Text.Length; }; menu.Items.Add(opt); }
                    menu.Open(editor);
                }
                else if (command == "Definition")
                {
                    if (await service.Definition(file, position) is { } loc) { var next = Path.GetRelativePath(root, loc.Path).Replace('\\', '/'); Open(next); Go(editors[next], loc.Start); } else Log("No source definition found");
                }
                else
                {
                    var list = await service.Diagnostics(file); problems.Children.Clear();
                    foreach (var item in list) { var pos = editor.Document.GetLocation(Math.Min(editor.Text.Length, item.Start)); problems.Children.Add(Btn($"{path} ({pos.Line},{pos.Column})   {item.Message}", () => { Activate(page); Go(editor, item.Start); }, true)); }
                    if (list.Count == 0) problems.Children.Add(T("No issues in " + path)); output.ActiveDockable = output.VisibleDockables![1];
                }
            }
            catch (Exception e) { Log(e.Message); }
        }
        static void Go(TextEditor editor, int offset) { editor.CaretOffset = Math.Min(editor.Text.Length, offset); editor.ScrollToLine(editor.TextArea.Caret.Line); editor.Focus(); }
        var tools = new WrapPanel();
        tools.Children.Add(Btn("External editor", () => Process.Start(new ProcessStartInfo(file) { UseShellExecute = true })));
        if (path.EndsWith(".cs"))
        {
            editor.TextArea.TextEntered += (_, args) => { if (args.Text == ".") Analyze("Completion"); };
            foreach (var name in new[] { "Completion", "Definition", "Diagnostics" }) tools.Children.Add(Btn(name, () => Analyze(name), true));
            editor.KeyDown += (_, e) => { if (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.Control) { e.Handled = true; Analyze("Completion"); } if (e.Key == Key.F12) Analyze("Definition"); };
        }
        var search = new TextBox { Watermark = "Find", Width = 110 }; tools.Children.Add(search);
        search.KeyDown += (_, e) => { if (e.Key == Key.Enter && search.Text is { Length: > 0 } q) { var i = editor.Text.IndexOf(q, editor.CaretOffset, StringComparison.OrdinalIgnoreCase); if (i < 0) i = editor.Text.IndexOf(q, StringComparison.OrdinalIgnoreCase); if (i >= 0) { Go(editor, i); editor.Select(i, q.Length); } } };
        return Rows("Auto,*", Box(tools, Ui.Panel, 5), Box(editor, "#13131F", 10));
    }
}
