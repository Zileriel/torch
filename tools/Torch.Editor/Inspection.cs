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
        Section(inspector,"SCENE SIZE  /  WORLD UNITS");
        inspector.Children.Add(Text($"{document.Objects.Count} objects    ·    {document.Groups.Count} groups"));
        var world=Viewport.Room;
        static int Dimension(double value,int limit)
        {
            if(value<1 || value>limit || value!=Math.Truncate(value)) throw new ArgumentException($"Use a whole number between 1 and {limit}.");
            return (int)value;
        }
        void ResizeRoom(double w,double h)
        {
            document.Edit(root=>root["sceneSize"]=new JsonArray(Dimension(w,10000000),Dimension(h,10000000)));
            Viewport.Frame();
        }
        NumberField("Width",JsonValue.Create(world.Width),v=>ResizeRoom(v,world.Height));
        NumberField("Height",JsonValue.Create(world.Height),v=>ResizeRoom(world.Width,v));
        Section(inspector,"CAMERA RESOLUTION  /  PX");
        var camera=document.Root["camera"] as JsonObject;
        var pos=SceneViewport.Pair(camera?["position"]);
        void SetCamera(string key,JsonNode value) => document.Edit(root=>
        {
            root["camera"]??=new JsonObject { ["position"]=new JsonArray(0,0),["zoom"]=1,["enabled"]=true,["layerMask"]=uint.MaxValue,["order"]=0 };
            root["camera"]![key]=value;
        });
        var view=camera?["viewport"] as JsonArray;
        int x=view?[0]?.GetValue<int>()??0, y=view?[1]?.GetValue<int>()??0;
        int width=view?[2]?.GetValue<int>()??960, height=view?[3]?.GetValue<int>()??540;
        void Resolution(double w,double h)
        {
            SetCamera("viewport",new JsonArray(x,y,Dimension(w,8192-x),Dimension(h,8192-y)));
            Viewport.Frame();
        }
        NumberField("Width px",JsonValue.Create(width),v=>Resolution(v,height));
        NumberField("Height px",JsonValue.Create(height),v=>Resolution(width,v));
        var presets=new ComboBox { Margin=new(0,4,0,4),ToolTip="Set camera resolution" };
        presets.Items.Add("Custom");
        var resolutions=new[]{(320,180),(640,360),(960,540),(1280,720),(1920,1080),(2560,1440),(3840,2160)};
        foreach(var (w,h) in resolutions) presets.Items.Add($"{w} × {h}");
        presets.SelectedIndex=Array.IndexOf(resolutions,(width,height))+1;
        presets.SelectionChanged+=(_,_)=>{
            if(presets.SelectedIndex<1) return;
            var (w,h)=resolutions[presets.SelectedIndex-1];
            Guard(()=>{Resolution(w,h); Refresh();});
        };
        inspector.Children.Add(presets);
        inspector.Children.Add(Button("Match scene to resolution",()=>Change(()=>ResizeRoom(width,height)),false));
        Section(inspector,"CAMERA VIEW");
        NumberField("Center X",JsonValue.Create(pos[0]),v=>SetCamera("position",new JsonArray(v,pos[1])));
        NumberField("Center Y",JsonValue.Create(pos[1]),v=>SetCamera("position",new JsonArray(pos[0],v)));
        NumberField("Zoom",camera?["zoom"]??JsonValue.Create(1),v=>SetCamera("zoom",v>=.001 && v<=1000?v:throw new ArgumentException("Zoom must be between 0.001 and 1000.")));
        var enabled=new CheckBox { Content="Camera enabled",IsChecked=camera?["enabled"]?.GetValue<bool>()??true,Margin=new(0,8,0,6) };
        enabled.Click+=(_,_)=>Change(()=>SetCamera("enabled",enabled.IsChecked==true)); inspector.Children.Add(enabled);
        var bounds=Viewport.CameraBounds;
        inspector.Children.Add(Text($"Visible area   {bounds.Width:0.##} × {bounds.Height:0.##} units",12,"#95C6F2"));
        var clear=camera?["clearColor"] as JsonArray;
        Field("Clear hex",clear==null?"":$"#{clear[0]!.GetValue<int>():X2}{clear[1]!.GetValue<int>():X2}{clear[2]!.GetValue<int>():X2}",value=>{
            if(string.IsNullOrWhiteSpace(value)) { document.Edit(root=>root["camera"]?.AsObject().Remove("clearColor")); return; }
            var rgb=value.Trim().TrimStart('#');
            if(rgb.Length!=6||!int.TryParse(rgb,System.Globalization.NumberStyles.HexNumber,null,out var n)) throw new ArgumentException("Enter #RRGGBB.");
            SetCamera("clearColor",new JsonArray(n>>16,(n>>8)&255,n&255,255));
        });
        Section(inspector,"WORKSPACE");
        NumberField("Snap step",JsonValue.Create(Viewport.SnapStep),v=>Viewport.SnapStep=Dimension(v,4096));
        var guides=new CheckBox { Content="Scene and camera guides", IsChecked=Viewport.Guides, Margin=new(0,5,0,8) };
        guides.Click+=(_,_)=>{Viewport.Guides=guides.IsChecked==true; Viewport.InvalidateVisual();}; inspector.Children.Add(guides);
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
