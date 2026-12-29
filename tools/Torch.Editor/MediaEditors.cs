using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Torch.Editor.StudioUi;

namespace Torch.Editor;

internal sealed partial class AuthoringEditor
{
    private readonly string projectRoot;
    private DateTime mediaStamp;
    private bool mediaDirty;
    private WriteableBitmap? pixels;
    private MediaPlayer? player;
    private DispatcherTimer? clock;
    internal void CloseMedia() { clock?.Stop(); player?.Close(); }
    private static BitmapImage LoadImage(string file)
    {
        var b=new BitmapImage(); b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad;
        b.CreateOptions=BitmapCreateOptions.IgnoreImageCache; b.UriSource=new Uri(file); b.EndInit(); b.Freeze(); return b;
    }
    private bool SaveMedia()
    {
        if(!mediaDirty || pixels==null) return true;
        if(File.GetLastWriteTimeUtc(path)!=mediaStamp && MessageBox.Show("The image changed on disk. Overwrite it?","Save sprite",MessageBoxButton.YesNo)!=MessageBoxResult.Yes) return false;
        BitmapEncoder enc=Path.GetExtension(path).ToLowerInvariant() switch
        { ".bmp"=>new BmpBitmapEncoder(),".jpg" or ".jpeg"=>new JpegBitmapEncoder { QualityLevel=95 },_=>new PngBitmapEncoder() };
        enc.Frames.Add(BitmapFrame.Create(pixels));
        var tmp=path+"."+Guid.NewGuid()+".tmp";
        try
        {
            using(var output=File.Open(tmp,FileMode.CreateNew,FileAccess.Write)) enc.Save(output);
            File.Move(tmp,path,true);
        }
        finally { if(File.Exists(tmp)) File.Delete(tmp); }
        mediaStamp=File.GetLastWriteTimeUtc(path); mediaDirty=false; Message?.Invoke("Sprite saved"); return true;
    }
    private FrameworkElement SpriteView()
    {
        var bitmap=pixels=new WriteableBitmap(new FormatConvertedBitmap(LoadImage(path),PixelFormats.Bgra32,null,0));
        int w=bitmap.PixelWidth,h=bitmap.PixelHeight;
        var body=new DockPanel { Background=Brush("Shell") };
        var bar=new WrapPanel { Margin=new(10) }; DockPanel.SetDock(bar,Dock.Top); body.Children.Add(bar);
        var image=new Image { Source=bitmap,Stretch=Stretch.Fill,Cursor=Cursors.Cross };
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
        var board=new Border { Child=image,Margin=new(20),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center };
        var checks=new DrawingGroup();
        using(var dc=checks.Open())
        {
            dc.DrawRectangle(Color("#373E49"),null,new(0,0,20,20));
            dc.DrawRectangle(Color("#4B5360"),null,new(0,0,10,10)); dc.DrawRectangle(Color("#4B5360"),null,new(10,10,10,10));
        }
        board.Background=new DrawingBrush(checks) { TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new(0,0,20,20) };
        var zoom=new Slider { Minimum=.1,Maximum=32,Width=104,Value=Math.Clamp(400.0/Math.Max(w,h),.1,16),VerticalAlignment=VerticalAlignment.Center };
        void Resize() { image.Width=w*zoom.Value; image.Height=h*zoom.Value; }
        zoom.ValueChanged+=(_,_)=>Resize(); Resize();
        var ink=new TextBox { Text="#F47C54",Width=90,ToolTip="Hex color" };
        var history=new Stack<Dictionary<int,int>>(); var redo=new Stack<Dictionary<int,int>>();
        Dictionary<int,int> changes=new();
        int Read(int i) { int[] v=[0]; bitmap.CopyPixels(new Int32Rect(i%w,i/w,1,1),v,4,0); return v[0]; }
        void Write(int i,int v) => bitmap.WritePixels(new Int32Rect(i%w,i/w,1,1),new[]{v},4,0);
        void Restore(Stack<Dictionary<int,int>> from,Stack<Dictionary<int,int>> to)
        {
            if(!from.TryPop(out var patch)) return;
            to.Push(patch.Keys.ToDictionary(i=>i,Read));
            foreach(var (i,v) in patch) Write(i,v);
            mediaDirty=true;
        }
        bar.Children.Add(IconLabel($"{w} × {h} px    ","image")); bar.Children.Add(zoom);
        bar.Children.Add(Button("Undo",()=>Restore(history,redo))); bar.Children.Add(Button("Redo",()=>Restore(redo,history)));
        bar.Children.Add(Button("Save",()=>Save(),false)); bar.Children.Add(ink);
        var palette=new WrapPanel { Margin=new(12,0,12,10) };
        foreach(var hex in new[]{"#F47C54","#F3CF78","#98D092","#54C7C4","#74A8F0","#B69EEE","#F598BB","#FFFFFF","#18202B"})
        {
            var swatch=Button("",()=>ink.Text=hex,false); swatch.Background=Color(hex); swatch.Width=26; swatch.Height=26; palette.Children.Add(swatch);
        }
        palette.Children.Add(Text("   Left to draw    ·    Right to erase    ·    Alt to sample",11,"#A6B4C7"));
        DockPanel.SetDock(palette,Dock.Top); body.Children.Add(palette);
        int color=0,px=0,py=0;
        (int,int) PointAt(MouseEventArgs e)
        {
            var p=e.GetPosition(image); return (Math.Clamp((int)(p.X/zoom.Value),0,w-1),Math.Clamp((int)(p.Y/zoom.Value),0,h-1));
        }
        void Draw(MouseEventArgs e)
        {
            var (x,y)=PointAt(e); var n=Math.Max(1,Math.Max(Math.Abs(px-x),Math.Abs(py-y)));
            for(int j=0;j<=n;j++)
            {
                var i=(py+(y-py)*j/n)*w+px+(x-px)*j/n;
                if(!changes.ContainsKey(i)) changes[i]=Read(i);
                Write(i,color);
            }
            px=x; py=y; mediaDirty=true;
        }
        image.MouseDown+=(_,e)=>
        {
            (px,py)=PointAt(e);
            if(Keyboard.Modifiers==ModifierKeys.Alt) { ink.Text="#"+(Read(py*w+px)&0xffffff).ToString("X6"); return; }
            if(!int.TryParse(ink.Text.TrimStart('#'),System.Globalization.NumberStyles.HexNumber,null,out color)) { Message?.Invoke("Use a six-digit hex color."); return; }
            color=e.ChangedButton==WpfMouseButton.Right?0:color|unchecked((int)0xff000000);
            changes=new(); history.Push(changes); redo.Clear(); image.CaptureMouse(); Draw(e);
        };
        image.MouseMove+=(_,e)=>{if(image.IsMouseCaptured) Draw(e);};
        image.MouseUp+=(_,_)=>image.ReleaseMouseCapture();
        body.Children.Add(new ScrollViewer { Content=board,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        return body;
    }
    private FrameworkElement SoundView()
    {
        var panel=Stack(); var audio=player=new MediaPlayer(); var tick=clock=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(100) };
        panel.Children.Add(IconLabel(Path.GetFileName(path),"sound"));
        Section(panel,"TRANSPORT");
        var time=Text("Loading…",18); panel.Children.Add(time);
        var seek=new Slider { Minimum=0,Maximum=1,Margin=new(0,14,0,14),IsMoveToPointEnabled=true };
        panel.Children.Add(seek);
        if(Path.GetExtension(path).Equals(".wav",StringComparison.OrdinalIgnoreCase))
        {
            var waveform=Waveform(seek);
            if(waveform!=null) panel.Children.Add(waveform);
        }
        var actions=new WrapPanel();
        actions.Children.Add(Button("Play",()=>{audio.Play(); tick.Start();},false));
        actions.Children.Add(Button("Pause",()=>{audio.Pause();tick.Stop();}));
        actions.Children.Add(Button("Stop",()=>{audio.Stop();seek.Value=0;tick.Stop();}));
        var loop=new CheckBox { Content="Loop",Margin=new(12,0,0,0) }; actions.Children.Add(loop); panel.Children.Add(actions);
        Section(panel,"PREVIEW MIX");
        var volume=new Slider { Minimum=0,Maximum=1,Value=.5,Margin=new(0,8,0,12) };
        var rate=new Slider { Minimum=.5,Maximum=2,Value=1,TickFrequency=.1,IsSnapToTickEnabled=true,Margin=new(0,8,0,10) };
        var gain=Text("Volume   50%"); var speed=Text("Speed   1×");
        panel.Children.Add(gain); panel.Children.Add(volume); panel.Children.Add(speed); panel.Children.Add(rate);
        volume.ValueChanged+=(_,_)=>{ audio.Volume=volume.Value; gain.Text=$"Volume   {volume.Value:P0}"; };
        rate.ValueChanged+=(_,_)=>{ audio.SpeedRatio=rate.Value; speed.Text=$"Speed   {rate.Value:F1}×"; };
        bool syncingSeek=false;
        void Report()=>time.Text=$"{seek.Value:F2} s    /    {seek.Maximum:F2} s";
        audio.MediaOpened+=(_,_)=>{ if(audio.NaturalDuration.HasTimeSpan) seek.Maximum=audio.NaturalDuration.TimeSpan.TotalSeconds; Report(); };
        audio.MediaFailed+=(_,e)=>{tick.Stop();time.Text="Playback unavailable. Check your Windows audio codecs.";};
        audio.MediaEnded+=(_,_)=>{audio.Stop(); if(loop.IsChecked==true) audio.Play(); else {tick.Stop();seek.Value=0;} };
        seek.ValueChanged+=(_,_)=>{if(!syncingSeek) audio.Position=TimeSpan.FromSeconds(seek.Value); Report();};
        tick.Tick+=(_,_)=>{syncingSeek=true; seek.Value=audio.Position.TotalSeconds; syncingSeek=false;};
        panel.Unloaded+=(_,_)=>{audio.Pause();tick.Stop();};
        audio.Open(new Uri(path)); return new ScrollViewer { Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
    }
    private FrameworkElement? Waveform(Slider seek)
    {
        using var reader=new BinaryReader(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite));
        var stream=reader.BaseStream;
        if(stream.Length<44 || reader.ReadUInt32()!=0x46464952) return null;
        stream.Position=12;
        int stride=0,rate=0;
        while(stream.Position+8<=stream.Length)
        {
            uint chunk=reader.ReadUInt32(),length=reader.ReadUInt32();
            var end=stream.Position+length;
            if(end>stream.Length) return null;
            if(chunk==0x20746d66 && length>=16)
            {
                if(reader.ReadUInt16()!=1) return null;
                stride=reader.ReadUInt16()*2; rate=reader.ReadInt32();
                stream.Position+=6;
                if(reader.ReadUInt16()!=16) return null;
            }
            if(chunk==0x61746164 && stride>0 && rate>0 && length>=stride)
            {
                long start=stream.Position,frames=length/stride;
                var body=new StackPanel();
                var plot=new Canvas { Width=640,Height=128,Background=Brush("Shell"),Cursor=Cursors.Hand };
                for(int i=0;i<320;i++)
                {
                    double peak=0;
                    for(int j=0;j<20;j++)
                    {
                        stream.Position=start+frames*(20*i+j)/6400*stride;
                        peak=Math.Max(peak,Math.Abs((double)reader.ReadInt16())/32768);
                    }
                    var line=new Border { Background=Color("#72BAAD"),Width=1.5,Height=1+peak*124 };
                    Canvas.SetLeft(line,i*2); Canvas.SetTop(line,64-line.Height/2); plot.Children.Add(line);
                }
                plot.MouseLeftButtonDown+=(_,e)=>seek.Value=seek.Maximum*e.GetPosition(plot).X/640;
                body.Children.Add(new Viewbox { Child=plot,Stretch=Stretch.Fill,Height=110 });
                var controls=new WrapPanel();
                double from=0,to=(double)frames/rate;
                var range=Text("",12,"#ACC4CE");
                void Show()=>range.Text=$"   {from:F2} – {to:F2} s";
                controls.Children.Add(Button("Set in",()=>{from=Math.Min(to,seek.Value);Show();}));
                controls.Children.Add(Button("Set out",()=>{to=Math.Max(from,seek.Value);Show();}));
                controls.Children.Add(Button("Export clip",()=>
                {
                    long first=(long)(from*rate),last=Math.Min(frames,(long)Math.Round(to*rate));
                    if(first>=last) return;
                    var save=new Microsoft.Win32.SaveFileDialog { Filter="PCM WAV|*.wav",FileName=Path.GetFileNameWithoutExtension(path)+"-clip.wav",InitialDirectory=projectRoot };
                    if(save.ShowDialog()!=true || save.FileName.Equals(path,StringComparison.OrdinalIgnoreCase)) return;
                    try
                    {
                        using var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
                        input.Position=start+first*stride;
                        using var output=new BinaryWriter(File.Create(save.FileName));
                        long count=(last-first)*stride;
                        output.Write(0x46464952); output.Write((uint)(count+36)); output.Write(0x45564157);
                        output.Write(0x20746d66); output.Write(16); output.Write((short)1); output.Write((short)(stride/2));
                        output.Write(rate); output.Write(rate*stride); output.Write((short)stride); output.Write((short)16);
                        output.Write(0x61746164); output.Write((uint)count);
                        byte[] buffer=new byte[65536];
                        while(count>0)
                        {
                            int bytes=(int)Math.Min(count,buffer.Length);
                            input.ReadExactly(buffer,0,bytes); output.Write(buffer,0,bytes); count-=bytes;
                        }
                        Message?.Invoke("Exported "+save.FileName);
                    }
                    catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { Message?.Invoke(ex.Message); }
                },false));
                controls.Children.Add(range); Show(); body.Children.Add(controls); return body;
            }
            stream.Position=end+length%2;
        }
        return null;
    }
    private FrameworkElement DefinitionView(JsonObject obj)
    {
        var stack=Stack(); stack.Children.Add(IconLabel(kind=="Object"?"Object prototype":"Tile atlas",kind=="Object"?"scene":"grid"));
        Section(stack,"SOURCE SPRITE");
        var preview=new Image { Height=190,Margin=new(0,8,0,12) };
        RenderOptions.SetBitmapScalingMode(preview,BitmapScalingMode.NearestNeighbor);
        var choices=new ComboBox { ItemsSource=Torch.Editor.Core.ProjectIndex.Scan(projectRoot).Where(a=>a.Kind=="Image").Select(a=>a.RelativePath).ToArray(),SelectedItem=String(obj,"texture") };
        void Show()
        {
            if(choices.SelectedItem is not string file) return;
            var bitmap=LoadImage(Path.Combine(projectRoot,file)); preview.Source=bitmap;
            obj["texture"]=file; obj["size"]=new JsonArray(bitmap.PixelWidth,bitmap.PixelHeight);
        }
        choices.SelectionChanged+=(_,_)=>{Show();Publish();}; stack.Children.Add(choices); stack.Children.Add(preview); Show();
        var key=kind=="Object"?"type":"tileSize";
        Section(stack,kind=="Object"?"REGISTERED TYPE ID":"TILE SIZE IN PIXELS");
        var field=new TextBox { Text=String(obj,key) };
        field.TextChanged+=(_,_)=>{ if(key=="type") obj[key]=field.Text; else if(int.TryParse(field.Text,out var n)&&n>0) obj[key]=n; else return; Publish(); };
        stack.Children.Add(field);
        return new ScrollViewer { Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
    }
}
