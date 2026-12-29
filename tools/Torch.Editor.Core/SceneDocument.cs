using System.Text.Json;
using System.Text.Json.Nodes;

namespace Torch.Editor.Core;

/// <summary>Edits the engine's version 1 scene format without discarding unknown fields.</summary>
public sealed class SceneDocument
{
    private readonly Stack<string> undo = new();
    private readonly Stack<string> redo = new();
    private string saved;
    public JsonObject Root { get; private set; }
    public string? Path { get; private set; }
    public JsonArray Objects => Root["objects"]!.AsArray();
    public bool Dirty => Serialize() != saved;
    public string SavedSnapshot => saved;
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    public SceneDocument(string json, string? path = null)
    {
        Root = Parse(json);
        Path = path;
        saved = Serialize();
    }

    public static SceneDocument Create() => new("""
        {"version":1,"camera":{"position":[0,0],"zoom":1,"order":0,"layerMask":4294967295,"enabled":true},"cameras":[],"objects":[]}
        """);

    private static JsonObject Parse(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException("Expected a scene object.");
        if (root["version"]?.GetValue<int>() != 1 || root["objects"] is not JsonArray objects)
            throw new InvalidDataException("Expected a version 1 Torch scene with an objects array.");
        var ids = new HashSet<int>();
        foreach (var node in objects)
        {
            if (node is not JsonObject obj || obj["id"] is null || !ids.Add(obj["id"]!.GetValue<int>()))
                throw new InvalidDataException("Scene object IDs must be unique.");
            if (obj["type"] is null || obj["name"] is null)
                throw new InvalidDataException("Each scene object needs a type and name.");
            var id = obj["id"]!.GetValue<int>();
            if (string.IsNullOrWhiteSpace(obj["type"]!.GetValue<string>()))
                throw new InvalidDataException($"Object {id}: type ID cannot be empty.");
            if (obj["renderLayer"] is { } layer && (layer.GetValue<int>() < 0 || layer.GetValue<int>() > 31))
                throw new InvalidDataException($"Object {id}: render layer must be between 0 and 31.");
            if (obj["rotation"] is null || !double.IsFinite(obj["rotation"]!.GetValue<double>()))
                throw new InvalidDataException($"Object {id}: rotation must be finite.");
            if (obj["tags"] is not JsonArray tags || tags.Any(t => t is null || t.GetValue<string>() is null))
                throw new InvalidDataException($"Object {id}: tags must be a string array.");
            foreach (var key in new[] { "position", "scale" })
                if (obj[key] is not JsonArray vector || vector.Count != 2 ||
                    vector.Any(v => v is null || !double.IsFinite(v.GetValue<double>())))
                    throw new InvalidDataException($"Object {obj["id"]}: invalid {key}.");
        }
        foreach (var node in objects)
        {
            var seen = new HashSet<int>();
            var current = node!.AsObject();
            while (current["parent"] is { } parent)
            {
                var id = parent.GetValue<int>();
                if (!seen.Add(id)) throw new InvalidDataException("Scene hierarchy contains a cycle.");
                current = objects.OfType<JsonObject>().FirstOrDefault(o => o["id"]!.GetValue<int>() == id)
                    ?? throw new InvalidDataException($"Missing parent {id}.");
            }
        }
        return root;
    }

    public void Edit(Action<JsonObject> change)
    {
        var before = Serialize();
        try
        {
            change(Root);
            _ = Parse(Serialize());
        }
        catch
        {
            Root = Parse(before);
            throw;
        }
        if (before == Serialize()) return;
        undo.Push(before);
        if (undo.Count > 200) TrimHistory();
        redo.Clear();
    }

    private void TrimHistory()
    {
        var recent = undo.Take(200).Reverse().ToArray();
        undo.Clear();
        foreach (var item in recent) undo.Push(item);
    }

    public int Add(string name, string type, double x = 0, double y = 0, JsonObject? state = null, int layer = 0)
    {
        var id = Objects.OfType<JsonObject>().Select(o => o["id"]!.GetValue<int>()).DefaultIfEmpty(-1).Max() + 1;
        Edit(root => root["objects"]!.AsArray().Add(new JsonObject
        {
            ["id"] = id, ["type"] = type, ["name"] = name, ["enabled"] = true,
            ["renderLayer"] = layer, ["drawOrder"] = 0,
            ["position"] = new JsonArray(x, y), ["scale"] = new JsonArray(1, 1),
            ["rotation"] = 0, ["tags"] = new JsonArray(),
            ["state"] = state?.DeepClone() ?? new JsonObject { ["kind"] = "shape", ["size"] = new JsonArray(32, 32), ["seed"] = 1 }
        }));
        return id;
    }

    public static string? LayerFor(string kind) => kind switch
    {
        "Object" => "Instances", "Image" => "Assets", "Tileset" => "Tiles", _ => null
    };

    public static string LayerOf(JsonObject obj) =>
        obj["state"] is JsonObject state ? LayerFor(state["resourceKind"]?.ToString() ?? "") ?? "Instances" : "Instances";

