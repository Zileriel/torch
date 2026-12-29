using System.Text.Json;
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
    private readonly TreeView tree = new();
    private Dictionary<string,string> folders = new();
    private readonly HashSet<string> folded = [];
    private string LibraryFile => Path.Combine(projectRoot,".torch-editor","folders.json");
    private void LoadLibrary()
    {
        folders = new(); folded.Clear(); assets = []; tree.Items.Clear();
        try { if (File.Exists(LibraryFile)) folders = JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(LibraryFile)) ?? new(); }
        catch (Exception ex) when (ex is IOException or JsonException) { Status.Text = ex.Message; }
    }
    private void SaveLibrary() => AtomicFile.Write(LibraryFile, JsonSerializer.Serialize(folders,new JsonSerializerOptions { WriteIndented=true }));
    private static Button ActionIcon(string icon,string title,Action action)
    {
        var b = Button(title,action); b.Tag=icon; b.Content=null; b.ToolTip=title;
        b.Style=(Style)Application.Current.FindResource("IconButton"); b.Padding=new(5);
        System.Windows.Automation.AutomationProperties.SetName(b,title);
        return b;
    }
    private static string LabelOf(IndexedAsset a)
    {
        var name=Path.GetFileNameWithoutExtension(a.RelativePath);
        return a.RelativePath.EndsWith(".json",StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(name) : name;
    }
    private static readonly Dictionary<string,string> Categories = new()
    {
        ["Image"]="Sprites", ["Object"]="Objects", ["Tileset"]="Tilesets", ["Tile map"]="Tile maps",
        ["Audio"]="Sounds", ["Script"]="Scripts", ["Shader"]="Shaders", ["Timeline"]="Animations",
        ["State machine"]="State machines", ["UI layout"]="UI layouts", ["Audio mixer"]="Audio mixers"
    };
    private static void MenuAction(ContextMenu menu,string title,Action action)
    {
        var entry=new MenuItem { Header=title }; entry.Click+=(_,_)=>action(); menu.Items.Add(entry);
    }
    private void RenderAssets()
    {
        tree.Items.Clear();
        var query=assetSearch.Text.Trim();
        var visible=assets.Where(a=>query.Length==0 || a.RelativePath.Contains(query,StringComparison.OrdinalIgnoreCase) ||
            Categories.GetValueOrDefault(a.Kind,a.Kind).Contains(query,StringComparison.OrdinalIgnoreCase) ||
            a.Tags.Any(t=>t.Contains(query,StringComparison.OrdinalIgnoreCase))).ToArray();
        foreach(var (kind,title) in Categories)
        {
            var files=visible.Where(a=>a.Kind==kind).ToArray();
            if(query.Length>0 && files.Length==0) continue;
            void Folder(ItemsControl parent,string key,string label,int depth)
            {
                var row=IconLabel(label, depth==0 ? AssetIcon(kind) : "folder");
                var members=files.Where(a=>folders.GetValueOrDefault(a.RelativePath,kind)==key).ToArray();
                var badge=Text("   "+(depth==0 ? files.Length : members.Length),11,"#98A4B5"); row.Children.Add(badge);
                var node=new TreeViewItem { Header=row, IsExpanded=query.Length>0 || !folded.Contains(key), AllowDrop=true };
                node.Selected+=(_,e)=>{if(e.Source==node){ activeAsset=null; selected=null; StopBrush(); RefreshSelection(); }};
                node.Collapsed+=(_,e)=>{if(e.Source==node) folded.Add(key);};
                node.Expanded+=(_,e)=>{if(e.Source==node) folded.Remove(key);};
                var menu=new ContextMenu();
                MenuAction(menu,"New folder",()=>Guard(()=>
                {
                    if(PromptName("New folder","New folder") is not {} name) return;
                    CheckName(name);
                    var path=key+"/"+name; folders["@"+path]=key; folded.Remove(key); SaveLibrary(); RenderAssets();
                }));
                if(depth>0) MenuAction(menu,"Remove empty folder",()=>Guard(()=>
                {
                    if(folders.ContainsValue(key)) throw new InvalidDataException("Move the contents first.");
                    folders.Remove("@"+key); SaveLibrary(); RenderAssets();
                }));
                node.ContextMenu=menu;
                node.DragOver+=(_,e)=>{e.Effects=e.Data.GetData("StudioAsset") is IndexedAsset a && a.Kind==kind ? DragDropEffects.Move : DragDropEffects.None; e.Handled=true;};
                node.Drop+=(_,e)=>
                {
                    e.Handled=true;
                    if(e.Data.GetData("StudioAsset") is IndexedAsset a && a.Kind==kind)
                        Guard(()=>{folders[a.RelativePath]=key; folded.Remove(key); SaveLibrary(); RenderAssets();});
                };
                parent.Items.Add(node);
                foreach(var sub in folders.Where(p=>p.Key.StartsWith('@') && p.Value==key && p.Key[1..].StartsWith(key+"/",StringComparison.Ordinal)).OrderBy(p=>p.Key))
                    Folder(node,sub.Key[1..],Path.GetFileName(sub.Key),depth+1);
                foreach(var a in members) node.Items.Add(AssetNode(a));
            }
            Folder(tree,kind,title,0);
        }
        assetInfo.Text=$"{visible.Length} assets    ·    Enter to open    ·    F2 to rename";
    }
    private TreeViewItem AssetNode(IndexedAsset a)
    {
        var row=new DockPanel { Background=System.Windows.Media.Brushes.Transparent };
        var open=ActionIcon("open","Open editor",()=>{Select(); OpenAsset(a);}); open.Padding=new(2); open.Margin=new(0);
        DockPanel.SetDock(open,Dock.Right); row.Children.Add(open);
        FrameworkElement icon=Icon(AssetIcon(a.Kind),a.Kind switch { "Script"=>"#87B6EF","Shader"=>"#CDA4FF","Audio"=>"#75D3B7","Object"=>"#F49770",_=>"#E6BC76" },18);
        if(a.Kind=="Image") Guard(()=>icon=new Image { Source=ReadBitmap(Path.Combine(projectRoot,a.RelativePath),32),Width=20,Height=20 });
        icon.Margin=new(0,0,8,0); row.Children.Add(icon);
        row.Children.Add(Text(LabelOf(a)));
        var node=new TreeViewItem { Tag=a,Header=row,ToolTip=a.RelativePath };
        void Select()
        {
            StopBrush(); activeAsset=a; selected=null; RefreshSelection(); ShowAssetInfo(a);
        }
        node.Selected+=(_,_)=>Select();
        Point start=new();
        row.MouseLeftButtonDown+=(_,e)=>
        {
            start=e.GetPosition(tree);
            if(node.IsSelected) Select();
            if(e.ClickCount==2) { e.Handled=true; BeginRename(node,a); }
        };
        row.MouseMove+=(_,e)=>
        {
            if(node.IsSelected && e.LeftButton==MouseButtonState.Pressed && Mouse.Captured==null && (e.GetPosition(tree)-start).Length>5)
                DragDrop.DoDragDrop(row,new DataObject("StudioAsset",a),DragDropEffects.Copy|DragDropEffects.Move);
        };
        var menu=new ContextMenu();
        MenuAction(menu,"Open editor",()=>OpenAsset(a));
        MenuAction(menu,"Rename    F2",()=>BeginRename(node,a));
        MenuAction(menu,"Edit tags",()=>EditTags(a));
        if(a.Kind=="Image")
        {
            MenuAction(menu,"Create object",()=>MakeDefinition(a,false));
            MenuAction(menu,"Create tileset",()=>MakeDefinition(a,true));
        }
        node.ContextMenu=menu;
        return node;
    }
    private void Guard(Action action)
    {
        try { action(); }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or JsonException or NotSupportedException or FormatException)
        { Status.Text=ex.Message; }
    }
    private static void CheckName(string name)
    {
        if(string.IsNullOrWhiteSpace(name)||name.EndsWith('.')||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new InvalidDataException("Use a valid file name.");
    }
    private void BeginRename(TreeViewItem node,IndexedAsset a)
    {
        if(node.Header is TextBox) return;
        var old=node.Header;
        var input=new TextBox { Text=LabelOf(a),MinWidth=125,Padding=new(4,2,4,2) };
        node.Header=input;
        input.Loaded+=(_,_)=>{ input.Focus(); input.SelectAll(); };
        input.LostKeyboardFocus+=(_,_)=>node.Header=old;
        input.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (WpfKey.Enter or WpfKey.Escape)) return;
            e.Handled=true; node.Header=old;
            if(e.Key==WpfKey.Enter && input.Text.Trim()!=LabelOf(a)) Guard(()=>RenameAsset(a,input.Text.Trim()));
        };
    }
    private void RenameAsset(IndexedAsset a,string name)
    {
        CheckName(name);
        var source=Path.Combine(projectRoot,a.RelativePath);
        var dest=Path.Combine(Path.GetDirectoryName(source)!,name+Path.GetFileName(source)[LabelOf(a).Length..]);
        if(editors.ContainsKey(source)) throw new InvalidDataException("Close this asset's editor before renaming.");
        var relative=Path.GetRelativePath(projectRoot,dest).Replace('\\','/');
        AssetRename.Move(projectRoot,a.RelativePath,relative,editors.Values.Where(e=>e.Dirty).Select(e=>e.FilePath));
        document.RemapAsset(a.RelativePath,relative);
        StopBrush(); Viewport.InvalidateVisual();
        if(assets.Any(x=>x.Kind=="Script" && x.Dependencies.Contains(a.RelativePath,StringComparer.OrdinalIgnoreCase)))
            Log("Review script references to "+a.RelativePath+" after renaming to "+relative);
        if(folders.Remove(a.RelativePath,out var folder)) { folders[relative]=folder; SaveLibrary(); }
        var tags=ProjectIndex.ReadTags(projectRoot);
        if(tags.Remove(a.RelativePath,out var values))
        {
            tags[relative]=values; AtomicFile.Write(Path.Combine(projectRoot,".torch-editor","tags.json"),JsonSerializer.Serialize(tags));
        }
        activeAsset=a with { RelativePath=relative }; RefreshInspector(); _=Reindex();
    }
    private static BitmapImage ReadBitmap(string file,int width=0)
    {
        var b=new BitmapImage(); b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad;
        b.CreateOptions=BitmapCreateOptions.IgnoreImageCache; b.DecodePixelWidth=width; b.UriSource=new Uri(file); b.EndInit(); b.Freeze(); return b;
    }
    private void CreateResource()
    {
        var menu=new ContextMenu();
        MenuAction(menu,"Import sprites or sounds…",ImportAsset);
        foreach(var kind in new[]{"Sprite","Object","Script","Shader","Tile map","Timeline","State machine","UI layout","Audio mixer"})
            MenuAction(menu,"New "+kind,()=>Guard(()=>
            {
                if(kind is not ("Object" or "Script" or "Shader" or "Sprite")) { NewStructured(kind); return; }
                if(PromptName("Create "+kind,"New"+kind.Replace(" ","")) is not {} name) return;
                CheckName(name);
                var path=Path.Combine(projectRoot,name+(kind switch {"Object"=>".object.json","Script"=>".cs","Sprite"=>".png",_=>".frag"}));
                using(var stream=File.Open(path,FileMode.CreateNew,FileAccess.Write))
                {
                    if(kind=="Sprite")
                    {
                        var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(32,32,96,96,System.Windows.Media.PixelFormats.Bgra32,null,new byte[4096],128))); encoder.Save(stream);
                    }
                    else
                    {
                        using var writer=new StreamWriter(stream);
                        writer.Write(kind switch { "Object"=>"{\"type\":\"editor.shape\",\"texture\":\"\",\"size\":[32,32]}", "Script"=>"// "+name+"\n",_=>"#version 330\nout vec4 color;\nvoid main() { color = vec4(1.0); }\n" });
                    }
                }
                OpenAuthoringFile(path,ProjectIndex.Kind(path)); _=Reindex();
            }));
        menu.IsOpen=true;
    }
    private void MakeDefinition(IndexedAsset image,bool tiles)
    {
        Guard(()=>
        {
            if(PromptName(tiles ? "Create tileset":"Create object",LabelOf(image)) is not {} name) return;
            CheckName(name);
            var b=ReadBitmap(Path.Combine(projectRoot,image.RelativePath));
            var obj=new JsonObject { ["texture"]=image.RelativePath,["size"]=new JsonArray(b.PixelWidth,b.PixelHeight) };
            if(tiles) obj["tileSize"]=Math.Min(16,Math.Min(b.PixelWidth,b.PixelHeight)); else obj["type"]="editor.shape";
            var path=Path.Combine(projectRoot,name+(tiles?".tileset.json":".object.json"));
            using(var file=File.Open(path,FileMode.CreateNew,FileAccess.Write)) JsonSerializer.Serialize(file,obj,new JsonSerializerOptions{WriteIndented=true});
            OpenAuthoringFile(path,ProjectIndex.Kind(path)); _=Reindex();
        });
    }
}
