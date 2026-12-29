using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Torch.Editor.Core;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

public partial class MainWindow
{
    private readonly WrapPanel layerBar=new() { Margin=new(7,6,4,0) };
    private string layer="All";
    private IndexedAsset? brushAsset;
    private string sheet="";
    private int tileSize,sourceX,sourceY;
    private readonly HashSet<(int X,int Y)> stroke=[];
    private bool painting,erase;
    private (int,int) lastCell;
    private void UpdateLayers()
    {
        Viewport.ActiveLayer=layer;
        foreach(var b in layerBar.Children.OfType<Button>())
        {
            b.Background=b.Content.ToString()==layer ? Brush("Selected") : Brush("Panel");
            b.Foreground=b.Content.ToString()==layer ? Brush("Accent") : Brush("Muted");
        }
    }
    private void InitializePlacement()
    {
        foreach(var name in new[]{"All","Instances","Assets","Tiles"})
        {
            var b=Button(name,()=>
            {
                StopBrush(); layer=name; UpdateLayers(); selected=null; activeAsset=null; RefreshSelection();
                CenterTabs.SelectedIndex=0;
            });
            b.Padding=new(7,5,7,5); b.Margin=new(1); b.FontSize=12;
            b.ToolTip=name switch { "Assets"=>"Drop sprites", "Instances"=>"Drop objects", "Tiles"=>"Drop a tileset to paint", _=>"Automatically route drops by asset type" };
            layerBar.Children.Add(b);
        }
        UpdateLayers();
        Viewport.DrawStroke=dc=>
        {
            if(!painting) return;
            var fill=Color(erase?"#99E86549":"#997FC7AC");
            var border=new System.Windows.Media.Pen(Brush("Text"),1);
            foreach(var (x,y) in stroke) dc.DrawRectangle(fill,border,new Rect(x,y,tileSize,tileSize));
        };
        Viewport.AllowDrop=true;
        bool Accept(DragEventArgs e)=>e.Data.GetData("StudioAsset") is IndexedAsset a &&
            SceneDocument.LayerFor(a.Kind) is {} target && (layer=="All"||layer==target);
        Viewport.DragOver+=(_,e)=>
        {
            e.Effects=Accept(e)?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true;
            Status.Text=Accept(e)?"Release to place on "+SceneDocument.LayerFor(((IndexedAsset)e.Data.GetData("StudioAsset")).Kind):
                "Choose Instances for objects, Assets for sprites or Tiles for tilesets.";
        };
        Viewport.Drop+=(_,e)=>
        {
            e.Handled=true;
            if(Accept(e)) Guard(()=>Place((IndexedAsset)e.Data.GetData("StudioAsset"),Viewport.ToWorld(e.GetPosition(Viewport))));
        };
        Viewport.PreviewMouseDown+=(_,e)=>
        {
            if(brushAsset==null || e.ChangedButton==WpfMouseButton.Middle) return;
            e.Handled=true; Viewport.Focus(); Viewport.CaptureMouse(); painting=true; erase=e.ChangedButton==WpfMouseButton.Right;
            stroke.Clear(); Sample(e.GetPosition(Viewport));
        };
        Viewport.PreviewMouseMove+=(_,e)=>{if(painting) Sample(e.GetPosition(Viewport));};
        Viewport.PreviewMouseUp+=(_,e)=>
        {
            if(!painting) return;
            e.Handled=true; painting=false; Viewport.ReleaseMouseCapture(); Guard(CommitStroke);
        };
        Viewport.LostMouseCapture+=(_,_)=>painting=false;
    }
    private void StopBrush()
    {
        brushAsset=null; painting=false; stroke.Clear(); Viewport.Cursor=Cursors.Arrow; Status.Text="Selection mode";
    }
    private void Sample(Point screen)
    {
        var p=Viewport.ToWorld(screen);
        var (x,y)=Cell(p);
        if(stroke.Count>0)
        {
            var (sx,sy)=lastCell;
            var steps=Math.Max(Math.Abs(x-sx),Math.Abs(y-sy))/tileSize;
            for(int i=1;i<steps;i++)
                stroke.Add((sx+(int)Math.Round((x-sx)*(double)i/steps/tileSize)*tileSize,sy+(int)Math.Round((y-sy)*(double)i/steps/tileSize)*tileSize));
        }
        lastCell=(x,y); stroke.Add(lastCell); Viewport.InvalidateVisual();
        Status.Text=$"{(erase?"Erase":"Paint")}   ·   {stroke.Count} cells   ·   Release to apply   ·   Esc to finish";
    }
    private (int,int) Cell(Point p)=>((int)Math.Floor(p.X/tileSize)*tileSize,(int)Math.Floor(p.Y/tileSize)*tileSize);
    private void CommitStroke()
    {
        if(brushAsset==null) return;
        document.PaintTiles(brushAsset.RelativePath,sheet,tileSize,sourceX,sourceY,stroke,erase);
        stroke.Clear(); Refresh(); Status.Text="Left drag to paint   ·   Right drag to erase   ·   Esc to finish";
    }
    private void StartBrush(IndexedAsset a,JsonObject data,int x,int y)
    {
        tileSize=data["tileSize"]!.GetValue<int>();
        if(tileSize<1) throw new InvalidDataException("Tile size must be positive.");
        CenterTabs.SelectedIndex=0; activeAsset=a; sheet=data["texture"]!.ToString(); sourceX=x; sourceY=y; brushAsset=a;
        layer="Tiles"; UpdateLayers(); CenterTabs.SelectedIndex=0; Viewport.Cursor=Cursors.Cross;
        RefreshHierarchy(); Status.Text=$"Tile {x/tileSize}, {y/tileSize}   ·   Paint with left, erase with right, Esc to exit";
    }
    private void TilePalette(IndexedAsset a,JsonObject data)
    {
        var size=data["tileSize"]?.GetValue<int>()??0;
        var path=TexturePath(data["texture"]?.ToString()??"");
        var image=ReadBitmap(path);
        if(size<1 || size>Math.Min(image.PixelWidth,image.PixelHeight)) throw new InvalidDataException("Tile size does not fit the sprite.");
        Section(inspector,"PICK A TILE");
        var picture=new Image { Source=image, Stretch=System.Windows.Media.Stretch.Fill,Width=204,Height=204.0*image.PixelHeight/image.PixelWidth,Cursor=Cursors.Cross };
        picture.MouseLeftButtonDown+=(_,e)=>
        {
            var p=e.GetPosition(picture);
            int x=(int)(p.X*image.PixelWidth/picture.Width)/size*size,y=(int)(p.Y*image.PixelHeight/picture.Height)/size*size;
            if(x+size<=image.PixelWidth && y+size<=image.PixelHeight) StartBrush(a,data,x,y);
        };
        inspector.Children.Add(picture);
        inspector.Children.Add(Button("Finish painting",StopBrush));
    }
    private string TexturePath(string relative)
    {
        var path=Path.GetFullPath(Path.Combine(projectRoot,relative));
        var rel=Path.GetRelativePath(projectRoot,path);
        if(Path.IsPathRooted(rel)||rel.StartsWith(".."+Path.DirectorySeparatorChar)||!File.Exists(path)) throw new InvalidDataException("Missing project sprite: "+relative);
        return path;
    }
    private void Place(IndexedAsset a,Point p)
    {
        StopBrush();
        var state=a.Kind=="Image"?new JsonObject { ["texture"]=a.RelativePath }:
            JsonNode.Parse(File.ReadAllText(Path.Combine(projectRoot,a.RelativePath))) as JsonObject ?? throw new InvalidDataException("Invalid asset definition.");
        if(a.Kind=="Tileset")
        {
            if(state["tileSize"]==null||state["texture"]==null) throw new InvalidDataException("Tileset needs a sprite and tile size.");
            var bmp=ReadBitmap(TexturePath(state["texture"]!.ToString()));
            if(state["tileSize"]!.GetValue<int>()>Math.Min(bmp.PixelWidth,bmp.PixelHeight)) throw new InvalidDataException("Tiles exceed sprite dimensions.");
            StartBrush(a,state,0,0); stroke.Add(Cell(p)); erase=false; CommitStroke(); return;
        }
        if(a.Kind=="Image")
        {
            var b=ReadBitmap(TexturePath(a.RelativePath)); state["size"]=new JsonArray(b.PixelWidth,b.PixelHeight);
        }
        state["resourceKind"]=a.Kind; state["resource"]=a.RelativePath;
        var size=SceneViewport.Pair(state["size"],32);
        double Snap(double n)=>Viewport.Snap?Math.Round(n/Viewport.SnapStep)*Viewport.SnapStep:n;
        selected=document.Add(LabelOf(a),state["type"]?.ToString()??"editor.shape",Snap(p.X-size[0]/2),Snap(p.Y-size[1]/2),state,a.Kind=="Image"?2:3);
        activeAsset=null; Refresh(); Status.Text="Placed "+LabelOf(a);
    }
}
