using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Torch.Editor.Core;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

public partial class MainWindow
{
    private static void SeedResources(string target)
    {
        var folder=Path.Combine(target,"Garden");
        if(Directory.Exists(folder)) return;
        Directory.CreateDirectory(folder);
        void Sprite(string name,int width,int height,IEnumerable<PixelRect> rects)
        {
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())
                foreach(var r in rects)
                    if(r.Width>0 && r.Height>0) dc.DrawRectangle(Color(r.Color),null,new Rect(r.X,r.Y,r.Width,r.Height));
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream=File.Open(Path.Combine(folder,name+".png"),FileMode.CreateNew);
            encoder.Save(stream);
        }
        Sprite("Oak",48,56,PixelArt.Build("tree",44,48,3));
        Sprite("SupplyBox",32,32,PixelArt.Build("crate",28,28));
        var terrain=new List<PixelRect>();
        string[] colors=["#597956","#A49379","#4A869A","#78614F","#809E64","#B9AF90","#61A5AE","#98775B"];
        for(int i=0;i<8;i++)
        {
            int x=i%4*32,y=i/4*32;
            terrain.Add(new(x,y,32,32,colors[i]));
            for(int j=0;j<12;j++) terrain.Add(new(x+j*13%28,y+j*7%29,4,2,j%2==0?"#32000000":"#30FFFFFF"));
        }
        Sprite("Terrain",128,64,terrain);
        File.WriteAllText(Path.Combine(folder,"Ground.tileset.json"),"""{"texture":"Garden/Terrain.png","tileSize":32,"size":[128,64]}""");
        File.WriteAllText(Path.Combine(folder,"SupplyBox.object.json"),"""{"type":"editor.shape","texture":"Garden/SupplyBox.png","size":[32,32]}""");
    }
}
