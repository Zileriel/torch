using System.Diagnostics;
using Avalonia.Platform.Storage;
namespace Studio;

sealed partial class Shell
{
    readonly StackPanel metrics = V(T("Run a scene to capture frame timings.", 12, Muted)), live = V();
    Control RuntimePanel()
    {
        var controls = H();
        foreach (var cmd in new[] { "Pause", "Resume", "Step" }) controls.Children.Add(Btn(cmd, () => game?.StandardInput.WriteLine(cmd.ToLowerInvariant())));
        return Rows("Auto,*", controls, Scroll(live));
    }
    void Stop() { if (game is { HasExited: false }) game.Kill(true); }
    void Play() => Run(() =>
    {
        if (game is { HasExited: false }) return;
        foreach (var p in pages.Values.Where(p => p.Dirty?.Invoke() == true)) p.SaveFile?.Invoke();
        SaveScene();
        var cs = Directory.EnumerateFiles(root, "*.csproj").FirstOrDefault();
        var info = new ProcessStartInfo(cs == null ? Environment.ProcessPath! : "dotnet") { WorkingDirectory = root, CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in cs == null ? new[] { "--play", sceneFile } : new[] { "run", "--project", cs, "--", "--scene", sceneFile }) info.ArgumentList.Add(arg);
        info.Environment["TORCH_INSPECT"] = "1";
        var proc = game = new Process { StartInfo = info, EnableRaisingEvents = true };
        proc.OutputDataReceived += (_, e) => { if (e.Data != null) Dispatcher.UIThread.Post(() => Run(() => Receive(e.Data))); };
        proc.ErrorDataReceived += (_, e) => { if (e.Data != null) Dispatcher.UIThread.Post(() => Log(e.Data)); };
        proc.Exited += (_, _) => Dispatcher.UIThread.Post(() => Log("Runtime exited   •   " + proc.ExitCode));
        proc.Start(); proc.BeginOutputReadLine(); proc.BeginErrorReadLine(); Log("Running " + NameOf(sceneFile));
    });
    readonly Queue<double> times = [];
    void Receive(string line)
    {
        if (!line.StartsWith("TORCH_INSPECT ")) { Log(line); return; }
        var data = JsonNode.Parse(line[14..])!;
        if (S(data["kind"]) != "frame") { Log(S(data["message"])); return; }
        var ms = N(data["milliseconds"]); times.Enqueue(ms); if (times.Count > 100) times.Dequeue();
        metrics.Children.Clear(); metrics.Children.Add(T($"  {ms:F2} ms CPU     {data["fps"]} FPS     Frame {data["number"]}"));
        var graph = H(); graph.Spacing = 1; graph.Height = 86;
        foreach (var v in times) graph.Children.Add(new Border { Background = B(v > 16.67 ? "#EF955B" : Accent), Width = 4, Height = Math.Clamp(v * 4, 1, 86), VerticalAlignment = VerticalAlignment.Bottom });
        metrics.Children.Add(graph); live.Children.Clear(); live.Children.Add(T("Input   " + data["input"]?.ToJsonString()));
        foreach (var o in data["objects"]?.AsArray() ?? new JsonArray()) live.Children.Add(T($"{o!["name"]}   ·   {o["type"]}   ({o["x"]}, {o["y"]})", 12));
    }
    async void Package()
    {
        try
        {
            var cs = Directory.GetFiles(root, "*.csproj").FirstOrDefault();
            if (cs == null) { Log("Open a folder with a game .csproj to package a desktop build."); return; }
            var outputPath = (await StorageProvider.OpenFolderPickerAsync(new() { Title = "Choose empty package directory" })).FirstOrDefault()?.TryGetLocalPath();
            if (outputPath == null) return;
            var profile = Full(".torch-editor/build-profile.json");
            if (!File.Exists(profile)) AtomicFile.Write(profile, JsonSerializer.Serialize(new Torch.Tooling.BuildProfile()));
            await Torch.Tooling.DesktopPackager.PublishAsync(cs, profile, outputPath, s => Dispatcher.UIThread.Post(() => Log(s)));
            Log("Published " + outputPath);
        }
        catch (Exception e) { Log(e.Message); }
    }
}
