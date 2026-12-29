using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Torch.Editor.Core;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

internal sealed partial class AuthoringEditor : DockPanel
{
    private readonly string path;
    private readonly string kind;
    private readonly TextBox raw = new()
    {
        AcceptsReturn = true, AcceptsTab = true, FontFamily = new("Cascadia Mono, Consolas"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        TextWrapping = TextWrapping.NoWrap
    };
    private readonly ContentControl visual = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly CodeSurface? code;
    private string diskText="";
    private string baseline="";
    private bool syncing;
    private JsonObject? root;
    public event Action<string>? Message;
    public bool Dirty => mediaDirty || Value != baseline;
    public string FilePath => path;
    public CodeSurface? Code => code;
    public event Action<string, int>? CodeAction;
    private string Value => code?.TextValue ?? raw.Text;

    public AuthoringEditor(string path, string kind, Action<string> openExternal, string projectRoot)
    {
        this.path = path; this.kind = kind;
        this.projectRoot=projectRoot;
        if(kind is "Image" or "Audio")
        {
            mediaStamp=File.GetLastWriteTimeUtc(path);
            Children.Add(kind=="Image"?SpriteView():SoundView()); return;
        }
        diskText = File.ReadAllText(path);
        baseline = diskText;
        var bar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new(6, 3, 6, 3) };
        bar.Children.Add(IconLabel(Path.GetFileName(path)+"    ",kind switch { "Script"=>"script","Shader"=>"shader","Tileset"=>"grid",_=>"scene" }));
        bar.Children.Add(Button("Save file", () => Save(), false));
        bar.Children.Add(Button("Open in IDE", () => openExternal(path)));
        bar.Children.Add(Button("Reload", Reload));
        DockPanel.SetDock(bar, Dock.Top); Children.Add(bar);
        if (kind is "Script" or "Shader")
        {
            code = new CodeSurface(diskText,kind=="Script");
            baseline = code.TextValue;
            code.Edited += () => Message?.Invoke("Modified: " + Path.GetFileName(path));
            if (kind == "Script") code.ActionRequested += (action, position) => CodeAction?.Invoke(action, position);
            Children.Add(code);
        }
        else
        {
            raw.Text = diskText;
            raw.TextChanged += (_, _) => { if (!syncing) Message?.Invoke("Modified: " + Path.GetFileName(path)); };
            var tabs = new TabControl();
            tabs.Items.Add(new TabItem { Header = kind, Content = visual });
            tabs.Items.Add(new TabItem { Header = "JSON", Content = raw });
            tabs.SelectionChanged += (_, e) =>
            {
                if (e.Source == tabs && tabs.SelectedIndex == 0) Rebuild();
            };
            Children.Add(tabs); Rebuild();
        }
    }

