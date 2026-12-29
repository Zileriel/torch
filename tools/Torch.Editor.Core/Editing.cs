using System.Text.Json.Nodes;

namespace Torch.Editor.Core;

public static class Editing
{
    // Pointer movement is measured in world space. Round the absolute origin once,
    // using the same operation during preview, placement and release.
    public static double Snap(double value, int step, bool enabled) =>
        enabled ? Math.Round(value / Math.Max(1,step), MidpointRounding.AwayFromZero)*Math.Max(1,step) : value;

    public static void MoveBefore<T>(IList<T> items,T item,T target,bool after=false)
    {
        if(EqualityComparer<T>.Default.Equals(item,target)||!items.Contains(target)||!items.Remove(item)) return;
        items.Insert(items.IndexOf(target)+(after?1:0),item);
    }
    public static string Layer(JsonObject item) =>
        item["state"] is JsonObject s && s["resourceKind"]?.ToString()=="Background" ? "Background" : SceneDocument.LayerOf(item);

    public static void Reorder(SceneDocument scene,int source,int target,bool after)
    {
        var a=scene.Find(source); var b=scene.Find(target);
        if(a==null||b==null||a==b||Layer(a)!=Layer(b)) return;
        scene.Edit(_=>{
            var peers=scene.Objects.OfType<JsonObject>().Where(o=>Layer(o)==Layer(a))
                .OrderByDescending(o=>o["renderLayer"]?.GetValue<int>()??0)
                .ThenByDescending(o=>o["drawOrder"]?.GetValue<int>()??0).ToList();
            MoveBefore(peers,a,b,after);
            var layer=b["renderLayer"]?.GetValue<int>()??0;
            a["renderLayer"]=layer;
            for(int i=0;i<peers.Count;i++) peers[i]["drawOrder"]=peers.Count-i;
        });
    }
    public static void Attach(JsonObject obj,string sprite,int width,int height)
    {
        if(ProjectIndex.Kind(sprite)!="Image") throw new ArgumentException("Drop a sprite here.");
        obj["texture"]=sprite;
        obj["size"]=new JsonArray(width,height);
    }
    public static void AddWidget(SceneDocument scene,string type,int x,int y)
    {
        if(type is not ("Label" or "Button" or "Panel")) throw new ArgumentException("Unsupported UI element.");
        scene.Edit(root=>{
            root["ui"]??=new JsonArray();
            var items=root["ui"]!.AsArray();
            int number=1;
            while(items.Any(w=>w?["name"]?.ToString()==type+number)) number++;
            items.Add(new JsonObject { ["type"]=type,["name"]=type+number,["text"]=type,["x"]=x,["y"]=y,
                ["width"]=128,["height"]=36 });
        });
    }
}
