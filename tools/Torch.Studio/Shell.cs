using Dock.Avalonia.Controls;
using Dock.Model.Mvvm;
using Dock.Model.Mvvm.Controls;
using Dock.Model.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using Avalonia.Platform.Storage;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls.Primitives;

namespace Studio;

sealed class Page : Document
{
    public required Control Body { get; init; }
    public Action? SaveFile;
    public Func<bool>? Dirty;
    public Action? Cleanup;
}
sealed partial class State : ObservableObject
{
    [ObservableProperty] private string status = "Ready";
    [ObservableProperty] private string? resource;
    [ObservableProperty] private int? selected;
    [ObservableProperty] private bool snap = true;
    [ObservableProperty] private int interval = 16;
}
sealed partial class Shell : Window
{
    readonly State vm = new();
    readonly Factory factory = new();
    readonly DocumentDock center = new(), right = new(), output = new(), left = new();
    readonly StackPanel library = V(), layers = V(), properties = V(), messages = V(), problems = V();
    readonly TextBox filter = new() { Watermark = "Search resources…", Margin = new(8) };
    readonly TextBlock status = T("Ready", 12), project = T("", 12);
    readonly Stage stage = new();
    readonly Dictionary<string, Page> pages = new(StringComparer.OrdinalIgnoreCase);
    Page scenePage = null!, inspector = null!, layerPage = null!;
    string root = "", sceneFile = "";
    DateTime sceneStamp;
    void CheckScene()
    {
        if (sceneStamp != File.GetLastWriteTimeUtc(sceneFile))
            throw new IOException("Scene changed on disk. Reopen it before saving, or save your edits to a new scene with Save As.");
    }
    void SaveAs() => Prompt("Save scene as", NameOf(sceneFile) + "Copy", name =>
    {
        var path = Full(name + ".scene.json");
        if (File.Exists(path)) throw new IOException("Scene exists.");
        doc.Save(path);
        sceneFile = path; sceneStamp = File.GetLastWriteTimeUtc(path); Refresh(); Scan(); Log("Saved " + name);
    });
    SceneDocument doc = SceneDocument.Create();
    Process? game;
    bool exiting;
    public Shell(string? arg)
    {
        Title = "Torch Studio"; Width = 1500; Height = 920; MinWidth = 1060; MinHeight = 680; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SystemDecorations = SystemDecorations.None; WindowState = WindowState.Maximized;
        foreach (var (key, value) in new Dictionary<string, string>
        {
            ["DockApplicationAccentBrush"] = "#493675",
            ["DockTabActiveBackgroundBrush"] = "#332B50",
            ["DockThemeAccentBrush"] = "#554286",
            ["DockTabActiveIndicatorBrush"] = "#AE8BF5",
            ["DockThemeBorderLowBrush"] = "#3B3955",
            ["DockTabBackgroundBrush"] = "#12121F",
            ["DockDocumentContentBorderBrush"] = "#3A3952",
            ["DockSurfaceHeaderActiveBrush"] = "#342955",
            ["DockSurfaceHeaderBrush"] = "#252439",
            ["DockDocumentTabStripBackgroundBrush"] = "#10101A",
            ["DockTabHoverBackgroundBrush"] = "#2C2943",
            ["DockSurfacePanelBrush"] = "#171724",
            ["DockBorderStrongBrush"] = "#42405E",
            ["DockBorderSubtleBrush"] = "#343249",
            ["DockTabActiveForegroundBrush"] = "#F9F7FF",
            ["DockTabForegroundBrush"] = "#CCC8E0",
            ["DockSplitterIdleBrush"] = "#0F0F19",
            ["DockSplitterHoverBrush"] = "#756298"
        }) Resources[key] = B(value);
        Resources["DockDocumentTabItemPadding"] = new Thickness(17, 7);
        Resources["DockDocumentTabItemMinHeight"] = 35d;
        Resources["DockDocumentTabItemCornerRadius"] = new CornerRadius(6, 6, 0, 0);
        Resources["DockDocumentTabItemMargin"] = new Thickness(1, 0, 4, 0);
        Resources["DockDocumentContentBorderThickness"] = new Thickness(1);
        DataContext = vm; Error = Log;
        var logo = Path.Combine(AppContext.BaseDirectory, "torch.png");
        Icon = new WindowIcon(logo);
        vm.PropertyChanged += (_, _) => status.Text = vm.Status;
        var top = H(new Image { Source = new Bitmap(logo), Width = 28, Height = 28 }, T("Torch   ", 17, "#FAF8FF", true));
        foreach (var name in new[] { "File", "Edit", "Project", "Build", "Debug", "Tools", "Help" })
        {
            var b = Btn(name, () => { }, true); b.Click += (_, _) => Menu(b, name); top.Children.Add(b);
        }
        var title = T("Torch Studio", 13); project.PropertyChanged += (_, e) => { if (e.Property == TextBlock.TextProperty) title.Text = project.Text + "   -   Torch"; }; title.HorizontalAlignment = HorizontalAlignment.Center;
        var drag = Box(title, "#10101B"); drag.PointerPressed += (_, e) => { if (e.ClickCount == 2) Maximize(); else BeginMoveDrag(e); };
        var chrome = H(IconButton("minus", "Minimize", () => WindowState = WindowState.Minimized), IconButton("stop", "Maximize", Maximize), IconButton("close", "Close", Close));
        var toolbar = H(IconButton("script", "New scene", NewScene), IconButton("open", "Open project folder", PickRoot), IconButton("save", "Save   Ctrl+S", Save), Spacer(), IconButton("undo", "Undo   Ctrl+Z", () => History(false)), IconButton("redo", "Redo   Ctrl+Y", () => History(true)), Spacer(), Ui.Icon("run", "Run   F5", Play, false, "#7DDD9B"), IconButton("stop", "Stop", Stop), IconButton("build", "Package project", Package));
        var tools = H(IconButton("layers", "Layers", () => Activate(layerPage)), IconButton("inspector", "Scene properties", SceneProperties), IconButton("folder", "Show project in Explorer", Reveal));
        var footer = Cols("*,Auto", H(I("runtime", "#77E6AB"), status), H(I("folder", Muted), project, Spacer(), T("Windows  /  x64    ", 12, Muted), I("shader", Accent), T("Torch Studio", 12)));
        var dock = new DockControl();
        Content = Rows("39,46,*,30", Box(Cols("Auto,*,Auto", top, drag, chrome), "#10101B", 4), Box(Cols("*,Auto", toolbar, tools), "#1C1B2C", 8), new Border { Child = dock, Margin = new(9, 8) }, Box(footer, "#1C1B2C", 6));
        library.Spacing = 1; layers.Spacing = 1;
        filter.TextChanged += (_, _) => RenderResources();
        var resources = Make("Resources", Rows("Auto,Auto,*", filter, Box(H(IconButton("plus", "Create resource", CreateMenu), IconButton("import", "Import", Import), IconButton("folder", "New folder", Folder), IconButton("refresh", "Refresh", Scan)), Ui.Panel, 3), Scroll(library)));
        scenePage = Make("Scene", StagePanel());
        inspector = Make("Inspector", Scroll(properties));
        layerPage = Make("Layers", Rows("Auto,*", Box(H(IconButton("plus", "Add object", AddShape), IconButton("duplicate", "Duplicate", Duplicate), IconButton("delete", "Delete", Delete), IconButton("scene", "Scene properties", SceneProperties)), Ui.Panel, 5), Scroll(layers)));
        void Setup(DocumentDock d, double size, params Page[] items)
        {
            d.Id = items[0].Title; d.Proportion = size; d.VisibleDockables = factory.CreateList<IDockable>(items); d.ActiveDockable = items[0]; d.CanCreateDocument = false;
        }
        Setup(left, .19, resources); Setup(center, .75, scenePage); Setup(right, .23, inspector, layerPage);
        Setup(output, .25, Make("Output", Scroll(messages)), Make("Problems", Scroll(problems)), Make("Profiler", Scroll(metrics)), Make("Runtime", RuntimePanel()));
        var middle = new ProportionalDock { Proportion = .58, Orientation = Dock.Model.Core.Orientation.Vertical, VisibleDockables = factory.CreateList<IDockable>(center, new ProportionalDockSplitter(), output) };
        var split = new ProportionalDock { Orientation = Dock.Model.Core.Orientation.Horizontal, VisibleDockables = factory.CreateList<IDockable>(left, new ProportionalDockSplitter(), middle, new ProportionalDockSplitter(), right) };
        var layout = new RootDock { VisibleDockables = factory.CreateList<IDockable>(split), ActiveDockable = split, DefaultDockable = split };
        factory.InitLayout(layout); dock.Layout = layout;
        center.PropertyChanged += (_, e) => { if (e.PropertyName == "ActiveDockable" && center.ActiveDockable is Page p && root != "") { if (p == scenePage) Inspect(); else if (p.Id != null) InspectFile(p.Id); } };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F2 && vm.Resource != null && e.Source is not TextBox) { Rename(vm.Resource); e.Handled = true; }
            if (e.Key == Key.F5) Play();
            if (e.Key == Key.Escape) { stage.Layer = "All"; stage.Mode = "Select"; Layers(); stage.InvalidateVisual(); }
            if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.S) { if (e.Source is TextBox box) TopLevel.GetTopLevel(box)?.FocusManager?.ClearFocus(); Save(); e.Handled = true; }
            if (e.Source is TextBox || center.ActiveDockable != scenePage) return;
            if (e.Key == Key.Delete) Delete();
            if (e.Key == Key.F) stage.Frame();
            if (e.KeyModifiers == KeyModifiers.Control && e.Key is Key.Z or Key.Y) History(e.Key == Key.Y);
        };
        Closing += async (_, e) => { if (!exiting && Dirty) { e.Cancel = true; if (await Confirm("Discard unsaved changes?")) { exiting = true; Close(); } } };
        Closed += (_, _) => { watcher?.Dispose(); refreshTimer.Stop(); Stop(); foreach (var page in pages.Values) page.Cleanup?.Invoke(); };
        try { OpenRoot(arg ?? Garden.Create()); }
        catch (Exception ex) { OpenRoot(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Torch", "Recovery-" + Guid.NewGuid().ToString("N"))); Log(ex.Message); }
        title.Text = project.Text + "   -   Torch";
        Opened += (_, _) =>
        {
            if (Screens.ScreenFromWindow(this) is { } screen)
            {
                var width = screen.WorkingArea.Width / screen.Scaling;
                left.Proportion = Math.Clamp(300 / width, .13, .21);
                right.Proportion = Math.Clamp(348 / width, .15, .25);
                middle.Proportion = 1 - left.Proportion - right.Proportion;
            }
        };
    }
    static Button IconButton(string icon, string tip, Action a) => Ui.Icon(icon, tip, a);
    static Border Spacer() => new() { Background = B(Line), Width = 1, Height = 22, Margin = new(8, 0) };
    static Page Make(string name, Control body) => new() { Id = name, Title = name, Body = Box(body), CanClose = false, CanFloat = false };
    void Maximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Activate(Page p) { if (p.Owner is IDock d) d.ActiveDockable = p; }
    void Log(string text)
    {
        vm.Status = text; var label = T($"[{DateTime.Now:HH:mm:ss}]  {text}", 12, "#CECAE6"); label.FontFamily = new("Consolas"); label.Margin = new(10, 2);
        messages.Children.Insert(0, label); if (messages.Children.Count > 300) messages.Children.RemoveAt(300);
    }
    bool Dirty => doc.Dirty || pages.Values.Any(p => p.Dirty?.Invoke() == true);
    internal void Save() => Run(() => { if (center.ActiveDockable is Page { SaveFile: { } save }) save(); else SaveScene(); });
    void SaveScene() { CheckScene(); doc.Save(sceneFile); sceneStamp = File.GetLastWriteTimeUtc(sceneFile); scenePage.Title = NameOf(sceneFile); Log("Saved " + Path.GetFileName(sceneFile)); Scan(); }
    void History(bool redo)
    {
        if (center.ActiveDockable is Page page && page != scenePage)
        {
            if (sprites.TryGetValue(page.Id!, out var sprite)) sprite.History(redo);
            else if (editors.TryGetValue(page.Id!, out var code)) { if (redo) code.Redo(); else code.Undo(); }
            return;
        }
        if (redo) doc.Redo(); else doc.Undo(); Refresh();
    }
    void Refresh() { stage.InvalidateVisual(); Inspect(); Layers(); scenePage.Title = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(sceneFile)) + (doc.Dirty ? "  •" : ""); }
    void Reveal() => Process.Start(new ProcessStartInfo(root) { UseShellExecute = true });
    async Task<bool> Confirm(string question)
    {
        var dialog = new Window { Width = 390, Height = 140, Title = "Torch Studio", WindowStartupLocation = WindowStartupLocation.CenterOwner };
        dialog.Content = Box(V(T(question), H(Btn("Cancel", () => dialog.Close(false)), Btn("Discard", () => dialog.Close(true)))), Ui.Panel, 20);
        return await dialog.ShowDialog<bool>(this);
    }
    void Popup(Control anchor, params (string Name, Action Action)[] options)
    {
        var menu = new ContextMenu();
        foreach (var (name, action) in options) { var item = new MenuItem { Header = name }; item.Click += (_, _) => Run(action); menu.Items.Add(item); }
        menu.Placement = PlacementMode.Bottom; menu.Open(anchor);
    }
    void Menu(Button b, string name)
    {
        switch (name)
        {
            case "File": Popup(b, ("New scene", NewScene), ("Open project…", PickRoot), ("Import…", Import), ("Save", Save), ("Save scene as…", SaveAs), ("Close tab", CloseTab), ("Exit", Close)); break;
            case "Edit": Popup(b, ("Undo", () => History(false)), ("Redo", () => History(true)), ("Duplicate", Duplicate), ("Delete", Delete)); break;
            case "Project": Popup(b, ("Scene properties", SceneProperties), ("Show in Explorer", Reveal), ("Refresh assets", Scan)); break;
            case "Build": Popup(b, ("Package desktop…", Package)); break;
            case "Debug": Popup(b, ("Run", Play), ("Stop", Stop)); break;
            case "Tools": CreateMenu(); break;
            default: Popup(b, ("Shortcuts", () => Log("F2 rename   •   F frame   •   Ctrl+S save   •   F5 run   •   Ctrl+Space completion   •   F12 definition"))); break;
        }
    }
}
