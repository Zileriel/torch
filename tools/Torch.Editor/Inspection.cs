using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using Torch.Editor.Core;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

public partial class MainWindow
{
    private void InspectScene()
    {
        inspector.Children.Add(IconLabel(SceneLabel.Text,"scene"));
        Section(inspector,"SCENE");
        inspector.Children.Add(Text($"{document.Objects.Count} objects    ·    {document.Groups.Count} groups"));
        Section(inspector,"CAMERA");
        var camera=document.Root["camera"] as JsonObject;
        var pos=SceneViewport.Pair(camera?["position"]);
        void SetCamera(string key,JsonNode value) => document.Edit(root=>
        {
            root["camera"]??=new JsonObject { ["position"]=new JsonArray(0,0),["zoom"]=1,["enabled"]=true,["layerMask"]=uint.MaxValue,["order"]=0 };
            root["camera"]![key]=value;
        });
        NumberField("Center X",JsonValue.Create(pos[0]),v=>SetCamera("position",new JsonArray(v,pos[1])));
        NumberField("Center Y",JsonValue.Create(pos[1]),v=>SetCamera("position",new JsonArray(pos[0],v)));
        NumberField("Zoom",camera?["zoom"]??JsonValue.Create(1),v=>SetCamera("zoom",v>0?v:throw new ArgumentException("Zoom must be positive.")));
        var enabled=new CheckBox { Content="Camera enabled",IsChecked=camera?["enabled"]?.GetValue<bool>()??true,Margin=new(0,8,0,6) };
        enabled.Click+=(_,_)=>Change(()=>SetCamera("enabled",enabled.IsChecked==true)); inspector.Children.Add(enabled);
        Section(inspector,"WORKSPACE");
        inspector.Children.Add(Button("Frame scene",()=>Viewport.Frame(),false));
        inspector.Children.Add(Button("Scene schema",ShowSchema));
    }
    private void InspectAsset(IndexedAsset a)
    {
        inspector.Children.Add(IconLabel(LabelOf(a),AssetIcon(a.Kind)));
        var path=Path.Combine(projectRoot,a.RelativePath);
        var info=Text($"{Categories[a.Kind]}   ·   {a.Bytes/1024.0:F1} KB",12,"#ACBACC"); info.Margin=new(0,7,0,6); inspector.Children.Add(info);
        var location=Text(a.RelativePath,11,"#A6B4C7"); location.ToolTip=a.RelativePath; inspector.Children.Add(location);
        Section(inspector,"RESOURCE");
        Guard(()=>
        {
            if(a.Kind=="Image")
            {
                var b=ReadBitmap(path);
                inspector.Children.Add(new Image { Source=b,Height=88,Margin=new(0,4,0,8) });
                inspector.Children.Add(Text($"{b.PixelWidth} × {b.PixelHeight} px   ·   {b.Format}"));
                inspector.Children.Add(Button("Create object",()=>MakeDefinition(a,false)));
                inspector.Children.Add(Button("Create tileset",()=>MakeDefinition(a,true)));
            }
            else if(a.Kind is "Script" or "Shader")
            {
                var lines=File.ReadAllLines(path);
                inspector.Children.Add(Text($"{lines.Length} lines   ·   {Path.GetExtension(path)}"));
                inspector.Children.Add(Button("Open in external IDE",()=>ExternalOpen(path)));
            }
            else if(a.Kind=="Audio") inspector.Children.Add(Text(Path.GetExtension(path)[1..].ToUpperInvariant()+"   ·   Open for playback controls"));
            else
            {
                var data=JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                foreach(var (key,value) in data)
                {
                    var detail=value is JsonArray arr && key!="size" ? arr.Count+" entries" : value?.ToString();
                    var line=Text($"{key}    {detail}",12); line.Margin=new(0,3,0,3); line.ToolTip=detail; inspector.Children.Add(line);
                }

                if(a.Kind=="Tileset") TilePalette(a,data);
            }
        });
        inspector.Children.Add(Button("Open editor",()=>OpenAsset(a),false));
        Section(inspector,"ORGANIZATION");
        inspector.Children.Add(Button(a.Tags.Length==0?"Add tags":string.Join(", ",a.Tags),()=>EditTags(a)));
        foreach(var dependency in a.Dependencies)
            inspector.Children.Add(Text("Uses   "+dependency,12));
        foreach(var owner in assets.Where(x=>x.Dependencies.Contains(a.RelativePath)))
            inspector.Children.Add(Text("Used by   "+owner.RelativePath,12));
    }
}
