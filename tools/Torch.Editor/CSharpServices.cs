using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Rename;
using Microsoft.CodeAnalysis.Text;

namespace Torch.Editor;

/// <summary>Builds a local Roslyn workspace from project sources and current editor buffers.</summary>
internal sealed class CSharpServices : IDisposable
{
    private readonly AdhocWorkspace workspace;
    private readonly Dictionary<string, DocumentId> ids = new(StringComparer.OrdinalIgnoreCase);
    public Solution Solution => workspace.CurrentSolution;
    public CSharpServices(string root, IReadOnlyDictionary<string, string> buffers)
    {
        var assemblies = MefHostServices.DefaultAssemblies.Concat(new[]
        {
            Assembly.Load("Microsoft.CodeAnalysis.Features"), Assembly.Load("Microsoft.CodeAnalysis.CSharp.Features"),
            Assembly.Load("Microsoft.CodeAnalysis.CSharp.Workspaces")
        }).Distinct();
        workspace = new AdhocWorkspace(MefHostServices.Create(assemblies));
        var project = ProjectId.CreateNewId();
        var solution = workspace.CurrentSolution.AddProject(ProjectInfo.Create(project, VersionStamp.Create(),
            "Torch project", "TorchProject", LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
            parseOptions: new CSharpParseOptions(LanguageVersion.Preview)));
        var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator)
            .Concat(Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll"))
            .Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var file in references)
            try { solution = solution.AddMetadataReference(project, MetadataReference.CreateFromFile(file)); }
            catch (BadImageFormatException) { }
        var sources = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(p => !Path.GetRelativePath(root, p).Split(Path.DirectorySeparatorChar)
                .Any(s => s is "bin" or "obj" or ".git" or ".agents" or ".codex")).Take(1000)
            .Concat(buffers.Keys).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var file in sources)
        {
            var full = Path.GetFullPath(file);
            if (!buffers.TryGetValue(full, out var text))
            {
                if (!File.Exists(full)) continue;
                text = File.ReadAllText(full);
            }
            var id = DocumentId.CreateNewId(project);
            ids[full] = id;
            solution = solution.AddDocument(id, Path.GetFileName(full), SourceText.From(text), filePath: full);
        }
        if (!workspace.TryApplyChanges(solution)) throw new InvalidOperationException("Could not initialize C# workspace.");
    }
    public Document? Document(string path) => ids.TryGetValue(Path.GetFullPath(path), out var id) ? Solution.GetDocument(id) : null;
    public async Task<IReadOnlyList<(string Label, string Text, int Start, int Length)>> Complete(string path, int position)
    {
        var doc = Document(path);
        if (doc is null) return [];
        var service = CompletionService.GetService(doc);
        if (service is null) return [];
        var list = await service.GetCompletionsAsync(doc, position);
        if (list is null) return [];
        var result = new List<(string, string, int, int)>();
        foreach (var item in list.ItemsList.Take(60))
        {
            var change = await service.GetChangeAsync(doc, item);
            var edit = change.TextChange;
            result.Add((item.DisplayText, edit.NewText ?? "", edit.Span.Start, edit.Span.Length));
        }
        return result;
    }
    public async Task<(string Path, int Start)?> Definition(string path, int position)
    {
        var doc = Document(path);
        if (doc is null) return null;
        var symbol = await SymbolFinder.FindSymbolAtPositionAsync(doc, position);
        if (symbol is null) return null;
        var source = await SymbolFinder.FindSourceDefinitionAsync(symbol, Solution) ?? symbol;
        var location = source.Locations.FirstOrDefault(l => l.IsInSource);
        return location?.SourceTree?.FilePath is { } file ? (file, location.SourceSpan.Start) : null;
    }
    public async Task<IReadOnlyDictionary<string, (string Before, string After)>> Rename(string path, int position, string name)
    {
        var doc = Document(path) ?? throw new InvalidOperationException("Source is outside the workspace.");
        var symbol = await SymbolFinder.FindSymbolAtPositionAsync(doc, position)
            ?? throw new InvalidOperationException("Place the caret on a C# symbol.");
        if (!symbol.Locations.Any(l => l.IsInSource)) throw new InvalidOperationException("This symbol is defined outside the project.");
        var updated = await Renamer.RenameSymbolAsync(Solution, symbol, new SymbolRenameOptions(), name);
        var changes = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        foreach (var project in updated.GetChanges(Solution).GetProjectChanges())
            foreach (var id in project.GetChangedDocuments())
            {
                var changed = updated.GetDocument(id)!;
                if (changed.FilePath is { } file)
                    changes[file] = ((await Solution.GetDocument(id)!.GetTextAsync()).ToString(), (await changed.GetTextAsync()).ToString());
            }
        return changes;
    }
    public async Task<IReadOnlyList<(int Start, string Message)>> Diagnostics(string path)
    {
        var doc = Document(path);
        if (doc is null) return [];
        var model = await doc.GetSemanticModelAsync();
        return model?.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .Select(d => (d.Location.SourceSpan.Start, d.Id + ": " + d.GetMessage())).ToArray() ?? [];
    }
    public void Dispose() => workspace.Dispose();
}
