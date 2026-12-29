global using Avalonia;
global using Avalonia.Controls;
global using Avalonia.Layout;
global using Avalonia.Input;
global using Avalonia.Media;
global using Avalonia.Threading;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using Torch.Editor.Core;
global using static Studio.Ui;
global using Orientation = Avalonia.Layout.Orientation;
global using Bitmap = Avalonia.Media.Imaging.Bitmap;
using Avalonia.Markup.Xaml;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Controls.Shapes;
using System.Globalization;
namespace Studio;

public partial class App : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args is ["--play", var file]) { Torch.Editor.CourtyardRuntime.Run(file); return; }
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args);
    }
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        DataTemplates.Add(new FuncDataTemplate<Page>((page, _) => page.Body));
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime life) life.MainWindow = new Shell(life.Args?.FirstOrDefault());
        base.OnFrameworkInitializationCompleted();
    }
}

static class Ui
{
    private static readonly Dictionary<string, string> Paths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["scene"] = "M12,2 L21,7 L21,17 L12,22 L3,17 L3,7 Z M3,7 L12,12 L21,7 M12,12 L12,22",
        ["tree"] = "M5,3 L5,18 L10,18 M5,8 L10,8 M10,5 L19,5 L19,11 L10,11 Z M10,15 L19,15 L19,21 L10,21 Z",
        ["inspector"] = "M4,5 L20,5 M4,12 L20,12 M4,19 L20,19 M8,3 L8,7 M15,10 L15,14 M10,17 L10,21",
        ["folder"] = "M3,6 L9,6 L11,8 L21,8 L21,19 L3,19 Z",
        ["assets"] = "M3,4 L10,4 L10,11 L3,11 Z M14,4 L21,4 L21,11 L14,11 Z M3,15 L10,15 L10,22 L3,22 Z M14,15 L21,15 L21,22 L14,22 Z",
        ["script"] = "M6,2 L15,2 L20,7 L20,22 L6,22 Z M15,2 L15,7 L20,7 M9,12 L16,12 M9,16 L16,16",
        ["image"] = "M3,4 L21,4 L21,20 L3,20 Z M3,17 L9,11 L13,15 L16,12 L21,17 M8,7 L10,7 L10,9 L8,9 Z",
        ["sound"] = "M3,9 L7,9 L12,4 L12,20 L7,15 L3,15 Z M15,8 Q21,12 15,16 M18,5 Q26,12 18,19",
        ["shader"] = "M12,2 L21,7 L21,17 L12,22 L3,17 L3,7 Z M3,7 L21,17 M21,7 L3,17 M12,2 L12,22",
        ["console"] = "M3,5 L21,5 L21,19 L3,19 Z M6,9 L10,12 L6,15 M12,15 L17,15",
        ["profiler"] = "M3,19 L21,19 M5,16 L5,12 M10,16 L10,7 M15,16 L15,10 M20,16 L20,4",
        ["runtime"] = "M3,12 L7,12 L10,5 L14,19 L17,12 L21,12",
        ["open"] = "M3,18 L3,6 L9,6 L11,8 L19,8 L19,11 M3,19 L6,11 L22,11 L19,19 Z",
        ["save"] = "M4,3 L17,3 L21,7 L21,21 L3,21 L3,3 Z M7,3 L7,9 L16,9 L16,3 M7,21 L7,14 L17,14 L17,21",
        ["undo"] = "M9,5 L3,11 L9,16 M3,11 L14,11 Q21,11 21,19",
        ["redo"] = "M15,5 L21,11 L15,16 M21,11 L10,11 Q3,11 3,19",
        ["run"] = "M7,4 L20,12 L7,20 Z",
        ["stop"] = "M5,5 L19,5 L19,19 L5,19 Z",
        ["build"] = "M4,8 L12,3 L20,8 L20,17 L12,22 L4,17 Z M4,8 L12,13 L20,8 M12,13 L12,22",
        ["select"] = "M5,3 L19,13 L13,14 L16,20 L13,22 L10,15 L5,19 Z",
        ["move"] = "M12,2 L12,22 M2,12 L22,12 M9,5 L12,2 L15,5 M9,19 L12,22 L15,19 M5,9 L2,12 L5,15 M19,9 L22,12 L19,15",
        ["rotate"] = "M20,9 Q17,3 11,4 Q4,5 4,12 Q4,20 12,20 Q17,20 20,16 M16,9 L21,9 L21,4",
        ["scale"] = "M4,4 L11,4 M4,4 L4,11 M20,20 L13,20 M20,20 L20,13 M4,4 L20,20",
        ["frame"] = "M3,9 L3,3 L9,3 M15,3 L21,3 L21,9 M21,15 L21,21 L15,21 M9,21 L3,21 L3,15 M9,9 L15,9 L15,15 L9,15 Z",
        ["grid"] = "M3,3 L21,3 L21,21 L3,21 Z M9,3 L9,21 M15,3 L15,21 M3,9 L21,9 M3,15 L21,15",
        ["snap"] = "M4,4 L9,4 L9,13 Q12,18 15,13 L15,4 L20,4 L20,14 Q19,22 12,22 Q5,22 4,14 Z M4,9 L9,9 M15,9 L20,9",
        ["layers"] = "M12,3 L22,8 L12,13 L2,8 Z M3,12 L12,17 L21,12 M3,16 L12,21 L21,16",
        ["search"] = "M16,10 Q16,16 10,16 Q4,16 4,10 Q4,4 10,4 Q16,4 16,10 Z M15,15 L21,21",
        ["plus"] = "M12,4 L12,20 M4,12 L20,12",
        ["down"] = "M6,9 L12,15 L18,9",
        ["right"] = "M9,6 L15,12 L9,18",
        ["refresh"] = "M20,9 Q18,3 12,3 Q5,3 3,9 M3,15 Q5,21 12,21 Q19,21 21,15 M16,9 L21,9 L21,4 M8,15 L3,15 L3,20",
        ["import"] = "M12,3 L12,15 M7,10 L12,15 L17,10 M4,16 L4,21 L20,21 L20,16",
        ["duplicate"] = "M8,8 L21,8 L21,21 L8,21 Z M3,16 L3,3 L16,3",
        ["delete"] = "M4,6 L20,6 M9,6 L9,3 L15,3 L15,6 M6,6 L7,21 L17,21 L18,6 M10,10 L10,17 M14,10 L14,17"
        ,
        ["eye"] = "M2,12 Q12,-2 22,12 Q12,26 2,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12",
        ["pen"] = "M4,16 L16,4 L20,8 L8,20 L3,21 Z M14,6 L18,10",
        ["erase"] = "M3,14 L14,3 L21,10 L11,20 L9,20 Z M8,9 L16,17 M10,20 L22,20",
        ["fill"] = "M3,12 L12,3 L21,12 L12,21 Z M3,12 L21,12 M6,2 L13,9",
        ["close"] = "M5,5 L19,19 M19,5 L5,19",
        ["minus"] = "M4,12 L20,12",
        ["line"] = "M4,20 L20,4",
        ["circle"] = "M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12",
        ["hand"] = "M7,12 V5 Q9,2 10,5 V11 V3 Q12,0 13,3 V11 V4 Q15,1 16,4 V12 V7 Q19,4 19,7 V16 L16,21 H9 L3,12 Q3,9 7,12"
    };



    public const string Panel = "#171724", Bar = "#212033", Muted = "#A9A7C2", Accent = "#B49AFF", Line = "#35344B";
    public static SolidColorBrush B(string hex) => new(Color.Parse(hex));
    public static TextBlock T(string s, int size = 13, string color = "#EDECF9", bool bold = false) => new() { Text = s, FontSize = size, Foreground = B(color), FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    public static Control I(string name, string color = "#DDD9EF", int size = 17) => new Viewbox { Width = size, Height = size, Child = new Canvas { Width = 24, Height = 24, Children = { new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(Paths.GetValueOrDefault(name, Paths["scene"])), Stroke = B(color), StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round } } } };
    public static StackPanel H(params Control[] c) => Stack(Orientation.Horizontal, c);
    public static StackPanel V(params Control[] c) => Stack(Orientation.Vertical, c);
    static StackPanel Stack(Orientation o, Control[] c) { var p = new StackPanel { Orientation = o, Spacing = 5 }; foreach (var a in c) p.Children.Add(a); return p; }
    public static Border Box(Control c, string bg = Panel, double pad = 0) => new() { Child = c, Background = B(bg), Padding = new Thickness(pad) };
    public static Border Head(string text, params Control[] actions)
    {
        var title = H(I("down", Muted, 13), T(text, 13, "#F5F2FF", true));
        return Box(Cols("*,Auto", title, H(actions)), Bar, 7);
    }
    public static Grid Cols(string sizes, params Control[] children) => Layout(sizes, false, children);
    public static Grid Rows(string sizes, params Control[] children) => Layout(sizes, true, children);
    static Grid Layout(string sizes, bool vertical, Control[] children)
    {
        var grid = new Grid();
        if (vertical) grid.RowDefinitions = new(sizes); else grid.ColumnDefinitions = new(sizes);
        for (int i = 0; i < children.Length; i++) { if (vertical) Grid.SetRow(children[i], i); else Grid.SetColumn(children[i], i); grid.Children.Add(children[i]); }
        return grid;
    }
    public static Button Btn(string name, Action fn, bool flat = false)
    {
        var b = new Button { Content = name }; if (flat) b.Classes.Add("flat"); b.Click += (_, _) => Run(fn); return b;
    }
    public static Button Icon(string icon, string tip, Action fn, bool active = false, string color = "#E3DFF7")
    {
        var b = Btn("", fn, !active); b.Content = I(icon, color); b.Padding = new(6); b.Width = 32; b.Height = 30;
        if (active) b.Classes.Add("active"); ToolTip.SetTip(b, T(tip, 12, "#FFFFFF")); Avalonia.Automation.AutomationProperties.SetName(b, tip); return b;
    }
    public static Action<string> Error = Console.Error.WriteLine;
    public static void Run(Action a) { try { a(); } catch (Exception e) { Error(e.Message); } }
    public static ScrollViewer Scroll(Control c) => new() { Content = c, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    public static double N(JsonNode? n, double d = 0) => double.TryParse(n?.ToString(), CultureInfo.InvariantCulture, out var x) && double.IsFinite(x) ? x : d;
    public static string S(JsonNode? n, string d = "") => n?.ToString() ?? d;
    public static JsonObject Read(string path) => JsonNode.Parse(File.ReadAllText(path))!.AsObject();
    public static void Write(string path, JsonNode data) => AtomicFile.Write(path, data.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    public static TextBox Input(string value, Action<string> apply)
    {
        var box = new TextBox { Text = value };
        void Commit() { var next = box.Text ?? ""; if (next == value) return; var prev = value; value = next; try { apply(next); } catch (Exception e) { value = prev; box.Text = prev; Error(e.Message); } }
        box.LostFocus += (_, _) => Commit(); box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); e.Handled = true; } if (e.Key == Key.Escape) box.Text = value; }; return box;
    }
    public static Control Field(string title, Control control) => Box(Cols("92,*", T(title, 12, "#C5C3D9"), control), Panel, 4);
    public static Control Number(string title, double n, Action<double> set, double min = -1000000, double max = 1000000) => Field(title, Input(n.ToString("0.###", CultureInfo.InvariantCulture), s =>
    {
        if (!double.TryParse(s, CultureInfo.InvariantCulture, out var v) || !double.IsFinite(v) || v < min || v > max) throw new ArgumentException($"{title} must be between {min} and {max}"); set(v);
    }));
    public static ComboBox Choice(IEnumerable<string> names, string current, Action<string> change)
    {
        var b = new ComboBox { ItemsSource = names.ToArray(), SelectedItem = current, HorizontalAlignment = HorizontalAlignment.Stretch };
        b.SelectionChanged += (_, _) => { if (b.SelectedItem is string s) Run(() => change(s)); }; return b;
    }
    public static string? DragValue;
    public static void Source(Control c, string payload)
    {
        Point? start = null;
        c.PointerPressed += (_, e) => { if (e.GetCurrentPoint(c).Properties.IsLeftButtonPressed) start = e.GetPosition(null); };
        c.PointerReleased += (_, _) => start = null;
        c.PointerMoved += async (_, e) =>
        {
            if (start == null || !e.GetCurrentPoint(c).Properties.IsLeftButtonPressed || ((Vector)(e.GetPosition(null) - start.Value)).Length < 5) return;
            start = null; DragValue = payload;
            try { var data = new DataTransfer(); data.Add(DataTransferItem.CreateText(payload)); await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Copy | DragDropEffects.Move); }
            finally { DragValue = null; }
        };
    }
    public static void Target(Control c, Func<string, bool> accepts, Action<string, Point> handle)
    {
        DragDrop.SetAllowDrop(c, true);
        c.AddHandler(DragDrop.DragOverEvent, (_, e) => { bool ok = DragValue is { } v && accepts(v); e.DragEffects = ok ? DragDropEffects.Copy : DragDropEffects.None; c.Classes.Set("drop", ok); e.Handled = ok; });
        c.AddHandler(DragDrop.DragLeaveEvent, (_, _) => c.Classes.Remove("drop"));
        c.AddHandler(DragDrop.DropEvent, (_, e) => { c.Classes.Remove("drop"); if (DragValue is { } v && accepts(v)) { Run(() => handle(v, e.GetPosition(c))); e.Handled = true; } });
    }
}
