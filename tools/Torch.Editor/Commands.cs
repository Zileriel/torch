using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

public partial class MainWindow
{
    private sealed record StudioCommand(string Name, string Icon, string Shortcut, Action Execute);

    private void ShowCommands(object sender, RoutedEventArgs e)
    {
        var routed = new RoutedEventArgs();
        var commands = new List<StudioCommand>
        {
            new("Open scene", "open", "Ctrl+O", () => OpenScene(this, routed)),
            new("Save scene or active editor", "save", "Ctrl+S", () => SaveScene(this, routed)),
            new("Open project folder", "folder", "", OpenProjectFolder),
            new("Undo scene edit", "undo", "Ctrl+Z", () => { document.Undo(); Refresh(); }),
            new("Redo scene edit", "redo", "Ctrl+Y", () => { document.Redo(); Refresh(); }),
            new("Add scene object", "plus", "", AddObject),
            new("Create scene group", "folder", "", CreateGroup),
            new("Duplicate selected object", "duplicate", "Ctrl+D", DuplicateObject),
            new("Delete selected object", "delete", "Delete", DeleteObject),
            new("Frame scene", "frame", "F", () => Viewport.Frame()),
            new("Frame selection", "frame", "Shift+F", () => Viewport.Frame(true)),
            new("Run project", "run", "", () => RunProject(this, routed)),
            new("Stop runtime", "stop", "", () => StopProject(this, routed)),
            new("Build project", "build", "", () => BuildProject(this, routed)),
            new("Restore default layout", "layers", "", ResetLayout)
        };
        foreach (var (name, icon) in new[]
        {
            ("Assets", "assets"), ("Console", "console"), ("Profiler", "profiler"),
            ("Scripts", "script"), ("Tile map", "grid"), ("Timeline", "runtime"),
            ("State machine", "runtime"), ("UI layout", "assets"), ("Shader", "shader"), ("Audio mixer", "sound")
        })
            commands.Add(new("Open " + name, icon, "", () => OpenTool(name)));

        var dialog = new Window
        {
            Title = "Search commands", Owner = this, Width = 480, Height = 410,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize
        };
        var body = new DockPanel { Margin = new(12) };
        var heading = IconLabel("Command palette", "search");
        heading.Margin = new(3, 0, 0, 10); DockPanel.SetDock(heading, Dock.Top); body.Children.Add(heading);
        var input = new TextBox { Padding = new(10, 8, 10, 8), Margin = new(0, 0, 0, 8), ToolTip = "Type to filter commands" };
        DockPanel.SetDock(input, Dock.Top); body.Children.Add(input);
        var list = new ListBox { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        body.Children.Add(list); dialog.Content = body;
        void Populate()
        {
            list.Items.Clear();
            foreach (var command in commands.Where(c => c.Name.Contains(input.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                var row = new DockPanel();
                var shortcut = Text(command.Shortcut, 11, "#9AA5B5");
                DockPanel.SetDock(shortcut, Dock.Right); row.Children.Add(shortcut);
                row.Children.Add(IconLabel(command.Name, command.Icon));
                list.Items.Add(new ListBoxItem { Content = row, Tag = command });
            }
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }
        StudioCommand? selectedCommand = null;
        void Accept()
        {
            if (list.SelectedItem is ListBoxItem { Tag: StudioCommand command })
            {
                selectedCommand = command;
                dialog.DialogResult = true;
            }
        }
        input.TextChanged += (_, _) => Populate();
        input.KeyDown += (_, args) =>
        {
            if (args.Key == WpfKey.Down && list.Items.Count > 0)
            { list.SelectedIndex = Math.Min(list.Items.Count - 1, list.SelectedIndex + 1); list.ScrollIntoView(list.SelectedItem); args.Handled = true; }
            else if (args.Key == WpfKey.Up && list.Items.Count > 0)
            { list.SelectedIndex = Math.Max(0, list.SelectedIndex - 1); list.ScrollIntoView(list.SelectedItem); args.Handled = true; }
            else if (args.Key == WpfKey.Enter) { Accept(); args.Handled = true; }
        };
        list.MouseDoubleClick += (_, _) => Accept();
        list.KeyDown += (_, args) => { if (args.Key == WpfKey.Enter) { Accept(); args.Handled = true; } };
        dialog.PreviewKeyDown += (_, args) => { if (args.Key == WpfKey.Escape) dialog.Close(); };
        dialog.Loaded += (_, _) => input.Focus();
        Populate();
        if (dialog.ShowDialog() == true) selectedCommand?.Execute();
    }
}