    public void PaintTiles(string source, string texture, int size, int sx, int sy,
        IEnumerable<(int X, int Y)> cells, bool erase)
    {
        if (size <= 0 || sx < 0 || sy < 0) throw new ArgumentOutOfRangeException(nameof(size));
        var points = cells.ToHashSet();
        Edit(_ =>
        {
            var next = Objects.OfType<JsonObject>().Select(o => o["id"]!.GetValue<int>()).DefaultIfEmpty(-1).Max() + 1;
            for (int i = Objects.Count - 1; i >= 0; i--)
            {
                var obj = Objects[i]!.AsObject();
                if (LayerOf(obj) != "Tiles") continue;
                var pos = obj["position"]!;
                if (points.Contains(((int)pos[0]!.GetValue<double>(), (int)pos[1]!.GetValue<double>()))) Objects.RemoveAt(i);
            }
            if (erase) return;
            foreach (var (x,y) in points)
            {
                Objects.Add(new JsonObject
                {
                    ["id"]=next++, ["name"]=System.IO.Path.GetFileNameWithoutExtension(source), ["type"]="editor.shape",
                    ["enabled"]=true, ["renderLayer"]=1, ["drawOrder"]=0, ["rotation"]=0, ["tags"]=new JsonArray(),
                    ["position"]=new JsonArray((double)x,(double)y), ["scale"]=new JsonArray(1,1),
                    ["state"]=new JsonObject { ["resourceKind"]="Tileset", ["resource"]=source, ["texture"]=texture,
                        ["size"]=new JsonArray(size,size), ["source"]=new JsonArray(sx,sy) }
                });
            }
        });
    }

    public JsonObject? Find(int id) => Objects.OfType<JsonObject>().FirstOrDefault(o => o["id"]!.GetValue<int>() == id);
    public sealed record SceneGroup(string Id, string Name);
    public IReadOnlyList<SceneGroup> Groups => (Root["editorGroups"] as JsonArray ?? new())
        .OfType<JsonObject>().Where(g => g["id"] is not null && g["name"] is not null)
        .Select(g => new SceneGroup(g["id"]!.GetValue<string>(), g["name"]!.GetValue<string>())).ToArray();

    public string AddGroup(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var id = Guid.NewGuid().ToString("N");
        Edit(root =>
        {
            if (root["editorGroups"] is not JsonArray groups) root["editorGroups"] = groups = new();
            groups.Add(new JsonObject { ["id"] = id, ["name"] = name.Trim() });
        });
        return id;
    }

    public void RenameGroup(string id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Edit(root =>
        {
            var group = (root["editorGroups"] as JsonArray ?? new()).OfType<JsonObject>()
                .FirstOrDefault(g => g["id"]?.GetValue<string>() == id)
                ?? throw new ArgumentException("Group not found.");
            group["name"] = name.Trim();
        });
    }

    public void RemoveGroup(string id) => Edit(root =>
    {
        var groups = root["editorGroups"] as JsonArray;
        if (groups is null) return;
        for (int i = groups.Count - 1; i >= 0; i--)
            if (groups[i]?["id"]?.GetValue<string>() == id) groups.RemoveAt(i);
        foreach (var obj in Objects.OfType<JsonObject>())
            if (obj["editorGroup"]?.GetValue<string>() == id) obj.Remove("editorGroup");
    });

    // Groups organize root objects without changing the engine's transform hierarchy.
    public void SetGroup(int id, string? groupId)
    {
        if (groupId is not null && !Groups.Any(g => g.Id == groupId)) throw new ArgumentException("Group not found.");
        var obj = Find(id) ?? throw new ArgumentException("Object not found.");
        if (obj["parent"] is not null) throw new ArgumentException("Only root objects can be assigned to groups.");
        Edit(_ =>
        {
            if (groupId is null) obj.Remove("editorGroup");
            else obj["editorGroup"] = groupId;
        });
    }
    public void Set(int id, string key, JsonNode? value) => Edit(_ =>
        (Find(id) ?? throw new KeyNotFoundException($"Object {id}")).SetValue(key, value?.DeepClone()));

    public void Delete(int id) => Edit(root =>
    {
        var objects = root["objects"]!.AsArray();
        var removed = new HashSet<int> { id };
        bool changed;
        do
        {
            changed = false;
            foreach (var obj in objects.OfType<JsonObject>())
                if (obj["parent"] is { } p && removed.Contains(p.GetValue<int>()))
                    changed |= removed.Add(obj["id"]!.GetValue<int>());
        } while (changed);
        for (var i = objects.Count - 1; i >= 0; i--)
            if (removed.Contains(objects[i]!["id"]!.GetValue<int>())) objects.RemoveAt(i);
    });

    public void RemapAsset(string previous,string next)
    {
        string Remap(string snapshot)
        {
            var root=Parse(snapshot);
            return AssetRename.Rewrite(root,previous,next) ? root.ToJsonString(new JsonSerializerOptions { WriteIndented=true }) : snapshot;
        }
        AssetRename.Rewrite(Root,previous,next);
        saved=Remap(saved);
        foreach(var stack in new[]{undo,redo})
        {
            var entries=stack.Reverse().Select(Remap).ToArray();
            stack.Clear();
            foreach(var entry in entries) stack.Push(entry);
        }
    }

    public void Undo()
    {
        if (!undo.TryPop(out var previous)) return;
        redo.Push(Serialize());
        Root = Parse(previous);
    }

    public void Redo()
    {
        if (!redo.TryPop(out var next)) return;
        undo.Push(Serialize());
        Root = Parse(next);
    }

    public string Serialize() => Root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    public void Save(string? path = null)
    {
        var destination = System.IO.Path.GetFullPath(path ?? Path ?? throw new InvalidOperationException("Choose a scene path."));
        AtomicFile.Write(destination, Serialize());
        Path = destination;
        saved = Serialize();
    }
}

internal static class JsonObjectExtensions
{
    public static void SetValue(this JsonObject obj, string key, JsonNode? value) => obj[key] = value;
}

public static class AtomicFile
{
    public static void Write(string path, string content)
    {
        var full = System.IO.Path.GetFullPath(path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        var temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, content);
            File.Move(temp, full, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
