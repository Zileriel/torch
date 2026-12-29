using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Torch.Editor.Core;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

public partial class MainWindow
{
    private readonly TabControl workTabs = new();
    private readonly WrapPanel assetCards = new();
    private readonly TextBox assetSearch = new() { Width = 180, ToolTip = "Search assets and tags" };
    private readonly TextBlock assetInfo = Text("Indexing…", 11, "#A0A6B1");
    private IReadOnlyList<IndexedAsset> assets = [];
    private IndexedAsset? activeAsset;
    private FileSystemWatcher? watcher;
    private readonly DispatcherTimer indexDelay = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private int indexGeneration;
    private FrameworkElement? workspacePanel;
    private readonly Dictionary<string, FrameworkElement> panels = new();
    private readonly string[] slots = ["Scene tree", "Inspector", "Workspace"];
    private Point dragOrigin;
    private Process? running;
    private readonly List<string> logs = [];
    private readonly string settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TorchStudio", "workspace.json");

    private static string PrepareDemo()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "Demo");
        var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TorchStudio", "Examples", "Courtyard");
        if (!Directory.Exists(source)) return Path.Combine(source, "Courtyard.scene.json");
        if (!Directory.Exists(target))
        {
            Directory.CreateDirectory(target);
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var destination = Path.Combine(target, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination, false);
            }
        }
        return Path.Combine(target, "Courtyard.scene.json");
    }

    private void InitializeWorkspace()
    {
        var root = new DockPanel();
        var header = PanelHeader(Header("Workspace"));
        MakeDockable(header, "Workspace");
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        root.Children.Add(workTabs);
        workspacePanel = Surface(root);
        panels["Scene tree"] = scenePanel!;
        panels["Inspector"] = inspectorPanel!;
        panels["Workspace"] = workspacePanel;
        BottomSlot.Content = workspacePanel;
        BuildAssetTab();
        InitializeTools();
        indexDelay.Tick += (_, _) => { indexDelay.Stop(); _ = Reindex(); };
        foreach (var slot in new[] { LeftSlot, RightSlot, BottomSlot })
        {
            slot.AllowDrop = true;
            slot.DragOver += (_, e) => { if (e.Data.GetDataPresent("TorchPanel")) { e.Effects = DragDropEffects.Move; e.Handled = true; } };
            slot.Drop += (_, e) =>
            {
                if (e.Data.GetData("TorchPanel") is string name) DockPanelAt(name, slot);
            };
        }
        RestoreLayout();
    }

    private void MakeDockable(FrameworkElement header, string name)
    {
        header.ToolTip = "Drag to dock " + name;
        header.PreviewMouseLeftButtonDown += (_, e) => dragOrigin = e.GetPosition(this);
        header.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            var delta = e.GetPosition(this) - dragOrigin;
            if (delta.Length < SystemParameters.MinimumHorizontalDragDistance + 3) return;
            DragDrop.DoDragDrop(header, new DataObject("TorchPanel", name), DragDropEffects.Move);
        };
        header.MouseRightButtonUp += (_, _) =>
        {
            var menu = new ContextMenu { PlacementTarget = header };
            foreach (var (label, slot) in new[] { ("Dock left", LeftSlot), ("Dock right", RightSlot), ("Dock bottom", BottomSlot) })
            {
                var item = new MenuItem { Header = label };
                item.Click += (_, _) => DockPanelAt(name, slot);
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        };
    }

    private void DockPanelAt(string name, ContentControl target)
    {
        var all = new[] { LeftSlot, RightSlot, BottomSlot };
        if (!panels.TryGetValue(name, out var panel)) return;
        var source = all.FirstOrDefault(s => ReferenceEquals(s.Content, panel));
        if (source is null || source == target) return;
        var other = target.Content;
        source.Content = null; target.Content = null;
        source.Content = other; target.Content = panel;
        SaveLayout();
    }
    private void ResetLayout()
    {
        LeftSlot.Content = null; RightSlot.Content = null; BottomSlot.Content = null;
        LeftSlot.Content = scenePanel; RightSlot.Content = inspectorPanel; BottomSlot.Content = workspacePanel;
        Workspace.ColumnDefinitions[0].Width = new(222);
        Workspace.ColumnDefinitions[4].Width = new(282);
        Workspace.RowDefinitions[2].Height = new(240);
        SaveLayout();
    }
    private sealed record LayoutState(string Left, string Right, string Bottom, double LeftWidth, double RightWidth, double BottomHeight);
    private void SaveLayout()
    {
        string NameOf(ContentControl slot) => panels.First(p => ReferenceEquals(p.Value, slot.Content)).Key;
        try
        {
            var state = new LayoutState(NameOf(LeftSlot), NameOf(RightSlot), NameOf(BottomSlot),
                Workspace.ColumnDefinitions[0].ActualWidth, Workspace.ColumnDefinitions[4].ActualWidth, Workspace.RowDefinitions[2].ActualHeight);
            AtomicFile.Write(settingsPath, JsonSerializer.Serialize(state));
        }
        catch (IOException ex) { Status.Text = ex.Message; }
    }
    private void RestoreLayout()
    {
        if (!File.Exists(settingsPath)) return;
        try
        {
            var state = JsonSerializer.Deserialize<LayoutState>(File.ReadAllText(settingsPath));
            if (state is null || new[] { state.Left, state.Right, state.Bottom }.Distinct().Count() != 3 ||
                !panels.ContainsKey(state.Left) || !panels.ContainsKey(state.Right) || !panels.ContainsKey(state.Bottom)) return;
            LeftSlot.Content = null; RightSlot.Content = null; BottomSlot.Content = null;
            LeftSlot.Content = panels[state.Left]; RightSlot.Content = panels[state.Right]; BottomSlot.Content = panels[state.Bottom];
            Workspace.ColumnDefinitions[0].Width = new(Math.Clamp(state.LeftWidth, 145, 500));
            Workspace.ColumnDefinitions[4].Width = new(Math.Clamp(state.RightWidth, 180, 500));
            Workspace.RowDefinitions[2].Height = new(Math.Clamp(state.BottomHeight, 185, 450));
        }
        catch (Exception ex) when (ex is IOException or JsonException or ArgumentException) { Status.Text = "Workspace layout could not be restored."; }
    }

    private void WorkspaceChanged()
    {
        watcher?.Dispose(); watcher = null;
        if (!Directory.Exists(projectRoot)) return;
        watcher = new(projectRoot) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.DirectoryName };
        void Queue(string path)
        {
            var relative = Path.GetRelativePath(projectRoot, path).Replace('\\', '/');
            if (relative.Split('/').Any(s => s is "bin" or "obj" or ".git" or ".torch-editor")) return;
            Dispatcher.BeginInvoke(() => { indexDelay.Stop(); indexDelay.Start(); });
        }
        watcher.Created += (_, e) => Queue(e.FullPath);
        watcher.Changed += (_, e) => Queue(e.FullPath);
        watcher.Deleted += (_, e) => Queue(e.FullPath);
        watcher.Renamed += (_, e) => Queue(e.FullPath);
        watcher.EnableRaisingEvents = true;
        _ = Reindex();
    }
    private async Task Reindex()
    {
        var generation = ++indexGeneration;
        var root = projectRoot;
        if (!Directory.Exists(root)) return;
        try
        {
            var result = await Task.Run(() => ProjectIndex.Scan(root));
            if (generation != indexGeneration || root != projectRoot) return;
            assets = result; RenderAssets();
            foreach (var editor in editors.Values) editor.CheckExternal();
            if (document.Path is { } path && File.Exists(path) && !document.Dirty)
            {
                var external = new SceneDocument(File.ReadAllText(path), path);
                if (external.Serialize() != document.Serialize())
                {
                    document = external; Refresh(); Status.Text = "Synced external scene changes.";
                }
            }
            Status.Text = $"Indexed {assets.Count} project files";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        { if (generation == indexGeneration) Status.Text = "Index: " + ex.Message; }
    }
    private void BuildAssetTab()
    {
        var panel = new DockPanel { Margin = new(10, 7, 10, 5) };
        var top = new DockPanel { LastChildFill = false, Margin = new(0, 0, 0, 7) };
        var search = assetSearch;
        search.TextChanged += (_, _) => RenderAssets();
        top.Children.Add(search);
        top.Children.Add(Button("Import", ImportAsset, false));
        top.Children.Add(Button("Folder", OpenProjectFolder));
        top.Children.Add(Button("Refresh", () => _ = Reindex()));
        DockPanel.SetDock(top, Dock.Top); panel.Children.Add(top);
        DockPanel.SetDock(assetInfo, Dock.Bottom); panel.Children.Add(assetInfo);
        assetCards.Orientation = Orientation.Horizontal;
        panel.Children.Add(new ScrollViewer { Content = assetCards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        workTabs.Items.Add(new TabItem { Header = "Assets", Content = panel });
    }
    private void RenderAssets()
    {
        assetCards.Children.Clear();
        var query = assetSearch.Text.Trim();
        var visible = assets.Where(a => query.Length == 0 || a.RelativePath.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            a.Kind.Contains(query, StringComparison.OrdinalIgnoreCase) || a.Tags.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
        foreach (var asset in visible)
        {
            var stack = new StackPanel();
            stack.Children.Add(AssetThumbnail(asset));
            var name = Text(Path.GetFileName(asset.RelativePath), 12); name.Margin = new(1, 5, 1, 0);
            stack.Children.Add(name);
            stack.Children.Add(Text(asset.Kind, 10, "#A0A6B1"));
            var card = new Border
            {
                Width = 126, Margin = new(0, 0, 8, 6), Padding = new(5), CornerRadius = new(5),
                BorderThickness = new(1), BorderBrush = Brush("Line"), Background = Brush("Raised"), Child = stack,
                ToolTip = asset.RelativePath
            };
            card.MouseLeftButtonUp += (_, _) =>
            {
                activeAsset = asset;
                foreach (var child in assetCards.Children.OfType<Border>()) child.BorderBrush = Brush("Line");
                card.BorderBrush = Brush("Accent"); ShowAssetInfo(asset);
            };
            card.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) OpenAsset(asset); };
            var menu = new ContextMenu();
            foreach (var (label, action) in new (string, Action)[]
            {
                ("Open", () => OpenAsset(asset)), ("Edit tags", () => EditTags(asset)),
                ("Open in external IDE", () => ExternalOpen(Path.Combine(projectRoot, asset.RelativePath)))
            })
            {
                var item = new MenuItem { Header = label }; item.Click += (_, _) => action(); menu.Items.Add(item);
            }
            card.ContextMenu = menu;
            assetCards.Children.Add(card);
        }
        assetInfo.Text = $"{visible.Length} assets  ·  Double-click to open  ·  Right-click for actions";
    }
    private FrameworkElement AssetThumbnail(IndexedAsset asset)
    {
        var path = Path.Combine(projectRoot, asset.RelativePath);
        if (asset.Kind == "Image")
        {
            try
            {
                var image = new System.Windows.Media.Imaging.BitmapImage();
                image.BeginInit(); image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(path); image.DecodePixelWidth = 128; image.EndInit(); image.Freeze();
                return new Image { Source = image, Height = 50, Stretch = Stretch.Uniform };
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException) { }
        }
        if (asset.Kind == "Scene")
        {
            try
            {
                var doc = new SceneDocument(File.ReadAllText(path));
                var drawing = new DrawingGroup();
                using (var dc = drawing.Open())
                {
                    dc.DrawRectangle(Color("#263C32"), null, new(0, 0, 880, 460));
                    foreach (var obj in doc.Objects.OfType<System.Text.Json.Nodes.JsonObject>())
                    {
                        if (obj["state"] is not System.Text.Json.Nodes.JsonObject state) continue;
                        var pos = SceneViewport.Pair(obj["position"]);
                        var size = SceneViewport.Pair(state["size"], 32);
                        var kind = state["kind"]?.GetValue<string>() ?? "shape";
                        foreach (var r in PixelArt.Build(kind, size[0], size[1], state["seed"]?.GetValue<int>() ?? 1))
                            if (r.Width > 0 && r.Height > 0) dc.DrawRectangle(Color(r.Color), null,
                                new(pos[0] + 440 + r.X, pos[1] + 230 + r.Y, r.Width, r.Height));
                    }
                }
                drawing.ClipGeometry = new RectangleGeometry(new(0, 0, 880, 460));
                drawing.Freeze();
                return new Border { Background = Color("#28352D"), Height = 50, Child = new Image { Source = new DrawingImage(drawing), Stretch = Stretch.Uniform } };
            }
            catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or InvalidOperationException) { }
        }
        var kindIcon = asset.Kind == "Script" ? "script" : asset.Kind == "Audio" || asset.Kind == "Audio mixer" ? "sound" : "scene";
        return new Border { Height = 50, Background = Color("#22262D"), CornerRadius = new(3),
            Child = new ContentControl { Content = Icon(kindIcon, asset.Kind == "Script" ? "#88AEDD" : "#B5A08B", 25),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center } };
    }
    private void ShowAssetInfo(IndexedAsset asset) => assetInfo.Text =
        $"{asset.RelativePath}  ·  {asset.Bytes / 1024.0:F1} KB  ·  {asset.Dependencies.Length} dependencies  ·  {string.Join(", ", asset.Tags)}";
    private void EditTags(IndexedAsset asset)
    {
        var dialog = new Window { Title = "Asset tags", Width = 380, Height = 150, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var stack = Stack();
        stack.Children.Add(Text("Tags separated by commas"));
        var input = new TextBox { Text = string.Join(", ", asset.Tags), Margin = new(0, 8, 0, 4) };
        stack.Children.Add(input);
        stack.Children.Add(Button("Save tags", () =>
        {
            ProjectIndex.SetTags(projectRoot, asset.RelativePath, input.Text.Split(','));
            dialog.Close(); _ = Reindex();
        }, false));
        dialog.Content = stack; dialog.ShowDialog();
    }
    private void ImportAsset()
    {
        var dialog = new OpenFileDialog { Multiselect = true, Filter = "All files (*.*)|*.*" };
        if (dialog.ShowDialog(this) != true) return;
        var destination = Path.Combine(projectRoot, "Assets");
        Directory.CreateDirectory(destination);
        foreach (var source in dialog.FileNames)
        {
            var target = Path.Combine(destination, Path.GetFileName(source));
            if (File.Exists(target)) { Status.Text = "Already exists: " + Path.GetFileName(target); continue; }
            try { File.Copy(source, target); } catch (IOException ex) { Status.Text = ex.Message; }
        }
        _ = Reindex();
    }
    private void OpenProjectFolder()
    {
        var dialog = new OpenFolderDialog { InitialDirectory = projectRoot };
        if (dialog.ShowDialog(this) != true || !CanDiscard()) return;
        var scene = Directory.EnumerateFiles(dialog.FolderName, "*.scene.json", SearchOption.AllDirectories).FirstOrDefault();
        if (scene is not null)
        {
            try { SetDocument(new(File.ReadAllText(scene), scene), dialog.FolderName); }
            catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or InvalidOperationException) { Status.Text = ex.Message; }
        }
        else SetDocument(SceneDocument.Create(), dialog.FolderName);
    }
    private void OpenAsset(IndexedAsset asset)
    {
        var path = Path.Combine(projectRoot, asset.RelativePath);
        if (asset.Kind == "Scene")
        {
            if (!CanDiscard()) return;
            try { SetDocument(new(File.ReadAllText(path), path), projectRoot); }
            catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or InvalidOperationException) { Status.Text = ex.Message; }
        }
        else OpenAuthoringFile(path, asset.Kind);
    }
    private void ShutdownWorkspace()
    {
        watcher?.Dispose(); indexDelay.Stop(); SaveLayout();
        StopRunning();
    }
}