    public bool Save()
    {
        try
        {
            if(kind is "Image" or "Audio") return SaveMedia();
            if (File.Exists(path) && File.ReadAllText(path) != diskText)
            {
                if (MessageBox.Show("The file changed on disk. Overwrite it with your edits?", "File changed", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return false;
            }
            if (kind is not ("Script" or "Shader")) Validate(Parse());
            AtomicFile.Write(path, Value);
            diskText = Value;
            baseline = Value;
            Message?.Invoke("Saved: " + Path.GetFileName(path)); return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or JsonException or InvalidOperationException or ArgumentException)
        { Message?.Invoke("Cannot save " + Path.GetFileName(path) + ": " + ex.Message); return false; }
    }
    private void Reload()
    {
        if (Dirty && MessageBox.Show("Discard local edits and reload from disk?", "Reload file", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try
        {
            diskText = File.ReadAllText(path);
            if (code is not null) code.SetText(diskText);
            else { raw.Text = diskText; Rebuild(); }
            baseline = Value;
            Message?.Invoke("Reloaded: " + Path.GetFileName(path));
        }
        catch (IOException ex) { Message?.Invoke(ex.Message); }
    }
    public void CheckExternal()
    {
        if (!File.Exists(path) || kind is "Audio" or "Image") return;
        try
        {
            var current = File.ReadAllText(path);
            if (current == diskText) return;
            if (Dirty) { Message?.Invoke("External change conflicts with edits: " + Path.GetFileName(path)); return; }
            diskText = current;
            if (code is not null) code.SetText(current);
            else { raw.Text = current; Rebuild(); }
            baseline = Value;
            Message?.Invoke("Synced external changes: " + Path.GetFileName(path));
        }
        catch (IOException ex) { Message?.Invoke(ex.Message); }
    }
    private JsonObject Parse() => JsonNode.Parse(raw.Text) as JsonObject ?? throw new InvalidDataException("Expected a JSON object.");
    private static string Key(JsonObject obj, string name) =>
        obj.Select(p => p.Key).FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? name;
    private static double Number(JsonObject obj, string name, double fallback = 0) =>
        double.TryParse(obj[Key(obj, name)]?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : fallback;
    private static JsonArray Array(JsonObject obj, string name)
    {
        var key = Key(obj, name);
        if (obj[key] is JsonArray array) return array;
        var created = new JsonArray(); obj[key] = created; return created;
    }
    private static string String(JsonObject obj, string name, string fallback = "") => obj[Key(obj, name)]?.ToString() ?? fallback;
    private void Validate(JsonObject obj)
    {
        if(kind is "Object" or "Tileset")
        {
            if(kind=="Object" && string.IsNullOrWhiteSpace(String(obj,"type"))) throw new InvalidDataException("A registered object type is required.");
            if(kind=="Tileset" && (Number(obj,"tileSize")<1 || string.IsNullOrWhiteSpace(String(obj,"texture")))) throw new InvalidDataException("Choose a sprite and a positive tile size.");
        }
        if (kind == "Tile map")
        {
            var w = (int)Number(obj, "width"); var h = (int)Number(obj, "height");
            if (w <= 0 || h <= 0 || (long)w * h != Array(obj, "tiles").Count || Number(obj, "tileSize") <= 0)
                throw new InvalidDataException("Tile dimensions and tile count must agree.");
        }
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(obj.ToJsonString()));
        if (kind == "Timeline") _ = Torch.Cinematics.TimelineAsset.Load(stream);
        if (kind == "State machine") _ = Torch.Tooling.StateGraphAsset.Load(stream);
        if (kind == "UI layout") _ = Torch.Tooling.UiLayoutAsset.Load(stream);
        if (kind == "Audio mixer") _ = Torch.Tooling.AudioMixAsset.Load(stream);
    }
    private void Rebuild()
    {
        try
        {
            root = Parse(); Validate(root);
            visual.Content = kind switch
            {
                "Object" or "Tileset" => DefinitionView(root),
                "Tile map" => TileView(root),
                "Timeline" => TimelineView(root),
                "State machine" => StateView(root),
                "UI layout" => LayoutView(root),
                "Audio mixer" => MixerView(root),
                _ => StructureView(root)
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or InvalidOperationException or ArgumentException or FormatException)
        { visual.Content = Text("Invalid JSON: " + ex.Message, 13, "#F19A80"); }
    }
    private void Publish()
    {
        if (root is null) return;
        syncing = true;
        raw.Text = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        syncing = false;
        Message?.Invoke("Modified: " + Path.GetFileName(path));
    }
    private FrameworkElement TileView(JsonObject obj)
    {
        var panel = new DockPanel { Margin = new(8) };
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        tools.Children.Add(Text("Tile ID  "));
        var brush = new TextBox { Text = "1", Width = 50 }; tools.Children.Add(brush);
        string[] colors=["#272F3A","#619264","#7BAFC8","#BC9866","#A37153","#A58BBF","#CF7767","#B9BA91"];
        foreach(var n in Enumerable.Range(0,colors.Length))
        {
            var swatch=Button(n==0?"Erase":n.ToString(),()=>brush.Text=n.ToString(),false);
            swatch.Background=Color(colors[n]); tools.Children.Add(swatch);
        }
        DockPanel.SetDock(tools, Dock.Top); panel.Children.Add(tools);
        int w = (int)Number(obj, "width"), h = (int)Number(obj, "height");
        if ((long)w * h > 16384) throw new InvalidDataException("Use JSON for maps larger than 16,384 cells.");
        var tiles = Array(obj, "tiles");
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = w, Rows = h, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        for (int i = 0; i < tiles.Count; i++)
        {
            var index = i;
            var cell = new Button { Width = 24, Height = 24, Padding = new(0), Margin = new(0), Content = tiles[i]?.ToString(),
                Background = Color(colors[Math.Max(0,tiles[i]?.GetValue<int>()??0)%colors.Length]), ToolTip = $"{i % w}, {i / w}" };
            void Paint()
            {
                if (!int.TryParse(brush.Text, out var id) || id < 0) return;
                tiles[index] = id; cell.Content = id.ToString();
                cell.Background = Color(colors[id%colors.Length]); Publish();
            }
            cell.PreviewMouseLeftButtonDown += (_, e) => { Paint(); e.Handled=true; };
            cell.PreviewMouseRightButtonDown += (_,e)=>{brush.Text=cell.Content?.ToString()??"0";e.Handled=true;};
            cell.MouseEnter += (_, _) => { if (Mouse.LeftButton == MouseButtonState.Pressed) Paint(); };
            grid.Children.Add(cell);
        }
        panel.Children.Add(new ScrollViewer { Content = grid, Margin = new(0, 8, 0, 0), HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        return panel;
    }
    private FrameworkElement TimelineView(JsonObject obj)
    {
        var panel = new DockPanel { Margin = new(8) };
        var list = new StackPanel();
        var duration = new TextBox { Width = 65, Text = Number(obj, "duration", 1).ToString(CultureInfo.InvariantCulture), Margin = new(4) };
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(Text("Duration (s)")); header.Children.Add(duration);
        header.Children.Add(Button("Apply duration", () =>
        {
            if (double.TryParse(duration.Text, CultureInfo.InvariantCulture, out var n) && n > 0) { obj[Key(obj, "duration")] = n; Publish(); }
        }));
        DockPanel.SetDock(header, Dock.Top); panel.Children.Add(header);
        var tracks = Array(obj, "tracks");
        foreach (var track in tracks.OfType<JsonObject>())
        {
            var binding=new TextBox { Text=String(track,"binding","Track"),Margin=new(0,10,0,4),ToolTip="Target binding" };
            binding.LostKeyboardFocus+=(_,_)=>{track[Key(track,"binding")]=binding.Text;Publish();}; list.Children.Add(binding);
            var rail=new Canvas { Height=32,Background=Color("#181E27"),Margin=new(0,0,0,5) };
            void DrawKeys()
            {
                rail.Children.Clear();
                var span=Math.Max(.001,Number(obj,"duration",1));
                foreach(var k in Array(track,"keys").OfType<JsonObject>())
                {
                    var marker=new Border { Background=Brush("Accent"),Width=10,Height=10,RenderTransform=new RotateTransform(45,5,5),ToolTip=String(k,"time")+" s",Cursor=Cursors.SizeWE };
                    Canvas.SetLeft(marker,Math.Max(0,rail.ActualWidth-10)*Number(k,"time")/span); Canvas.SetTop(marker,11);
                    marker.MouseLeftButtonDown+=(_,_)=>marker.CaptureMouse();
                    marker.MouseMove+=(_,e)=>{if(marker.IsMouseCaptured) Canvas.SetLeft(marker,Math.Clamp(e.GetPosition(rail).X-5,0,Math.Max(1,rail.ActualWidth-10)));};
                    marker.MouseLeftButtonUp+=(_,_)=>{
                        marker.ReleaseMouseCapture();
                        k[Key(k,"time")]=Math.Round(Canvas.GetLeft(marker)*span/Math.Max(1,rail.ActualWidth-10),3);
                        var keys=Array(track,"keys"); var sorted=keys.OfType<JsonObject>().OrderBy(x=>Number(x,"time")).ToArray();
                        keys.Clear(); foreach(var item in sorted) keys.Add(item);
                        Publish();Rebuild();
                    };
                    rail.Children.Add(marker);
                }
            }
            rail.SizeChanged+=(_,_)=>DrawKeys(); list.Children.Add(rail);
            foreach (var key in Array(track, "keys").OfType<JsonObject>())
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var field in new[] { "time", "x", "y" })
                {
                    row.Children.Add(Text(" " + field + " ", 11, "#A0A6B1"));
                    var input = new TextBox { Width = 55, Text = String(key, field, "0"), Margin = new(2) };
                    input.LostKeyboardFocus += (_, _) =>
                    {
                        if (double.TryParse(input.Text, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n))
                        { key[Key(key, field)] = n; Publish(); }
                    };
                    row.Children.Add(input);
                }
                row.Children.Add(Button("Remove", () => { Array(track, "keys").Remove(key); Publish(); Rebuild(); }));
                list.Children.Add(row);
            }
            list.Children.Add(Button("Add key", () =>
            {
                var keys = Array(track, "keys");
                var used = keys.OfType<JsonObject>().Select(k => Number(k, "time")).ToHashSet();
                var duration = Number(obj, "duration", 1);
                var time = Enumerable.Range(1, 1000).Select(i => duration * i / 1000).FirstOrDefault(t => !used.Contains(t));
                keys.Add(new JsonObject { ["time"] = time, ["x"] = 0, ["y"] = 0, ["easing"] = "Linear" });
                Publish(); Rebuild();
            }));
        }
        list.Children.Add(Button("Add track", () =>
        {
            tracks.Add(new JsonObject { ["binding"] = "Track" + tracks.Count, ["kind"] = "Float",
                ["keys"] = new JsonArray(new JsonObject { ["time"] = 0, ["x"] = 0, ["easing"] = "Linear" }) });
            Publish(); Rebuild();
        }));
        panel.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        return panel;
    }
    private FrameworkElement MixerView(JsonObject obj)
    {
        var stack = Stack();
        foreach (var bus in Array(obj, "buses").OfType<JsonObject>())
        {
            Section(stack, String(bus, "name", "Bus"));
            var mute = new CheckBox { Content = "Mute", IsChecked = String(bus, "muted").Equals("true", StringComparison.OrdinalIgnoreCase) };
            mute.Click += (_, _) => { bus[Key(bus, "muted")] = mute.IsChecked == true; Publish(); };
            stack.Children.Add(mute);
            var slider = new Slider { Minimum = 0, Maximum = 1, Value = Math.Clamp(Number(bus, "volume", 1), 0, 1),
                TickFrequency = .05, IsSnapToTickEnabled = true, Margin = new(0, 4, 0, 8) };
            slider.ValueChanged += (_, _) => { bus[Key(bus, "volume")] = slider.Value; Publish(); };
            var level=Text($"{slider.Value:P0}",12,"#8ACDBC"); slider.ValueChanged+=(_,_)=>level.Text=$"{slider.Value:P0}";
            stack.Children.Add(level); stack.Children.Add(slider);
        }
        stack.Children.Add(Button("Add bus", () =>
        {
            var buses = Array(obj, "buses");
            buses.Add(new JsonObject { ["name"] = "Bus" + buses.Count, ["volume"] = 1, ["parent"] = "Master" });
            Publish(); Rebuild();
        }));
        return new ScrollViewer { Content = stack };
    }
    private FrameworkElement StateView(JsonObject obj)
    {
        var stack = Stack();
        var states = Array(obj, "states");
        var transitions = Array(obj, "transitions");
        Section(stack,"STATE FLOW");
        var flow=new WrapPanel();
        foreach(var t in transitions.OfType<JsonObject>())
        {
            var route=IconLabel(String(t,"from")+"   →   "+String(t,"to"),"runtime");
            flow.Children.Add(new Border { Background=Brush("Raised"),Padding=new(10,6,10,6),Margin=new(2),CornerRadius=new(5),Child=route,ToolTip=String(t,"condition") });
        }
        stack.Children.Add(flow);
        Section(stack, "STATES");
        var initial = new ComboBox { ItemsSource = states.Select(s => s?.ToString() ?? "").ToArray(),
            SelectedItem = String(obj, "initial"), Margin = new(0, 3, 0, 6) };
        initial.SelectionChanged += (_, _) => { if (initial.SelectedItem is string s) { obj[Key(obj, "initial")] = s; Publish(); } };
        stack.Children.Add(Text("Initial state")); stack.Children.Add(initial);
        foreach (var node in states.ToArray())
        {
            var old = node?.ToString() ?? "";
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var input = new TextBox { Text = old, Width = 130, Margin = new(2) };
            input.LostKeyboardFocus += (_, _) =>
            {
                var name = input.Text.Trim();
                if (name.Length == 0 || name == old || states.Any(s => s?.ToString() == name)) return;
                var index = states.IndexOf(node);
                if (index < 0) return;
                states[index] = name;
                if (String(obj, "initial") == old) obj[Key(obj, "initial")] = name;
                foreach (var transition in transitions.OfType<JsonObject>())
                    foreach (var field in new[] { "from", "to" })
                        if (String(transition, field) == old) transition[Key(transition, field)] = name;
                Publish(); Dispatcher.BeginInvoke(Rebuild);
            };
            row.Children.Add(input);
            row.Children.Add(Button("Remove", () =>
            {
                if (states.Count <= 1) return;
                states.Remove(node);
                for (int i = transitions.Count - 1; i >= 0; i--)
                    if (transitions[i] is JsonObject t && (String(t, "from") == old || String(t, "to") == old)) transitions.RemoveAt(i);
                if (String(obj, "initial") == old) obj[Key(obj, "initial")] = states[0]?.ToString();
                Publish(); Rebuild();
            }));
            stack.Children.Add(row);
        }
        stack.Children.Add(Button("Add state", () =>
        {
            var n = states.Count;
            while (states.Any(s => s?.ToString() == "State" + n)) n++;
            states.Add("State" + n); Publish(); Rebuild();
        }));
        Section(stack, "TRANSITIONS");
        var names = states.Select(s => s?.ToString() ?? "").ToArray();
        foreach (var transition in transitions.OfType<JsonObject>())
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var field in new[] { "from", "to" })
            {
                var select = new ComboBox { ItemsSource = names, SelectedItem = String(transition, field), Width = 90, Margin = new(2) };
                select.SelectionChanged += (_, _) => { if (select.SelectedItem is string s) { transition[Key(transition, field)] = s; Publish(); } };
                row.Children.Add(select);
            }
            var condition = new TextBox { Text = String(transition, "condition"), Width = 100, Margin = new(2), ToolTip = "Condition binding" };
            condition.LostKeyboardFocus += (_, _) => { transition[Key(transition, "condition")] = condition.Text; Publish(); };
            row.Children.Add(condition);
            row.Children.Add(Button("Remove", () => { transitions.Remove(transition); Publish(); Rebuild(); }));
            stack.Children.Add(row);
        }
        stack.Children.Add(Button("Add transition", () =>
        {
            if (names.Length == 0) return;
            transitions.Add(new JsonObject { ["from"] = names[0], ["to"] = names[^1], ["condition"] = "Condition" });
            Publish(); Rebuild();
        }));
        return new ScrollViewer { Content = stack, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
    private FrameworkElement LayoutView(JsonObject obj)
    {
        var panel = new DockPanel();
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        var snap=new CheckBox { Content="8 px grid",IsChecked=true,Margin=new(8) }; tools.Children.Add(snap);
        foreach (var type in new[] { "Label", "Button", "Panel" })
            tools.Children.Add(Button("Add " + type, () =>
            {
                var elements = Array(obj, "elements");
                var n = elements.Count;
                while (elements.OfType<JsonObject>().Any(e => String(e, "name") == type + n)) n++;
                elements.Add(new JsonObject { ["name"] = type + n, ["type"] = type, ["x"] = 24, ["y"] = 24,
                    ["width"] = 120, ["height"] = 36, ["text"] = type });
                Publish(); Rebuild();
            }));
        DockPanel.SetDock(tools, Dock.Top); panel.Children.Add(tools);
        var canvas = new Canvas { Width = Math.Min(1200, Number(obj, "width", 960)), Height = Math.Min(800, Number(obj, "height", 540)),
            Background = Color("#292E36"), ClipToBounds = true };
        foreach (var element in Array(obj, "elements").OfType<JsonObject>())
        {
            var box = new Border { Width = Math.Max(20, Number(element, "width", 100)), Height = Math.Max(18, Number(element, "height", 30)),
                Background = Color("#465769"), BorderBrush = Color("#92ABC5"), BorderThickness = new(1),
                Child = Text(String(element, "text", String(element, "name", "Element")), 12) };
            Canvas.SetLeft(box, Number(element, "x")); Canvas.SetTop(box, Number(element, "y")); canvas.Children.Add(box);
            Point start = new(); double x = 0, y = 0; bool held = false;
            box.MouseLeftButtonDown += (_, e) =>
            {
                start = e.GetPosition(canvas); x = Canvas.GetLeft(box); y = Canvas.GetTop(box); held = true; box.CaptureMouse(); e.Handled = true;
            };
            box.MouseMove += (_, e) =>
            {
                if (!held) return;
                var p=e.GetPosition(canvas);
                double Grid(double v)=>snap.IsChecked==true?Math.Round(v/8)*8:v;
                Canvas.SetLeft(box,Math.Clamp(Grid(x+p.X-start.X),0,Math.Max(0,canvas.Width-box.Width)));
                Canvas.SetTop(box,Math.Clamp(Grid(y+p.Y-start.Y),0,Math.Max(0,canvas.Height-box.Height)));
            };
            box.MouseLeftButtonUp += (_, _) =>
            {
                if (!held) return;
                held = false; box.ReleaseMouseCapture();
                element[Key(element, "x")] = Canvas.GetLeft(box); element[Key(element, "y")] = Canvas.GetTop(box); Publish();
            };
            var menu = new ContextMenu();
            var edit = new MenuItem { Header = "Edit element" };
            edit.Click += (_, _) => EditElement(element);
            var remove = new MenuItem { Header = "Remove element" };
            remove.Click += (_, _) => { Array(obj, "elements").Remove(element); Publish(); Rebuild(); };
            menu.Items.Add(edit); menu.Items.Add(remove); box.ContextMenu = menu;
        }
        panel.Children.Add(new ScrollViewer { Content = canvas, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        return panel;
    }
    private void EditElement(JsonObject element)
    {
        var dialog = new Window { Title = "Edit UI element", Width = 380, Height = 340, Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var stack = Stack();
        var inputs = new Dictionary<string, TextBox>();
        foreach (var field in new[] { "name", "type", "text", "x", "y", "width", "height" })
        {
            var row = new DockPanel { Margin = new(0, 2, 0, 2) };
            var label = Text(field, 12, "#A0A6B1"); label.Width = 65; row.Children.Add(label);
            var input = new TextBox { Text = String(element, field) }; row.Children.Add(input); inputs[field] = input; stack.Children.Add(row);
        }
        stack.Children.Add(Button("Apply", () =>
        {
            if (inputs["type"].Text is not ("Label" or "Button" or "Panel")) return;
            var numbers = new Dictionary<string, double>();
            foreach (var field in new[] { "x", "y", "width", "height" })
                if (!double.TryParse(inputs[field].Text, CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n) ||
                    field is "width" or "height" && n <= 0) return;
                else numbers[field] = n;
            foreach (var field in new[] { "name", "type", "text" }) element[Key(element, field)] = inputs[field].Text;
            foreach (var (field, n) in numbers) element[Key(element, field)] = n;
            Publish(); dialog.Close(); Rebuild();
        }, false));
        dialog.Content = stack; dialog.ShowDialog();
    }
    private FrameworkElement StructureView(JsonObject obj)
    {
        var tree = new TreeView { Background = Color("#202328"), Foreground = Color("#DDE1E8"), BorderThickness = new(0) };
        var panel = new DockPanel { Margin = new(8) };
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        tools.Children.Add(Button("Edit value", () =>
        {
            if (tree.SelectedItem is not TreeViewItem item || item.Tag is not (JsonNode parent, string key)) return;
            var current = parent is JsonObject o ? o[key] : parent.AsArray()[int.Parse(key, CultureInfo.InvariantCulture)];
            var dialog = new Window { Title = "Edit " + key, Width = 440, Height = 240, Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var stack = Stack(); var input = new TextBox { Text = current?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? "null",
                AcceptsReturn = true, Height = 125, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            stack.Children.Add(input);
            stack.Children.Add(Button("Apply", () =>
            {
                try
                {
                    var value = JsonNode.Parse(input.Text);
                    if (parent is JsonObject p) p[key] = value; else parent.AsArray()[int.Parse(key, CultureInfo.InvariantCulture)] = value;
                    Publish(); dialog.Close(); Rebuild();
                }
                catch (JsonException ex) { MessageBox.Show(dialog, ex.Message); }
            }, false));
            dialog.Content = stack; dialog.ShowDialog();
        }, false));
        DockPanel.SetDock(tools, Dock.Top); panel.Children.Add(tools);
        void Fill(ItemsControl target, JsonNode parent)
        {
            IEnumerable<(string Key, JsonNode? Value)> pairs = parent is JsonObject o
                ? o.Select(p => (p.Key, p.Value)) : parent.AsArray().Select((v, i) => (i.ToString(CultureInfo.InvariantCulture), v));
            foreach (var (key, value) in pairs)
            {
                var item = new TreeViewItem { Header = key + (value is JsonObject or JsonArray ? "" : "  ·  " + (value?.ToJsonString() ?? "null")),
                    Tag = (parent, key), IsExpanded = parent == obj };
                if (value is JsonObject or JsonArray) Fill(item, value);
                target.Items.Add(item);
            }
        }
        Fill(tree, obj); panel.Children.Add(tree); return panel;
    }
}
