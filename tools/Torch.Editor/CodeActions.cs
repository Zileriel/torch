using System.Windows;
using System.Windows.Controls;
using Torch.Editor.Core;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

public partial class MainWindow
{
    private async Task CodeAction(AuthoringEditor editor, string action, int position)
    {
        if (editor.Code is not { } surface) return;
        var buffers = editors.Values.Where(e => e.Code is not null && e.FilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(e => e.FilePath, e => e.Code!.TextValue, StringComparer.OrdinalIgnoreCase);
        var root = projectRoot;
        string? name = null;
        if (action == "rename")
        {
            name = PromptName();
            if (string.IsNullOrWhiteSpace(name)) return;
        }
        Status.Text = "Analyzing C#…";
        try
        {
            if (action == "complete")
            {
                var result = await Task.Run(async () => { using var service = new CSharpServices(root, buffers); return await service.Complete(editor.FilePath, position); });
                surface.ShowCompletions(result);
            }
            else if (action == "definition")
            {
                var result = await Task.Run(async () => { using var service = new CSharpServices(root, buffers); return await service.Definition(editor.FilePath, position); });
                if (result is { } target)
                {
                    OpenAuthoringFile(target.Path, "Script");
                    if (editors.TryGetValue(target.Path, out var dest)) dest.Code?.SelectPosition(target.Start);
                }
                else Status.Text = "No source definition found.";
            }
            else if (action == "diagnostics")
            {
                var result = await Task.Run(async () => { using var service = new CSharpServices(root, buffers); return await service.Diagnostics(editor.FilePath); });
                if (result.Count == 0) { Status.Text = "No C# diagnostics."; return; }
                var menu = new ContextMenu { PlacementTarget = surface };
                foreach (var diagnostic in result.Take(100))
                {
                    var item = new MenuItem { Header = diagnostic.Message };
                    item.Click += (_, _) => surface.SelectPosition(diagnostic.Start); menu.Items.Add(item);
                }
                menu.IsOpen = true;
            }
            else if (action == "rename")
            {
                var changes = await Task.Run(async () => { using var service = new CSharpServices(root, buffers); return await service.Rename(editor.FilePath, position, name!); });
                foreach (var (file, change) in changes)
                {
                    var current = editors.TryGetValue(file, out var open) && open.Code is not null ? open.Code.TextValue : File.ReadAllText(file);
                    if (current != change.Before) throw new InvalidOperationException("A source file changed during rename. Try again.");
                }
                foreach (var (file, change) in changes)
                {
                    if (editors.TryGetValue(file, out var open) && open.Code is not null) open.Code.ReplaceText(change.After);
                    else AtomicFile.Write(file, change.After);
                }
                Status.Text = $"Renamed symbol in {changes.Count} files.";
            }
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException or NotSupportedException)
        { Status.Text = "C#: " + ex.Message; }
    }

    private string? PromptName()
    {
        var dialog = new Window { Title = "Rename symbol", Width = 370, Height = 155, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var stack = Stack(); stack.Children.Add(Text("New symbol name"));
        var input = new TextBox { Margin = new(0, 7, 0, 5) }; stack.Children.Add(input);
        stack.Children.Add(Button("Rename references", () => { if (!string.IsNullOrWhiteSpace(input.Text)) dialog.DialogResult = true; }, false));
        dialog.Content = stack; dialog.Loaded += (_, _) => input.Focus();
        return dialog.ShowDialog() == true ? input.Text.Trim() : null;
    }
}
