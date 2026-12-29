using System.Text.Json;
using System.Text.Json.Nodes;

namespace Torch.Editor.Core;

public static class AssetRename
{
    // Only rewrite resource fields. A display name, comment or script literal may have a different meaning.
    public static bool Rewrite(JsonNode? node,string previous,string next)
    {
        bool changed=false;
        if(node is JsonArray array)
            foreach(var child in array) changed |= Rewrite(child,previous,next);
        if(node is JsonObject obj)
            foreach(var (key,value) in obj.ToArray())
            {
                if(key is "resource" or "texture" or "script" or "object" && value is JsonValue text && text.TryGetValue<string>(out var path) &&
                    string.Equals(path.Replace('\\','/'),previous,StringComparison.OrdinalIgnoreCase))
                { obj[key]=next; changed=true; }
                else changed |= Rewrite(value,previous,next);
            }
        return changed;
    }

    public static void Move(string root,string previous,string next,IEnumerable<string> dirtyFiles)
    {
        string Full(string relative)
        {
            var path=Path.GetFullPath(Path.Combine(root,relative));
            var local=Path.GetRelativePath(root,path);
            if(Path.IsPathRooted(local)||local.StartsWith(".."+Path.DirectorySeparatorChar)) throw new ArgumentException("Expected a project asset.");
            return path;
        }
        var from=Full(previous); var to=Full(next);
        var dirty=dirtyFiles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var writes=new List<(string Path,string Before,string After)>();
        foreach(var asset in ProjectIndex.Scan(root))
        {
            if(asset.RelativePath==previous || asset.Kind is not ("Scene" or "Object" or "Tileset")) continue;
            var file=Full(asset.RelativePath);
            var original=File.ReadAllText(file);
            if(!original.Contains(Path.GetFileName(previous),StringComparison.OrdinalIgnoreCase) && !original.Contains("\\u")) continue;
            var data=JsonNode.Parse(original);
            if(!Rewrite(data,previous,next)) continue;
            if(dirty.Contains(file)) throw new InvalidOperationException("Save dependent edits first: "+asset.RelativePath);
            writes.Add((file,original,data!.ToJsonString(new JsonSerializerOptions{WriteIndented=true})));
        }
        File.Move(from,to);
        var applied=0;
        try
        {
            foreach(var write in writes)
            {
                if(File.ReadAllText(write.Path)!=write.Before) throw new IOException("File changed during rename: "+write.Path);
                AtomicFile.Write(write.Path,write.After); applied++;
            }
        }
        catch
        {
            File.Move(to,from);
            for(int i=applied-1;i>=0;i--) AtomicFile.Write(writes[i].Path,writes[i].Before);
            throw;
        }
    }
}
