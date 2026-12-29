using System.Text.Json;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Torch.Editor.Core;

public sealed record IndexedAsset(string RelativePath, string Kind, long Bytes, string[] Tags, string[] Dependencies);

public static partial class ProjectIndex
{
    private static readonly HashSet<string> Excluded = new(StringComparer.OrdinalIgnoreCase)
        { ".git", ".torch-editor", "bin", "obj", ".vs", "node_modules", ".agents", ".codex", "artifacts" };
    private static readonly ConcurrentDictionary<string, (long Ticks, long Length, string[] References)> Cache = new(StringComparer.OrdinalIgnoreCase);
    [GeneratedRegex("[\"']([^\"'\\r\\n]+\\.(?:png|jpg|jpeg|bmp|wav|ogg|mp3|json|cs|glsl|vert|frag))[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex References();

    public static string Kind(string path) => path.ToLowerInvariant() switch
    {
        var p when p.EndsWith(".object.json") => "Object",
        var p when p.EndsWith(".tileset.json") => "Tileset",
        var p when p.EndsWith(".scene.json") => "Scene",
        var p when p.EndsWith(".tilemap.json") => "Tile map",
        var p when p.EndsWith(".timeline.json") => "Timeline",
        var p when p.EndsWith(".state.json") => "State machine",
        var p when p.EndsWith(".ui.json") => "UI layout",
        var p when p.EndsWith(".audio.json") => "Audio mixer",
        var p when p.EndsWith(".cs") => "Script",
        var p when p.EndsWith(".png") || p.EndsWith(".jpg") || p.EndsWith(".jpeg") || p.EndsWith(".bmp") => "Image",
        var p when p.EndsWith(".wav") || p.EndsWith(".ogg") || p.EndsWith(".mp3") => "Audio",
        var p when p.EndsWith(".glsl") || p.EndsWith(".vert") || p.EndsWith(".frag") => "Shader",
        var p when p.EndsWith(".json") => "JSON",
        _ => "File"
    };

    public static IReadOnlyList<IndexedAsset> Scan(string directory)
    {
        var root = Path.GetFullPath(directory);
        var tags = ReadTags(root);
        var paths = new List<string>();
        void Walk(string dir)
        {
            foreach (var item in Directory.EnumerateFileSystemEntries(dir))
            {
                var attr = File.GetAttributes(item);
                if ((attr & FileAttributes.ReparsePoint) != 0) continue;
                if ((attr & FileAttributes.Directory) != 0)
                {
                    if (!Excluded.Contains(Path.GetFileName(item))) Walk(item);
                }
                else paths.Add(Path.GetRelativePath(root, item).Replace('\\', '/'));
            }
        }
        Walk(root);
        var known = paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new List<IndexedAsset>();
        foreach (var relative in paths.Order(StringComparer.OrdinalIgnoreCase))
        {
            var full = Path.Combine(root, relative);
            var info = new FileInfo(full);
            var size = info.Length;
            var kind = Kind(relative);
            var dependencies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (size < 2_000_000 && kind is not ("Image" or "Audio" or "File"))
            {
                var ticks = info.LastWriteTimeUtc.Ticks;
                if (!Cache.TryGetValue(full, out var cached) || cached.Ticks != ticks || cached.Length != size)
                {
                    cached = (ticks, size, References().Matches(File.ReadAllText(full)).Select(m => m.Groups[1].Value).ToArray());
                    if (Cache.Count > 100_000) Cache.Clear();
                    Cache[full] = cached;
                }
                foreach (var value in cached.References)
                {
                    var reference = value.Replace('\\', '/');
                    var local = Path.GetRelativePath(root, Path.GetFullPath(Path.Combine(Path.GetDirectoryName(full)!, reference))).Replace('\\', '/');
                    if (known.Contains(local) && !string.Equals(local, relative, StringComparison.OrdinalIgnoreCase)) dependencies.Add(local);
                    else if (known.Contains(reference) && !string.Equals(reference, relative, StringComparison.OrdinalIgnoreCase)) dependencies.Add(reference);
                }
            }
            result.Add(new(relative, kind, size, tags.GetValueOrDefault(relative) ?? [], dependencies.Order().ToArray()));
        }
        return result;
    }

    public static Dictionary<string, string[]> ReadTags(string root)
    {
        var path = Path.Combine(root, ".torch-editor", "tags.json");
        return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(path)) ?? new() : new();
    }
    public static void SetTags(string root, string relative, IEnumerable<string> values)
    {
        var tags = ReadTags(root);
        tags[relative] = values.Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        AtomicFile.Write(Path.Combine(root, ".torch-editor", "tags.json"),
            JsonSerializer.Serialize(tags, new JsonSerializerOptions { WriteIndented = true }));
    }
}
