using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Torch.Editor.Core;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

public partial class MainWindow : Window
{
    private SceneDocument document = SceneDocument.Create();
    private int? selected;
    private readonly ListBox hierarchy = new();
    private readonly StackPanel inspector = new();
    private readonly TextBox hierarchySearch = new() { Margin = new(8, 7, 8, 4) };
    private bool refreshing;
    private readonly HashSet<int> collapsed = new();
    private string projectRoot = "";
    private FrameworkElement? scenePanel, inspectorPanel;

    public MainWindow()
    {
        InitializeComponent();
        Viewport.SelectionChanged += id => { selected = id; RefreshSelection(); };
        Viewport.Changed += Refresh;
        Viewport.ViewChanged += value => ViewportStatus.Text = value;
        SnapToggle.Checked += (_, _) => Viewport.Snap = true;
        SnapToggle.Unchecked += (_, _) => Viewport.Snap = false;
        BuildScenePanel();
        BuildInspectorPanel();
        LeftSlot.Content = scenePanel;
        RightSlot.Content = inspectorPanel;
        InitializeWorkspace();
        UpdateToolButtons();
        var demo = PrepareDemo();
        if (File.Exists(demo)) LoadScene(demo);
        else SetDocument(SceneDocument.Create(), Environment.CurrentDirectory);
    }

    private void BuildScenePanel()
    {
        var panel = new DockPanel();
        var header = PanelHeader(Header("Scene tree", Button("+", AddObject)));
        MakeDockable(header, "Scene tree");
        DockPanel.SetDock(header, Dock.Top); panel.Children.Add(header);
        hierarchySearch.ToolTip = "Filter scene objects";
        hierarchySearch.TextChanged += (_, _) => RefreshHierarchy();
        DockPanel.SetDock(hierarchySearch, Dock.Top); panel.Children.Add(hierarchySearch);
        hierarchy.SelectionChanged += (_, _) =>
        {
            if (refreshing) return;
            selected = (hierarchy.SelectedItem as TreeRow)?.Id;
            RefreshSelection();
        };
        hierarchy.MouseDoubleClick += (_, _) => Viewport.Frame();
        panel.Children.Add(hierarchy);
        scenePanel = Surface(panel);
    }

    private void BuildInspectorPanel()
    {
        var panel = new DockPanel();
        var header = PanelHeader(Header("Inspector"));
        MakeDockable(header, "Inspector");
        DockPanel.SetDock(header, Dock.Top); panel.Children.Add(header);
        inspector.Margin = new(12, 4, 12, 14);
        panel.Children.Add(new ScrollViewer { Content = inspector, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        inspectorPanel = Surface(panel);
    }

    private sealed record TreeRow(int Id, FrameworkElement Content)
    {
        public override string ToString() => Id.ToString(CultureInfo.InvariantCulture);
    }

    private void RefreshHierarchy()
    {
        if (hierarchy is null) return;
        refreshing = true;
        try
        {
            hierarchy.Items.Clear();
            var title = Text("Scene  ·  " + (document.Path is null ? "Untitled" : Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(document.Path))), 13);
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new(8, 8, 0, 5);
            hierarchy.Items.Add(new TreeRow(-1, title));
            var filter = hierarchySearch.Text.Trim();
            var objects = document.Objects.OfType<JsonObject>().ToArray();
            var visited = new HashSet<int>();
            void AddRows(int? parent, int depth)
            {
                foreach (var obj in objects.Where(o => (o["parent"]?.GetValue<int>()) == parent))
                {
                    var id = obj["id"]!.GetValue<int>();
                    if (!visited.Add(id)) continue;
                    var name = obj["name"]?.GetValue<string>() ?? "Object";
                    if (filter.Length == 0 || name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    {
                        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(9 + depth * 14, 0, 0, 0) };
                        if (objects.Any(o => o["parent"]?.GetValue<int>() == id))
                        {
                            var toggle = Button(collapsed.Contains(id) ? "▸" : "▾", () =>
                            {
                                if (!collapsed.Add(id)) collapsed.Remove(id);
                                RefreshHierarchy();
                            });
                            toggle.Padding = new(1); toggle.Margin = new(0, 0, 3, 0); row.Children.Add(toggle);
                        }
                        row.Children.Add(Icon("scene", obj["enabled"]?.GetValue<bool>() == false ? "#646B75" : "#91A8B6", 15));
                        var label = Text(name); label.Margin = new(8, 0, 0, 0); row.Children.Add(label);
                        var item = new TreeRow(id, row);
                        hierarchy.Items.Add(item);
                        if (selected == id) hierarchy.SelectedItem = item;
                    }
                    if (!collapsed.Contains(id) || filter.Length > 0) AddRows(id, depth + 1);
                }
            }
            AddRows(null, 0);
            hierarchy.ItemTemplate = new DataTemplate { VisualTree = BuildRowTemplate() };
        }
        finally { refreshing = false; }
    }

    private static FrameworkElementFactory BuildRowTemplate()
    {
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("Content"));
        return presenter;
    }

