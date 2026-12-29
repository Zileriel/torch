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
    private readonly TextBox assetSearch = new() { ToolTip = "Search assets and tags" };
    private readonly TextBlock assetInfo = Text("Indexing…", 11, "#A0A6B1");
    private IReadOnlyList<IndexedAsset> assets = [];
    private IndexedAsset? activeAsset;
    private FileSystemWatcher? watcher;
    private readonly DispatcherTimer indexDelay = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private int indexGeneration;
    private FrameworkElement? workspacePanel, assetPanel;
    private readonly Dictionary<string, FrameworkElement> panels = new();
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
        SeedResources(target);
        return Path.Combine(target, "Courtyard.scene.json");
    }

    private void InitializeWorkspace()
    {
        var root = new DockPanel();
        var header = PanelHeader(Header("Output"));
        MakeDockable(header, "Workspace");
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        root.Children.Add(workTabs);
        workspacePanel = Surface(root);
        panels["Scene tree"] = scenePanel!;
        panels["Inspector"] = inspectorPanel!;
        panels["Output"] = workspacePanel;
        BottomSlot.Content = workspacePanel;
        BuildAssetTab();
        panels["Assets"] = assetPanel!;
        RightSlot.Content = assetPanel;
        InitializeTools();
        indexDelay.Tick += (_, _) => { indexDelay.Stop(); _ = Reindex(); };
        foreach (var slot in new[] { LeftSlot, InspectorSlot, RightSlot, BottomSlot })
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
            foreach (var (label, slot) in new[] { ("Dock upper left", LeftSlot), ("Dock lower left", InspectorSlot), ("Dock right", RightSlot), ("Dock bottom", BottomSlot) })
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
        var all = new[] { LeftSlot, InspectorSlot, RightSlot, BottomSlot };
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
        LeftSlot.Content = null; InspectorSlot.Content = null; RightSlot.Content = null; BottomSlot.Content = null;
        LeftSlot.Content = scenePanel; InspectorSlot.Content = inspectorPanel; RightSlot.Content = assetPanel; BottomSlot.Content = workspacePanel;
        Workspace.ColumnDefinitions[0].Width = new(270);
        Workspace.ColumnDefinitions[4].Width = new(310);
        LeftWorkspace.RowDefinitions[0].Height = new(0.9, GridUnitType.Star);
        LeftWorkspace.RowDefinitions[2].Height = new(1.1, GridUnitType.Star);
        CenterWorkspace.RowDefinitions[2].Height = new(220);
        SaveLayout();
    }
    private sealed record LayoutState(int Version, string Left, string Inspector, string Right, string Bottom,
        double LeftWidth, double RightWidth, double BottomHeight, double SceneFraction);
    private void SaveLayout()
    {
        string NameOf(ContentControl slot) => panels.First(p => ReferenceEquals(p.Value, slot.Content)).Key;
        try
        {
            var state = new LayoutState(2, NameOf(LeftSlot), NameOf(InspectorSlot), NameOf(RightSlot), NameOf(BottomSlot),
                Workspace.ColumnDefinitions[0].ActualWidth, Workspace.ColumnDefinitions[4].ActualWidth,
                CenterWorkspace.RowDefinitions[2].ActualHeight,
                LeftWorkspace.RowDefinitions[0].ActualHeight / Math.Max(1, LeftWorkspace.ActualHeight - 4));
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
            if (state is null || state.Version != 2 || new[] { state.Left, state.Inspector, state.Right, state.Bottom }.Distinct().Count() != 4 ||
                !new[] { state.Left, state.Inspector, state.Right, state.Bottom }.All(panels.ContainsKey)) return;
            LeftSlot.Content = null; InspectorSlot.Content = null; RightSlot.Content = null; BottomSlot.Content = null;
            LeftSlot.Content = panels[state.Left]; InspectorSlot.Content = panels[state.Inspector];
            RightSlot.Content = panels[state.Right]; BottomSlot.Content = panels[state.Bottom];
            Workspace.ColumnDefinitions[0].Width = new(Math.Clamp(state.LeftWidth, 175, 500));
            Workspace.ColumnDefinitions[4].Width = new(Math.Clamp(state.RightWidth, 200, 500));
            CenterWorkspace.RowDefinitions[2].Height = new(Math.Clamp(state.BottomHeight, 110, 500));
            var fraction = Math.Clamp(state.SceneFraction, .2, .8);
            LeftWorkspace.RowDefinitions[0].Height = new(fraction, GridUnitType.Star);
            LeftWorkspace.RowDefinitions[2].Height = new(1 - fraction, GridUnitType.Star);
        }
        catch (Exception ex) when (ex is IOException or JsonException or ArgumentException) { Status.Text = "Workspace layout could not be restored."; }
    }

    private void WorkspaceChanged()
    {
        watcher?.Dispose(); watcher = null;
        LoadLibrary();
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
            assets = result.Where(a => a.Kind is not ("Scene" or "File" or "JSON")).ToArray();
            if (activeAsset != null) activeAsset = assets.FirstOrDefault(a => a.RelativePath == activeAsset.RelativePath);
            RenderAssets(); Viewport.InvalidateVisual();
            if(!inspector.IsKeyboardFocusWithin && selected==null) RefreshInspector();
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
        var panel = new DockPanel();
        var import = Button("Import", ImportAsset); import.Content = null; import.ToolTip = "Import assets";
        var refresh = Button("Refresh", () => _ = Reindex()); refresh.Content = null; refresh.ToolTip = "Refresh index";
        var header = PanelHeader(Header("Assets", ActionIcon("plus", "Create resource", CreateResource), refresh, import));
        MakeDockable(header, "Assets"); DockPanel.SetDock(header, Dock.Top); panel.Children.Add(header);
        var controls = new StackPanel { Margin = new(10, 10, 10, 2) };
        var search = new Grid { Margin = new(0, 0, 0, 8) };
        assetSearch.Padding = new(29, 6, 8, 6);
        search.Children.Add(assetSearch);
        var searchIcon = Icon("search", "#9AA5B5", 15);
        searchIcon.HorizontalAlignment = HorizontalAlignment.Left; searchIcon.Margin = new(9, 0, 0, 0); searchIcon.IsHitTestVisible = false;
        search.Children.Add(searchIcon);
        var hint = Text("Search assets or tags", 12, "#8793A4");
        hint.Margin = new(30, 0, 0, 0); hint.IsHitTestVisible = false; search.Children.Add(hint);
        assetSearch.TextChanged += (_, _) => { hint.Visibility = assetSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; RenderAssets(); };
        controls.Children.Add(search);
        DockPanel.SetDock(controls, Dock.Top); panel.Children.Add(controls);
        assetInfo.Margin = new(10, 5, 10, 7); assetInfo.TextTrimming = TextTrimming.CharacterEllipsis;
        var footer = new Border { Background = Brush("Shell"), BorderBrush = Brush("Line"), BorderThickness = new(0, 1, 0, 0), Child = assetInfo };
        DockPanel.SetDock(footer, Dock.Bottom); panel.Children.Add(footer);
        tree.Margin = new(6,4,6,4);
        panel.Children.Add(tree);
        assetPanel = Surface(panel);
    }
    private static string AssetIcon(string kind) => kind switch
    {
        "Script" => "script", "Image" => "image", "Audio" or "Audio mixer" => "sound",
        "Shader" => "shader", "Tile map" or "Tileset" => "grid", "Timeline" or "State machine" => "runtime",
        "UI layout" => "assets", _ => "scene"
    };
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
