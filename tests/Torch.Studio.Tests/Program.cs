using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Studio;
using Torch.Editor.Core;

AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).WithInterFont().SetupWithoutStarting();
var temp = Directory.CreateTempSubdirectory("TorchStudio-");
var project = temp.CreateSubdirectory("Garden");
try
{
    var win = new Shell(Garden.Create(project.FullName)) { WindowState = WindowState.Normal, Width = 1550, Height = 900 };
    win.Show();
    void Tick(string? shot = null)
    {
        Dispatcher.UIThread.RunJobs(); win.UpdateLayout();
        using var rendered = win.CaptureRenderedFrame();
        if (shot != null && args.Length > 0) rendered!.Save(Path.Combine(args[0], shot + ".png"));
    }
    T Find<T>(Func<T, bool> match) where T : Control => win.GetVisualDescendants().OfType<T>().First(x => x.IsEffectivelyVisible && match(x));
    Point At(Control c) => c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), win)!.Value;
    Point Text(string s) => At(Find<TextBlock>(t => t.Text == s));
    void Click(Point p)
    {
        win.MouseMove(p); win.MouseDown(p, MouseButton.Left); win.MouseUp(p, MouseButton.Left); Tick();
    }
    void Drop(string payload, Point target)
    {
        Ui.DragValue = payload;
        var data = new DataTransfer(); data.Add(DataTransferItem.CreateText(payload));
        foreach (var type in new[] { RawDragEventType.DragEnter, RawDragEventType.DragOver, RawDragEventType.Drop })
            win.DragDrop(target, type, data, DragDropEffects.Copy, RawInputModifiers.None);
        Ui.DragValue = null; Tick();
    }
    void Check(bool value, string label) { if (!value) throw new Exception(label); Console.WriteLine("Passed " + label); }
    Tick("scene");
    var stage = Find<Stage>(_ => true);
    var center = At(stage) + new Point(14, 0);
    Drop("Sprites/Scout.png", center);
    Check(stage.Doc.Objects.Count == 6, "sprite placement");
    var obj = stage.Doc.Objects.Last()!;
    Check(Ui.N(obj["position"]![0]) % 16 == 0, "snap on drop");
    var pt = center + new Point(-14, -14) * stage.Scale;
    win.MouseDown(pt, MouseButton.Left); win.MouseMove(pt + new Point(54, 24), RawInputModifiers.LeftMouseButton); win.MouseUp(pt + new Point(54, 24), MouseButton.Left); Tick();
    Check(Ui.N(obj["position"]![0]) != -32 && Ui.N(obj["position"]![0]) % 16 == 0, "snapped move");
    Drop("ui:Button", center);
    Check(stage.Widgets.Count == 1, "scene UI creation");
    win.Save(); Tick();
    var forest = Text("Forest"); Click(forest);
    win.KeyPressQwerty(PhysicalKey.F2, RawInputModifiers.None); Tick();
    var rename = Find<TextBox>(t => t.Text == "Forest" && t.IsFocused);
    rename.Text = "Terrace";
    win.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None); Tick();
    Check(File.Exists(Path.Combine(project.FullName, "Sprites/Terrace.png")), "F2 rename");
    Drop("Sprites/Slime.png", Text("Highlands") - new Point(0, 4));
    Check(Text("Slime").Y < Text("Highlands").Y, "resource ordering");
    Click(Text("Layers")); Tick("layers");
    var scoutItem = win.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "Scout" && t.IsEffectivelyVisible && At(t).X > 1000);
    Drop("object:2", At(scoutItem) - new Point(0, 5));
    Check(Ui.N(stage.Doc.Find(2)!["drawOrder"]) > Ui.N(stage.Doc.Find(1)!["drawOrder"]), "layer item ordering");
    win.Save(); Tick();
    var scout = Text("Scout"); Click(scout); Click(scout); Tick("sprite");
    Check(Find<SpriteStudio>(_ => true) != null, "double click opens sprite editor");
    void Press(string label) => Click(At(Find<Button>(b => Avalonia.Automation.AutomationProperties.GetName(b) == label)));
    Press("Add blank frame"); Press("Add layer"); win.Save(); Tick();
    var frames = Ui.Read(Path.Combine(project.FullName, "Sprites/.torch-editor/Scout.png.frames.json"))["frames"]!.AsArray();
    Check(frames.Count == 2 && frames[1]!.AsArray().Count == 2, "layered sprite save");
    Press("Close editor"); win.Open("Sprites/Scout.png"); Tick();
    Check(Find<TextBlock>(t => t.Text == "1 / 2") != null, "sprite reopen");
    win.Open("Objects/Scout.object.json"); Tick("object");
    var slot = win.GetVisualDescendants().OfType<Border>().Last(x => x.IsEffectivelyVisible && x.BorderThickness.Left == 1 && x.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Scout") && x.Bounds.Height < 60);
    Drop("Sprites/Slime.png", At(slot)); win.Save(); Tick();
    Check(Ui.S(Ui.Read(Path.Combine(project.FullName, "Objects/Scout.object.json"))["texture"]) == "Sprites/Slime.png", "sprite reference drop");
    Drop("Objects/Slime.object.json", Text("Drop an object here or add a child"));
    win.Save(); Tick();
    var count = stage.Doc.Objects.Count;
    win.Place("Objects/Scout.object.json", new Point(0, 0)); Tick();
    Check(stage.Doc.Objects.Count == count + 2 && stage.Doc.Objects.Last()!["parent"] != null, "object children");
    Drop("Tiles/Forest.tileset.json", center);
    Check(stage.Mode == "Paint" && stage.Doc.Objects.Count == count + 3, "tileset placement");
    win.Save();
    var disk = Path.Combine(project.FullName, "Garden.scene.json");
    File.AppendAllText(disk, "  ");
    File.SetLastWriteTimeUtc(disk, DateTime.UtcNow.AddSeconds(3));
    win.Save();
    Check(File.ReadAllText(disk).EndsWith("  "), "external scene overwrite protection");
    win.Open("Source/Explorer.cs"); Tick("code");
    Check(Find<AvaloniaEdit.TextEditor>(_ => true).Text.Contains("Explorer"), "code editor");
    win.Close();
}
finally { temp.Delete(true); }