    private void RefreshSelection()
    {
        Viewport.SelectedId = selected;
        Viewport.InvalidateVisual();
        RefreshHierarchy();
        RefreshInspector();
    }

    private void Refresh()
    {
        Viewport.Document = document;
        SceneLabel.Text = document.Path is null ? "Untitled" : Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(document.Path));
        DirtyLabel.Text = document.Dirty ? "Scene modified" : "Scene saved";
        Title = (document.Dirty ? "* " : "") + "Torch Studio";
        RefreshSelection();
    }

    private void RefreshInspector()
    {
        inspector.Children.Clear();
        if (selected is not { } id || document.Find(id) is not { } obj)
        {
            inspector.Children.Add(Text("Select an object to inspect its properties.", 13, "#A0A6B1"));
            return;
        }
        var name = Text(obj["name"]!.GetValue<string>(), 19);
        name.FontWeight = FontWeights.SemiBold; inspector.Children.Add(name);
        var type = Text(obj["type"]?.GetValue<string>() ?? "Object", 11, "#A0A6B1");
        type.Margin = new(0, 2, 0, 9); inspector.Children.Add(type);
        var enabled = new CheckBox { Content = "Enabled", IsChecked = obj["enabled"]?.GetValue<bool>() ?? true };
        enabled.Click += (_, _) => Change(() => document.Set(id, "enabled", JsonValue.Create(enabled.IsChecked == true)));
        inspector.Children.Add(enabled);
        Section(inspector, "OBJECT");
        Field("Name", obj["name"]?.GetValue<string>() ?? "", value => document.Set(id, "name", JsonValue.Create(value)));
        Field("Type ID", obj["type"]?.GetValue<string>() ?? "", value =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            document.Set(id, "type", JsonValue.Create(value));
        });
        Field("Tags", string.Join(", ", (obj["tags"] as JsonArray ?? new()).Select(t => t?.ToString() ?? "")), value =>
            document.Set(id, "tags", new JsonArray(value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).Select(s => (JsonNode?)JsonValue.Create(s)).ToArray())));
        Field("Parent ID", obj["parent"]?.ToString() ?? "", value =>
            document.Set(id, "parent", string.IsNullOrWhiteSpace(value) ? null : JsonValue.Create(int.Parse(value, CultureInfo.InvariantCulture))));
        Section(inspector, "TRANSFORM");
        VectorField("Position", obj, id, "position");
        VectorField("Scale", obj, id, "scale");
        NumberField("Rotation", obj["rotation"], value => document.Set(id, "rotation", JsonValue.Create(value)));
        if (obj["state"] is JsonObject state && state["size"] is JsonArray)
        {
            Section(inspector, "PREVIEW");
            Field("Kind", state["kind"]?.ToString() ?? "shape", value =>
            {
                if (value is not ("shape" or "ground" or "building" or "tree" or "crate" or "actor"))
                    throw new ArgumentException("Choose shape, ground, building, tree, crate or actor.");
                var copy = state.DeepClone().AsObject(); copy["kind"] = value; document.Set(id, "state", copy);
            });
            for (int axis = 0; axis < 2; axis++)
            {
                var a = axis;
                NumberField(axis == 0 ? "Width" : "Height", state["size"]![axis], value =>
                {
                    if (value <= 0 || value > 2000) throw new ArgumentException("Size must be between 0 and 2,000.");
                    var copy = (document.Find(id)!["state"] as JsonObject)!.DeepClone().AsObject();
                    copy["size"]![a] = value; document.Set(id, "state", copy);
                });
            }
        }
        Section(inspector, "RENDERING");
        NumberField("Layer", obj["renderLayer"], value => document.Set(id, "renderLayer", JsonValue.Create((int)Math.Clamp(value, 0, 31))));
        NumberField("Draw order", obj["drawOrder"], value => document.Set(id, "drawOrder", JsonValue.Create((int)value)));
        Section(inspector, "ACTIONS");
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(Button("Duplicate", DuplicateObject, false));
        actions.Children.Add(Button("Delete", DeleteObject, false));
        inspector.Children.Add(actions);
        inspector.Children.Add(Button("Edit object state", () => EditObjectState(id), false));
        var help = Text("Scene schema and API reference", 11, "#A0A6B1");
        help.Margin = new(0, 10, 0, 0); help.Cursor = Cursors.Hand;
        help.MouseLeftButtonUp += (_, _) => ShowSchema();
        inspector.Children.Add(help);
    }
    private void EditObjectState(int id)
    {
        var dialog = new Window { Title = $"Object {id} state", Width = 460, Height = 350, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var stack = Stack();
        var input = new TextBox { Text = document.Find(id)?["state"]?.ToJsonString(new() { WriteIndented = true }) ?? "{}",
            AcceptsReturn = true, FontFamily = new("Consolas"), Height = 235, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        stack.Children.Add(input);
        stack.Children.Add(Button("Apply state", () =>
        {
            try { var state = JsonNode.Parse(input.Text); document.Set(id, "state", state); dialog.Close(); Refresh(); }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidDataException or InvalidOperationException)
            { MessageBox.Show(dialog, ex.Message, "Invalid object state"); }
        }, false));
        dialog.Content = stack; dialog.ShowDialog();
    }
    private void ShowSchema()
    {
        var dialog = new Window { Title = "Torch scene reference", Width = 550, Height = 420, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        dialog.Content = new ScrollViewer { Content = new TextBlock
        {
            Margin = new(18), TextWrapping = TextWrapping.Wrap, Text =
                "Scene format · version 1\n\nobjects[] contains id, type, name, enabled, position [x,y], scale [x,y], rotation in degrees, renderLayer (0–31), drawOrder, tags[], and optional parent and state.\n\nType IDs must be registered with ObjectRegistry in the game. State is passed to ISceneSerializable.LoadState.\n\nPreview state uses kind, size [width,height] and seed. Supported preview kinds are shape, ground, building, tree, crate and actor.\n\nCamera position is in world units. Zoom must be positive. See SceneSerializer and EditorMetadata in the Torch API for the complete contract."
        } };
        dialog.Show();
    }
    private void Field(string label, string value, Action<string> commit)
    {
        var row = new Grid { Margin = new(0, 3, 0, 3) };
        row.ColumnDefinitions.Add(new() { Width = new(76) });
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.Children.Add(Text(label, 12, "#A0A6B1"));
        var hint = label switch
        {
            "Type ID" => "Identifier registered with ObjectRegistry.",
            "Tags" => "Comma-separated object tags.",
            "Parent ID" => "Scene object ID. Leave empty for a root object.",
            "Rotation" => "Local rotation in degrees.",
            "Layer" => "Render layer from 0 to 31.",
            _ when label.StartsWith("Position", StringComparison.Ordinal) => "Local position in world units.",
            _ when label.StartsWith("Scale", StringComparison.Ordinal) => "Local scale multiplier.",
            _ => label + " for the selected scene object."
        };
        var input = new TextBox { Text = value, ToolTip = hint };
        Grid.SetColumn(input, 1); row.Children.Add(input); inspector.Children.Add(row);
        var previous = value;
        void Apply()
        {
            if (input.Text == previous) return;
            var next = input.Text;
            try { commit(next); previous = next; Refresh(); }
            catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException or InvalidOperationException or InvalidDataException)
            { input.Text = previous; Status.Text = $"Object {selected} · {label}: {ex.Message}"; }
        }
        input.LostKeyboardFocus += (_, _) => Apply();
        input.KeyDown += (_, e) => { if (e.Key == WpfKey.Enter) { Apply(); e.Handled = true; } };
    }
    private void NumberField(string label, JsonNode? value, Action<double> commit) =>
        Field(label, (value?.ToString() ?? "0"), text =>
        {
            var n = double.Parse(text, CultureInfo.InvariantCulture);
            if (!double.IsFinite(n)) throw new FormatException("Enter a finite number.");
            commit(n);
        });
    private void VectorField(string label, JsonObject obj, int id, string key)
    {
        var v = SceneViewport.Pair(obj[key], key == "scale" ? 1 : 0);
        for (int axis = 0; axis < 2; axis++)
        {
            var a = axis;
            NumberField(label + (axis == 0 ? " X" : " Y"), JsonValue.Create(v[axis]), n =>
            {
                var current = SceneViewport.Pair(document.Find(id)?[key]);
                current[a] = n;
                document.Set(id, key, new JsonArray(current[0], current[1]));
            });
        }
    }
    private void Change(Action action)
    {
        try { action(); Refresh(); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or InvalidDataException) { Status.Text = ex.Message; }
    }
    private void AddObject()
    {
        selected = document.Add("New object", "editor.shape");
        Refresh();
    }
    private void DuplicateObject()
    {
        if (selected is not { } id || document.Find(id) is not { } obj) return;
        var copy = obj.DeepClone().AsObject();
        var next = document.Objects.OfType<JsonObject>().Max(o => o["id"]!.GetValue<int>()) + 1;
        copy["id"] = next; copy["name"] = (copy["name"]?.GetValue<string>() ?? "Object") + " copy";
        var pos = SceneViewport.Pair(copy["position"]); copy["position"] = new JsonArray(pos[0] + 8, pos[1] + 8);
        document.Edit(root => root["objects"]!.AsArray().Add(copy));
        selected = next; Refresh();
    }
    private void DeleteObject()
    {
        if (selected is not { } id) return;
        document.Delete(id); selected = null; Refresh();
    }
    private void SetDocument(SceneDocument doc, string root)
    {
        document = doc; projectRoot = root; selected = doc.Objects.OfType<JsonObject>().FirstOrDefault(o =>
            o["name"]?.GetValue<string>() == "Workshop")?["id"]?.GetValue<int>();
        Viewport.AssetRoot = root; Viewport.Document = doc; Viewport.Frame();
        ProjectLabel.Text = new DirectoryInfo(root).Name;
        Refresh();
        WorkspaceChanged();
    }
    private void LoadScene(string path)
    {
        var full = Path.GetFullPath(path);
        var doc = new SceneDocument(File.ReadAllText(full), full);
        var relative = string.IsNullOrEmpty(projectRoot) ? ".." : Path.GetRelativePath(projectRoot, full);
        var inside = relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathRooted(relative);
        SetDocument(doc, inside ? projectRoot : Path.GetDirectoryName(full)!);
    }
    private bool CanDiscard()
    {
        if (!document.Dirty) return true;
        var result = MessageBox.Show(this, "Save changes to the current scene?", "Torch Studio", MessageBoxButton.YesNoCancel);
        return result == MessageBoxResult.No || result == MessageBoxResult.Yes && SaveDocument();
    }
    private bool SaveDocument()
    {
        var path = document.Path;
        if (path is null)
        {
            var dialog = new SaveFileDialog { Filter = "Torch scene (*.scene.json)|*.scene.json|JSON (*.json)|*.json", InitialDirectory = projectRoot };
            if (dialog.ShowDialog(this) != true) return false;
            path = dialog.FileName;
        }
        try
        {
            if (File.Exists(path) && document.Dirty)
            {
                var disk = new SceneDocument(File.ReadAllText(path), path);
                if (disk.Serialize() != document.SavedSnapshot &&
                    MessageBox.Show(this, "The scene changed on disk. Overwrite it with your edits?", "Scene changed", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                    return false;
            }
            document.Save(path); Refresh(); Status.Text = "Scene saved"; return true;
        }
        catch (IOException ex) { Status.Text = ex.Message; return false; }
    }
    private void OpenScene(object sender, RoutedEventArgs e)
    {
        if (!CanDiscard()) return;
        var dialog = new OpenFileDialog { Filter = "Torch scene (*.scene.json;*.json)|*.scene.json;*.json|All files (*.*)|*.*", InitialDirectory = projectRoot };
        if (dialog.ShowDialog(this) == true)
            try { LoadScene(dialog.FileName); } catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException or InvalidOperationException)
            { MessageBox.Show(this, ex.Message, "Cannot open scene"); }
    }
    private void SaveScene(object sender, RoutedEventArgs e) => SaveDocument();
    private void Undo(object sender, RoutedEventArgs e) { document.Undo(); Refresh(); }
    private void Redo(object sender, RoutedEventArgs e) { document.Redo(); Refresh(); }
    private void ChooseTool(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) Viewport.Tool = b.Tag?.ToString() ?? "Select";
        UpdateToolButtons();
        Viewport.InvalidateVisual(); ViewportStatus.Text = "2D  ·  " + Viewport.Tool;
    }
    private void UpdateToolButtons()
    {
        foreach (var button in ToolButtons.Children.OfType<Button>())
        {
            button.Background = button.Tag?.ToString() == Viewport.Tool ? Color("#4A3631") : System.Windows.Media.Brushes.Transparent;
            button.Foreground = button.Tag?.ToString() == Viewport.Tool ? Color("#FFB29A") : Brush("Text");
        }
    }
    private void FrameScene(object sender, RoutedEventArgs e) => Viewport.Frame();
    private void ViewportOption(object sender, RoutedEventArgs e)
    {
        if (Viewport is null) return;
        Viewport.ShowGrid = GridToggle.IsChecked == true; Viewport.InvalidateVisual();
    }
    private void OverlayMenu(object sender, RoutedEventArgs e) => Popup(sender,
        new[] { "Normal", "Collision", "Navigation", "Frustums", "Lighting", "Overdraw", "Input" },
        choice => { Viewport.Overlay = choice; Viewport.InvalidateVisual(); });
    private static void Popup(object sender, IEnumerable<string> choices, Action<string> action)
    {
        if (sender is not FrameworkElement element) return;
        var menu = new ContextMenu { PlacementTarget = element };
        foreach (var choice in choices)
        {
            var item = new MenuItem { Header = choice };
            item.Click += (_, _) => action(choice);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
    private void ProjectMenu(object sender, RoutedEventArgs e) => Popup(sender, ["Open scene", "Save scene", "New scene", "Open project folder"], choice =>
    {
        if (choice == "Open scene") OpenScene(sender, e);
        else if (choice == "Save scene") SaveDocument();
        else if (choice == "New scene" && CanDiscard()) SetDocument(SceneDocument.Create(), projectRoot);
        else if (choice == "Open project folder") OpenProjectFolder();
    });
    private void EditMenu(object sender, RoutedEventArgs e) => Popup(sender, ["Undo", "Redo", "Add object", "Duplicate object", "Delete object"], choice =>
    {
        if (choice == "Undo") { document.Undo(); Refresh(); }
        else if (choice == "Redo") { document.Redo(); Refresh(); }
        else if (choice == "Add object") AddObject();
        else if (choice == "Duplicate object") DuplicateObject();
        else DeleteObject();
    });
    private void ViewMenu(object sender, RoutedEventArgs e) => Popup(sender, ["Frame scene", "Overview", "Close", "Default layout"], choice =>
    {
        if (choice == "Default layout") ResetLayout();
        else if (choice == "Frame scene") Viewport.Frame();
        else Viewport.Preset(choice);
    });
    private void ToolsMenu(object sender, RoutedEventArgs e) => Popup(sender, ["Assets", "Scripts", "Tile map", "Timeline", "State machine", "UI layout", "Shader", "Audio mixer", "Console", "Profiler"], OpenTool);
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == WpfKey.S)
            {
                if (workTabs.SelectedContent is AuthoringEditor editor) editor.Save(); else SaveDocument();
                e.Handled = true;
            }
            else if (e.Key == WpfKey.O) { OpenScene(sender, e); e.Handled = true; }
            else if (e.Key == WpfKey.Z && Keyboard.FocusedElement is not TextBox) { document.Undo(); Refresh(); e.Handled = true; }
            else if (e.Key == WpfKey.Y && Keyboard.FocusedElement is not TextBox) { document.Redo(); Refresh(); e.Handled = true; }
            else if (e.Key == WpfKey.D && Keyboard.FocusedElement is not TextBox) { DuplicateObject(); e.Handled = true; }
        }
        if (Keyboard.FocusedElement is TextBox or System.Windows.Documents.Run || Keyboard.FocusedElement is RichTextBox) return;
        if (e.Key == WpfKey.Delete) { DeleteObject(); e.Handled = true; }
        else if (e.Key == WpfKey.F) { Viewport.Frame(Keyboard.Modifiers == ModifierKeys.Shift); e.Handled = true; }
        else if (e.Key is WpfKey.Q or WpfKey.W or WpfKey.E or WpfKey.R)
        {
            Viewport.Tool = e.Key switch { WpfKey.Q => "Select", WpfKey.W => "Move", WpfKey.E => "Rotate", _ => "Scale" };
            UpdateToolButtons(); Viewport.InvalidateVisual(); e.Handled = true;
        }
    }
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!CanDiscard()) e.Cancel = true;
        else
        {
            foreach (var editor in editors.Values.Where(v => v.Dirty))
            {
                var result = MessageBox.Show(this, "Save changes to " + Path.GetFileName(editor.FilePath) + "?", "Close Torch Studio", MessageBoxButton.YesNoCancel);
                if (result == MessageBoxResult.Cancel || result == MessageBoxResult.Yes && !editor.Save()) { e.Cancel = true; return; }
            }
            ShutdownWorkspace();
        }
    }
}
