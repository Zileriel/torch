using Avalonia.Platform.Storage;
using SkiaSharp;

namespace Studio;

sealed partial class Shell
{
    readonly Dictionary<string, string> kinds = new() { ["Image"] = "Sprites", ["Object"] = "Objects", ["Timeline"] = "Animations", ["Tileset"] = "Tile sets", ["Tile map"] = "Tile maps", ["Scene"] = "Scenes", ["Script"] = "Scripts", ["Shader"] = "Shaders", ["State machine"] = "State machines", ["Audio"] = "Sounds", ["Audio mixer"] = "Audio mixers" };
    List<IndexedAsset> assets = [];
    List<string> order = [];
    HashSet<string> folded = [];
    Dictionary<string, string> folders = [];
    string orderFile => Path.Combine(root, ".torch-editor", "library.json");
    string Full(string relative)
    {
        var path = Path.GetFullPath(Path.Combine(root, relative));
        var rel = Path.GetRelativePath(root, path);
        if (Path.IsPathRooted(rel) || rel.StartsWith(".." + Path.DirectorySeparatorChar)) throw new ArgumentException("Expected a project file.");
        return path;
    }
    FileSystemWatcher? watcher;
    readonly DispatcherTimer refreshTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    void WatchProject()
    {
        watcher?.Dispose(); refreshTimer.Stop();
        refreshTimer.Tick -= ReloadAssets;
        refreshTimer.Tick += ReloadAssets;
        watcher = new FileSystemWatcher(root) { IncludeSubdirectories = true };
        void Changed(object sender, FileSystemEventArgs e)
        {
            if (e.Name == null || e.Name.Split(Path.DirectorySeparatorChar).Any(d => d is "obj" or "bin" or ".git" or ".torch-editor")) return;
            if (!kinds.ContainsKey(ProjectIndex.Kind(e.FullPath))) return;
            Dispatcher.UIThread.Post(() =>
            {
                if (sender != watcher || !IsVisible) return;
                refreshTimer.Stop(); refreshTimer.Start();
            });
        }
        watcher.Changed += Changed; watcher.Created += Changed; watcher.Deleted += Changed; watcher.Renamed += Changed;
        watcher.EnableRaisingEvents = true;
    }
    void ReloadAssets(object? sender, EventArgs args)
    {
        refreshTimer.Stop();
        if (DragValue != null || library.IsKeyboardFocusWithin) { refreshTimer.Start(); return; }
        Run(() =>
        {
            Scan();
            if (File.GetLastWriteTimeUtc(sceneFile) == sceneStamp) return;
            if (doc.Dirty || !File.Exists(sceneFile)) { Log("Scene changed on disk. Use Save scene as to preserve your edits."); return; }
            var next = new SceneDocument(File.ReadAllText(sceneFile), sceneFile);
            sceneStamp = File.GetLastWriteTimeUtc(sceneFile);
            doc = next; stage.Doc = next; vm.Selected = null; stage.Widget = -1;
            if (center.ActiveDockable == scenePage) Refresh(); else Layers();
            Log("Reloaded " + NameOf(sceneFile));
        });
    }
    void OpenRoot(string directory)
    {
        root = Path.GetFullPath(directory); Directory.CreateDirectory(root); project.Text = Path.GetFileName(root); ToolTip.SetTip(project, T(root)); Title = project.Text + " - Torch";
        order = []; folders = []; folded = [];
        if (File.Exists(orderFile)) Run(() => { var data = Read(orderFile); order = data["order"]!.Deserialize<List<string>>()!; folders = data["folders"]!.Deserialize<Dictionary<string, string>>()!; });
        tileset = null; vm.Resource = null; Scan();
        var scene = assets.FirstOrDefault(x => x.Kind == "Scene")?.RelativePath;
        LoadScene(scene ?? "Main.scene.json"); WatchProject();
        Log($"Opened {root}"); Log($"{assets.Count} resources indexed");
    }
    void LoadScene(string path)
    {
        var file = Full(path);
        var next = File.Exists(file) ? new SceneDocument(File.ReadAllText(file), file) : SceneDocument.Create();
        sceneFile = file; sceneStamp = File.GetLastWriteTimeUtc(file); doc = next; stage.Root = root; stage.Doc = doc; stage.Layer = "All"; stage.Hidden.Clear(); stage.Mode = "Select"; stage.Frame();
        SceneProperties(); Refresh();
    }
    async void PickRoot()
    {
        var folder = (await StorageProvider.OpenFolderPickerAsync(new() { Title = "Open Torch project" })).FirstOrDefault()?.TryGetLocalPath();
        if (folder == null || Dirty && !await Confirm("Discard changes and switch projects?")) return;
        Run(() => { Stop(); foreach (var page in pages.Values.ToArray()) RemovePage(page); pages.Clear(); OpenRoot(folder); });
    }
    async void Import()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { AllowMultiple = true, Title = "Import resources" });
        Run(() =>
        {
            foreach (var f in files) if (f.TryGetLocalPath() is { } file)
            {
                var kind = ProjectIndex.Kind(file); if (!kinds.ContainsKey(kind)) { Log("Unsupported file: " + f.Name); continue; }
                var folder = Full(kinds[kind]); Directory.CreateDirectory(folder); File.Copy(file, Path.Combine(folder, f.Name), false);
            }
            Scan();
        });
    }
    void Scan()
    {
        assets = ProjectIndex.Scan(root).Where(a => kinds.ContainsKey(a.Kind)).ToList();
        stage.ClearCache(); RenderResources();
    }
    static string NameOf(string path) => path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(path)) : Path.GetFileNameWithoutExtension(path);
    void SaveOrder() { Write(orderFile, new JsonObject { ["order"] = JsonSerializer.SerializeToNode(order), ["folders"] = JsonSerializer.SerializeToNode(folders) }); RenderResources(); }
    string Category(string path) => folders.GetValueOrDefault(path, ProjectIndex.Kind(path));
    void OrderRow(Border row, string key, string parent)
    {
        Source(row, key);
        Target(row, x => x != key && order.Contains(x) && ((key.StartsWith('#') && x.StartsWith('#')) ||
            (!x.StartsWith('#') && !key.StartsWith('#') && Category(x) == parent)), (x, p) =>
            {
                Editing.MoveBefore(order, x, key, p.Y > row.Bounds.Height / 2); SaveOrder();
            });
    }
    Border Row(Control content, int depth, bool selected = false)
    {
        var b = Box(content, "#00000000"); b.Classes.Add("row"); b.Classes.Set("selected", selected); b.CornerRadius = new(5); b.Margin = new(6 + depth * 15, 0, 6, 0); b.Padding = new(6, 4); b.MinHeight = 28;
        return b;
    }
    void Fold(string key, Action render) { if (!folded.Add(key)) folded.Remove(key); render(); }
    void RenderResources()
    {
        library.Children.Clear();
        var query = filter.Text?.Trim() ?? "";
        foreach (var key in kinds.Keys.Select(k => "#" + k).Concat(assets.Select(a => a.RelativePath)).Concat(folders.Keys.Where(k => k.StartsWith('@')))) if (!order.Contains(key)) order.Add(key);
        void Group(string kind, string key, string title, int depth)
        {
            var match = assets.Where(a => a.Kind == kind && (a.RelativePath.Contains(query, StringComparison.OrdinalIgnoreCase) || a.Tags.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase)))).ToList();
            if (match.Count == 0 && query != "") return;
            var closed = folded.Contains(key) && query == "";
            var row = Row(H(I(closed ? "right" : "down", Muted, 14), I("folder", "#D6D1F2", 18), T(title, 13, "#EBE8F7", true)), depth);
            library.Children.Add(row); row.Tapped += (_, _) => Fold(key, RenderResources);
            row.ContextRequested += (_, _) => Popup(row, ("New folder", () => CreateFolder(key)), ("Import…", Import));
            Source(row, depth == 0 ? "#" + key : "@" + key);
            Target(row, x => x.StartsWith('#') ? depth == 0 : x.StartsWith('@') ? depth > 0 && folders.GetValueOrDefault(x) == folders.GetValueOrDefault("@" + key) : ProjectIndex.Kind(x) == kind, (x, p) =>
            {
                if (x.StartsWith('@')) Editing.MoveBefore(order, x, "@" + key, p.Y > row.Bounds.Height / 2);
                else if (x.StartsWith('#')) Editing.MoveBefore(order, x, "#" + key, p.Y > row.Bounds.Height / 2);
                else { folders[x] = key; folded.Remove(key); }
                SaveOrder();
            });
            if (closed) return;
            foreach (var sub in folders.Where(f => f.Key.StartsWith('@') && f.Value == key && f.Key[1..].StartsWith(key + "/")).OrderBy(f => order.IndexOf(f.Key)).ToArray())
                Group(kind, sub.Key[1..], Path.GetFileName(sub.Key), depth + 1);
            foreach (var a in match.Where(x => Category(x.RelativePath) == key).OrderBy(x => order.IndexOf(x.RelativePath)))
            {
                var path = a.RelativePath;
                Control glyph = I(kind switch { "Script" => "script", "Scene" => "image", "Audio" or "Audio mixer" => "sound", "Shader" => "shader", "Tileset" or "Tile map" => "grid", "Timeline" or "State machine" => "runtime", _ => "scene" }, kind == "Object" ? "#F2AB7E" : Accent);
                if (kind == "Image") Run(() => { using var f = File.OpenRead(Full(path)); glyph = new Image { Source = Bitmap.DecodeToWidth(f, 32), Width = 20, Height = 20 }; });
                var line = Row(H(glyph, T(kind == "Script" ? Path.GetFileName(path) : NameOf(path))), depth + 2, path == vm.Resource);
                ToolTip.SetTip(line, T(path, 12)); library.Children.Add(line); OrderRow(line, path, key);
                line.Tapped += (_, _) =>
                {
                    foreach (var b in library.Children.OfType<Border>()) b.Classes.Remove("selected");
                    line.Classes.Add("selected"); vm.Resource = path; Run(() => InspectFile(path)); Activate(inspector);
                };
                line.DoubleTapped += (_, e) => { e.Handled = true; Run(() => Open(path)); };
                line.ContextRequested += (_, _) => Popup(line, ("Open", () => Open(path)), ("Rename    F2", () => Rename(path)), ("Show project folder", Reveal));
                line.Tag = path;
            }
        }
        foreach (var pair in kinds.OrderBy(k => order.IndexOf("#" + k.Key))) Group(pair.Key, pair.Key, pair.Value, 0);
    }
    static void Check(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException("Enter a valid filename.");
    }
    void Rename(string path)
    {
        var row = library.Children.OfType<Border>().FirstOrDefault(b => Equals(b.Tag, path));
        if (row == null || row.Child is TextBox) return;
        var old = row.Child; var input = new TextBox { Text = NameOf(path) }; row.Child = input;
        input.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true; row.Child = old;
            var name = input.Text!.Trim(); if (e.Key == Key.Escape || name == NameOf(path)) return;
            Run(() =>
            {
                Check(name); if (pages.TryGetValue(path, out var open))
                {
                    if (open.Dirty?.Invoke() == true) throw new InvalidOperationException("Save this resource before renaming.");
                    RemovePage(open);
                }
                var next = (Path.GetDirectoryName(path)?.Replace('\\', '/') is { Length: > 0 } folder ? folder + "/" : "") + name + Path.GetFileName(path)[NameOf(path).Length..];
                CheckScene(); AssetRename.Move(root, path, next, pages.Where(p => p.Value.Dirty?.Invoke() == true).Select(p => Full(p.Key)));
                doc.RemapAsset(path, next);
                foreach (var (key, model) in models.ToArray())
                    if (AssetRename.Rewrite(model, path, next))
                    {
                        var tab = pages[key]; RemovePage(tab); Open(key);
                    }
                if (tileset == path) tileset = next;
                var meta = Path.Combine(Path.GetDirectoryName(Full(path))!, ".torch-editor");
                var original = Path.Combine(meta, Path.GetFileName(path) + ".frames.json");
                if (File.Exists(original)) File.Move(original, Path.Combine(meta, Path.GetFileName(next) + ".frames.json"));
                var tags = ProjectIndex.ReadTags(root);
                if (tags.Remove(path, out var values)) { tags[next] = values; AtomicFile.Write(Full(".torch-editor/tags.json"), JsonSerializer.Serialize(tags)); }
                if (sceneFile == Full(path)) sceneFile = Full(next);
                sceneStamp = File.GetLastWriteTimeUtc(sceneFile);
                if (folders.Remove(path, out var parent)) folders[next] = parent;
                order[order.IndexOf(path)] = next; vm.Resource = next; Scan(); SaveOrder(); Refresh(); InspectFile(next);
            });
        };
        input.LostFocus += (_, _) => row.Child = old;
        Dispatcher.UIThread.Post(() => { input.Focus(); input.SelectAll(); });
    }
    async void Prompt(string title, string initial, Action<string> ok)
    {
        var dialog = new Window { Title = title, Width = 400, Height = 150, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var input = new TextBox { Text = initial }; var yes = Btn("Create", () => dialog.Close(input.Text)); yes.IsDefault = true;
        dialog.Content = Box(V(input, H(Btn("Cancel", () => dialog.Close()), yes)), Ui.Panel, 16); dialog.Opened += (_, _) => { input.Focus(); input.SelectAll(); };
        if (await dialog.ShowDialog<string?>(this) is { } name) Run(() => { Check(name.Trim()); ok(name.Trim()); });
    }
    void Folder() => CreateFolder(vm.Resource == null ? "Image" : Category(vm.Resource));
    void CreateFolder(string key) => Prompt("Resource folder", "New folder", name => { folders["@" + key + "/" + name] = key; order.Add("@" + key + "/" + name); folded.Remove(key); SaveOrder(); });
    async void NewScene() { if (doc.Dirty && !await Confirm("Discard current scene edits?")) return; Prompt("New scene", "NewScene", name => { var path = name + ".scene.json"; if (File.Exists(Full(path))) throw new IOException("Scene exists."); LoadScene(path); SaveScene(); }); }
    void CreateMenu() => Popup(filter, ("Sprite", () => Create("Image", ".png", "")), ("Object", () => Create("Object", ".object.json", "{\"type\":\"editor.shape\",\"size\":[32,32]}")), ("Tile set", () => Create("Tileset", ".tileset.json", "{\"tileSize\":16}")), ("Script", () => Create("Script", ".cs", "// Torch script\n")), ("Shader", () => Create("Shader", ".frag", "#version 330\nout vec4 color;\nvoid main(){color=vec4(1.0);}")), ("Animation", () => Create("Timeline", ".timeline.json", """{"version":1,"duration":2,"tracks":[],"events":[]}""")),
        ("State machine", () => Create("State machine", ".state.json", """{"initial":"Idle","states":["Idle"],"transitions":[]}""")),
        ("Mixer", () => Create("Audio mixer", ".audio.json", """{"version":1,"buses":[{"name":"Master","volume":1}]}""")),
        ("Tile map", () => Create("Tile map", ".tilemap.json", new JsonObject { ["Version"] = 1, ["Width"] = 16, ["Height"] = 10, ["TileSize"] = 16, ["Tiles"] = JsonSerializer.SerializeToNode(new int[160]) }.ToJsonString())),
        ("Scene", NewScene), ("Import…", Import));
    void Create(string kind, string suffix, string content) => Prompt("New " + kinds[kind], "New" + kind, name =>
    {
        var file = kinds[kind] + "/" + name + suffix; Directory.CreateDirectory(Path.GetDirectoryName(Full(file))!);
        if (File.Exists(Full(file))) throw new IOException("Name already in use.");
        if (kind == "Image") { using var bitmap = new SKBitmap(32, 32); bitmap.Erase(SKColors.Transparent); Garden.Save(bitmap, Full(file)); }
        else File.WriteAllText(Full(file), content);
        Scan(); Open(file);
    });
}
