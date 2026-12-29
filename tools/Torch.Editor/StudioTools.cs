using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Polyline = System.Windows.Shapes.Polyline;
using Microsoft.Win32;
using Torch.Editor.Core;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

public partial class MainWindow
{
    private readonly Dictionary<string, AuthoringEditor> editors = new(StringComparer.OrdinalIgnoreCase);
    private readonly TextBox console = new()
    {
        IsReadOnly = true, AcceptsReturn = true, FontFamily = new("Cascadia Mono, Consolas"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.Wrap, BorderThickness = new(0)
    };
    private readonly StackPanel consoleEmpty = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
    private readonly StackPanel runtimeInfo = new() { Margin = new(8) };
    private readonly TextBlock profileLabel = Text("Run a game to capture frame timings.", 13, "#A0A6B1");
    private readonly Polyline graph = new() { Stroke = Color("#F16A46"), StrokeThickness = 2 };
    private readonly Canvas graphCanvas = new() { Height = 62, ClipToBounds = true, Background = Color("#191B20") };
    private readonly Queue<double> timings = new();
    private JsonObject? latestFrame;

    private void InitializeTools()
    {
        var consolePanel = new DockPanel();
        var consoleBar = new StackPanel { Orientation = Orientation.Horizontal };
        consoleBar.Children.Add(Button("Clear", () => { logs.Clear(); console.Clear(); consoleEmpty.Visibility = Visibility.Visible; }));
        DockPanel.SetDock(consoleBar, Dock.Top); consolePanel.Children.Add(consoleBar);
        var consoleBody = new Grid();
        consoleBody.Children.Add(console);
        consoleEmpty.Children.Add(Icon("console", "#728195", 20));
        var emptyText = Text("Console is clear", 13, "#9AA5B5"); emptyText.Margin = new(8, 0, 0, 0); consoleEmpty.Children.Add(emptyText);
        consoleBody.Children.Add(consoleEmpty); consolePanel.Children.Add(consoleBody);
        workTabs.Items.Add(new TabItem { Header = IconLabel("Console", "console"), Tag = "Console", Content = consolePanel });
        var profile = new DockPanel { Margin = new(10, 7, 10, 5) };
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(profileLabel);
        bar.Children.Add(Button("Export CSV", ExportProfile));
        DockPanel.SetDock(bar, Dock.Top); profile.Children.Add(bar);
        graphCanvas.Children.Add(graph);
        profile.Children.Add(graphCanvas);
        graphCanvas.SizeChanged += (_, _) => DrawGraph();
        workTabs.Items.Add(new TabItem { Header = IconLabel("Profiler", "profiler"), Tag = "Profiler", Content = profile });
        var runtime = new DockPanel();
        var controls = new StackPanel { Orientation = Orientation.Horizontal };
        controls.Children.Add(Button("Pause", () => RuntimeCommand("pause")));
        controls.Children.Add(Button("Resume", () => RuntimeCommand("resume")));
        controls.Children.Add(Button("Step", () => RuntimeCommand("step")));
        DockPanel.SetDock(controls, Dock.Top); runtime.Children.Add(controls);
        runtime.Children.Add(new ScrollViewer { Content = runtimeInfo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        workTabs.Items.Add(new TabItem { Header = IconLabel("Runtime", "runtime"), Tag = "Runtime", Content = runtime });
    }

    private void OpenTool(string kind)
    {
        if (kind == "Assets") { assetSearch.Focus(); return; }
        if (kind is "Console" or "Profiler")
        {
            SelectTab(kind); return;
        }
        var assetKind = kind == "Scripts" ? "Script" : kind;
        var asset = assets.FirstOrDefault(a => a.Kind == assetKind);
        if (asset is not null) { OpenAuthoringFile(Path.Combine(projectRoot, asset.RelativePath), asset.Kind); return; }
        if (assetKind is "Script" or "Shader")
        {
            var open = new OpenFileDialog { InitialDirectory = projectRoot, Filter = assetKind == "Script" ? "C# files|*.cs" : "Shaders|*.frag;*.vert;*.glsl" };
            if (open.ShowDialog(this) == true) OpenAuthoringFile(open.FileName, assetKind);
            return;
        }
        NewStructured(assetKind);
    }
    private void NewStructured(string assetKind)
    {
        var template = assetKind switch
        {
            "Tile map" => ("tilemap", "{\"Version\":1,\"Width\":8,\"Height\":8,\"TileSize\":16,\"Tiles\":[" + string.Join(",", Enumerable.Repeat(0, 64)) + "]}"),
            "Timeline" => ("timeline", "{\"version\":1,\"duration\":2,\"tracks\":[],\"events\":[]}"),
            "State machine" => ("state", "{\"initial\":\"Idle\",\"states\":[\"Idle\"],\"transitions\":[]}"),
            "UI layout" => ("ui", "{\"version\":1,\"width\":960,\"height\":540,\"elements\":[]}"),
            "Audio mixer" => ("audio", "{\"version\":1,\"buses\":[{\"name\":\"Master\",\"volume\":1}]}"),
            _ => ("json", "{}")
        };
        var save = new SaveFileDialog { InitialDirectory = projectRoot, FileName = "New." + template.Item1 + ".json", Filter = "JSON files|*.json" };
        if (save.ShowDialog(this) != true) return;
        AtomicFile.Write(save.FileName, template.Item2);
        OpenAuthoringFile(save.FileName, assetKind);
        _ = Reindex();
    }
    private void SelectTab(string name)
    {
        foreach (var item in workTabs.Items.OfType<TabItem>())
            if (item.Tag?.ToString() == name) { workTabs.SelectedItem = item; return; }
    }
    private void OpenAuthoringFile(string path, string kind)
    {
        if (!File.Exists(path)) return;
        path = Path.GetFullPath(path);
        if (editors.TryGetValue(path, out var existing))
        {
            CenterTabs.SelectedItem = CenterTabs.Items.OfType<TabItem>().First(t => ReferenceEquals(t.Content, existing)); return;
        }
        try
        {
            var editor = new AuthoringEditor(path, kind, ExternalOpen,projectRoot);
            editor.Message += message => Status.Text = message;
            editor.CodeAction += (action, position) => _ = CodeAction(editor, action, position);
            editors[path] = editor;
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(Icon(AssetIcon(kind), "#A7B3C4", 15));
            header.Children.Add(Text(Path.GetFileName(path), 12));
            header.Children.Add(Button("×", () =>
            {
                if (editor.Dirty)
                {
                    var result = MessageBox.Show(this, "Save changes to " + Path.GetFileName(path) + "?", "Close file", MessageBoxButton.YesNoCancel);
                    if (result == MessageBoxResult.Cancel || result == MessageBoxResult.Yes && !editor.Save()) return;
                }
                var tab = CenterTabs.Items.OfType<TabItem>().First(t => ReferenceEquals(t.Content, editor));
                editor.CloseMedia(); CenterTabs.Items.Remove(tab); editors.Remove(path);
            }));
            var item = new TabItem { Header = header, Content = editor, ToolTip = path };
            CenterTabs.Items.Add(item); CenterTabs.SelectedItem = item;
        }
        catch (Exception ex) when(ex is IOException or NotSupportedException or ArgumentException or FormatException or InvalidDataException) { Status.Text = ex.Message; }
    }
    private void ExternalOpen(string path)
    {
        try
        {
            var code = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "bin", "code.cmd"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "bin", "code.cmd")
            }.FirstOrDefault(File.Exists);
            if (code is not null)
            {
                var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true };
                start.ArgumentList.Add("/d"); start.ArgumentList.Add("/c");
                start.ArgumentList.Add("call"); start.ArgumentList.Add(code); start.ArgumentList.Add("--goto"); start.ArgumentList.Add(path);
                Process.Start(start);
            }
            else Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Status.Text = ex.Message; }
    }
    private void Log(string message)
    {
        logs.Add(message);
        if (logs.Count > 2000) logs.RemoveRange(0, 200);
        console.Text = string.Join(Environment.NewLine, logs) + Environment.NewLine;
        consoleEmpty.Visibility = Visibility.Collapsed;
        console.ScrollToEnd();
    }
    private void RunProject(object sender, RoutedEventArgs e)
    {
        if (running is { HasExited: false }) { Status.Text = "A runtime is already running."; return; }
        if (document.Dirty && !SaveDocument()) return;
        if (document.Path is null) { Status.Text = "Save the scene before running."; return; }
        var project = Directory.EnumerateFiles(projectRoot, "*.csproj", SearchOption.TopDirectoryOnly).FirstOrDefault();
        var start = project is null ? new ProcessStartInfo(Environment.ProcessPath!) : new ProcessStartInfo("dotnet");
        start.WorkingDirectory = projectRoot;
        if (project is null)
        {
            start.ArgumentList.Add("--play"); start.ArgumentList.Add(document.Path);
        }
        else
        {
            foreach (var arg in new[] { "run", "--project", project, "--", "--scene", document.Path }) start.ArgumentList.Add(arg);
        }
        StartProcess(start, true);
    }
    private void StartProcess(ProcessStartInfo start, bool inspect)
    {
        try
        {
            if (running is { HasExited: false }) { Status.Text = "Stop the current process first."; return; }
            start.UseShellExecute = false; start.CreateNoWindow = true;
            start.RedirectStandardOutput = true; start.RedirectStandardError = true; start.RedirectStandardInput = true;
            if (inspect) start.Environment["TORCH_INSPECT"] = "1";
            var process = new Process { StartInfo = start, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) => { if (e.Data is { } line) Dispatcher.BeginInvoke(() => Receive(line)); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is { } line) Dispatcher.BeginInvoke(() => Log(line)); };
            process.Exited += (_, _) => Dispatcher.BeginInvoke(() =>
            {
                if (ReferenceEquals(running, process)) { Status.Text = "Process finished"; running = null; }
                Log("Process exited with code " + process.ExitCode); process.Dispose();
            });
            process.Start(); running = process; process.BeginOutputReadLine(); process.BeginErrorReadLine();
            Log(inspect ? "Starting runtime…" : "Starting build…");
            Status.Text = inspect ? "Runtime running" : "Building";
            SelectTab(inspect ? "Runtime" : "Console");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        { Log(ex.Message); Status.Text = ex.Message; }
    }
    private void Receive(string line)
    {
        if (!line.StartsWith("TORCH_INSPECT ", StringComparison.Ordinal)) { Log(line); return; }
        try
        {
            var data = JsonNode.Parse(line[14..]) as JsonObject;
            if (data?["kind"]?.ToString() == "log") { Log(data["level"] + ": " + data["message"]); return; }
            if (data?["kind"]?.ToString() != "frame") return;
            latestFrame = data;
            var ms = SceneViewport.Num(data["milliseconds"]);
            timings.Enqueue(ms); while (timings.Count > 120) timings.Dequeue();
            profileLabel.Text = $"{ms:F2} ms CPU  ·  {data["fps"]} FPS  ·  {data["number"]} samples";
            DrawGraph(); runtimeInfo.Children.Clear();
            runtimeInfo.Children.Add(Text($"Live inspection  ·  {(data["paused"]?.GetValue<bool>() == true ? "Paused" : "Running")}", 14));
            runtimeInfo.Children.Add(Text("Input  " + data["input"]?.ToJsonString(), 12, "#A0A6B1"));
            if (data["objects"] is JsonArray objects)
                foreach (var obj in objects.OfType<JsonObject>().Take(200))
                    runtimeInfo.Children.Add(Text($"{obj["name"]}  ·  {obj["type"]}  ·  ({obj["x"]}, {obj["y"]})", 12));
            if (data["scopes"] is JsonArray scopes)
                foreach (var scope in scopes.OfType<JsonObject>())
                    profileLabel.ToolTip = $"{scope["Name"]}: {scope["Milliseconds"]} ms";
        }
        catch (JsonException) { Log("Invalid runtime inspection message."); }
    }
    private void DrawGraph()
    {
        var points = timings.ToArray();
        var width = graphCanvas.ActualWidth; var height = graphCanvas.ActualHeight;
        var max = Math.Max(16.67, points.DefaultIfEmpty(0).Max());
        var list = new PointCollection();
        for (int i = 0; i < points.Length; i++)
            list.Add(new(i * width / 119, height - 3 - points[i] / max * (height - 6)));
        graph.Points = list;
    }
    private void ExportProfile()
    {
        var dialog = new SaveFileDialog { Filter = "CSV files|*.csv", FileName = "torch-profile.csv" };
        if (dialog.ShowDialog(this) == true)
            File.WriteAllLines(dialog.FileName, new[] { "sample,milliseconds" }.Concat(timings.Select((t, i) =>
                FormattableString.Invariant($"{i},{t:F4}"))));
    }
    private void RuntimeCommand(string command)
    {
        if (running is not { HasExited: false }) { Status.Text = "No runtime is running."; return; }
        try { running.StandardInput.WriteLine(command); running.StandardInput.Flush(); }
        catch (Exception ex) when(ex is IOException or NotSupportedException or ArgumentException or FormatException or InvalidDataException) { Status.Text = ex.Message; }
    }
    private void StopRunning()
    {
        if (running is not { HasExited: false }) return;
        try { running.Kill(true); } catch (InvalidOperationException) { }
    }
    private void StopProject(object sender, RoutedEventArgs e) => StopRunning();
    private void BuildProject(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { InitialDirectory = projectRoot, Filter = "C# project|*.csproj" };
        if (dialog.ShowDialog(this) != true) return;
        var profilePath = Path.Combine(Path.GetDirectoryName(dialog.FileName)!, ".torch-editor", "build-profile.json");
        var settings = new Torch.Tooling.BuildProfile();
        if (File.Exists(profilePath))
            try { settings = Torch.Tooling.DesktopPackager.ReadProfile(profilePath); }
            catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException) { Status.Text = ex.Message; }
        var profile = new Window { Title = "Build desktop package", Width = 410, Height = 320, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var stack = Stack(); stack.Children.Add(Text("Target runtime"));
        var rid = new ComboBox { ItemsSource = Torch.Tooling.TorchPlatforms.SupportedRids, SelectedItem = settings.Runtime, Margin = new(0, 5, 0, 8) };
        stack.Children.Add(rid);
        var self = new CheckBox { Content = "Self-contained executable", IsChecked = settings.SelfContained }; stack.Children.Add(self);
        var strip = new CheckBox { Content = "Strip editor assets", IsChecked = settings.StripEditorAssets, Margin = new(0, 5, 0, 5) }; stack.Children.Add(strip);
        stack.Children.Add(Text("Shader variants (comma separated)", 11, "#A0A6B1"));
        var variants = new TextBox { Text = string.Join(", ", settings.ShaderVariants), Margin = new(0, 4, 0, 5) }; stack.Children.Add(variants);
        stack.Children.Add(Button("Choose output and publish", () =>
        {
            var folder = new OpenFolderDialog { Title = "Choose a parent folder for a new build" };
            if (folder.ShowDialog(profile) != true) return;
            var output = Path.Combine(folder.FolderName, Path.GetFileNameWithoutExtension(dialog.FileName) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            var value = new Torch.Tooling.BuildProfile { Name = "Desktop", Runtime = rid.SelectedItem?.ToString() ?? "win-x64",
                SelfContained = self.IsChecked == true, StripEditorAssets = strip.IsChecked == true,
                ShaderVariants = variants.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) };
            try { AtomicFile.Write(profilePath, JsonSerializer.Serialize(value, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true })); }
            catch (IOException ex) { Status.Text = ex.Message; return; }
            var start = new ProcessStartInfo(Environment.ProcessPath!) { WorkingDirectory = Path.GetDirectoryName(dialog.FileName)! };
            foreach (var arg in new[] { "--package", dialog.FileName, profilePath, output }) start.ArgumentList.Add(arg);
            profile.Close(); StartProcess(start, false);
        }, false));
        profile.Content = stack; profile.ShowDialog();
    }
}
