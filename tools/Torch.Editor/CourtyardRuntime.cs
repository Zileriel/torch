using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Raylib_cs;
using Torch;
using Torch.Editor.Core;
using EngineColor = Torch.Color;

namespace Torch.Editor;

internal sealed class CourtyardRuntime(string scenePath) : Game
{
    public static void Run(string path)
    {
        using var json=JsonDocument.Parse(File.ReadAllText(path));
        var width=960; var height=540;
        if(json.RootElement.TryGetProperty("camera",out var camera) && camera.TryGetProperty("viewport",out var view))
        {
            width=checked(view[0].GetInt32()+view[2].GetInt32());
            height=checked(view[1].GetInt32()+view[3].GetInt32());
        }
        if(width is <1 or >8192 || height is <1 or >8192) throw new InvalidDataException("Preview resolution must fit within 8192 × 8192.");
        new Engine(new GameConfig
    {
        Title = "Torch · Courtyard runtime", Width = Math.Min(width,1280), Height = Math.Min(height,720),
        View = new ViewSettings(width,height) { IntegerScale=false },
        AssetDirectory = Path.GetDirectoryName(Path.GetFullPath(path))!, EnableEditorInspection = true
    }).Run(new CourtyardRuntime(path));
    }

    protected override void OnStart()
    {
        var registry = new ObjectRegistry();
        registry.Register("courtyard.ground", () => new Ground());
        registry.Register("courtyard.building", () => new Building());
        registry.Register("courtyard.tree", () => new Tree());
        registry.Register("courtyard.crate", () => new Crate());
        registry.Register("courtyard.actor", () => new Actor());
        registry.Register("editor.shape", () => new Shape(this));
        using var stream = File.OpenRead(scenePath);
        SceneSerializer.LoadInto(Scene, stream, registry);
        using var data = JsonDocument.Parse(File.ReadAllText(scenePath));
        if (data.RootElement.TryGetProperty("ui", out var widgets))
        {
            var layout = new Torch.Tooling.UiLayoutAsset
            {
                Width = Scene.ViewSize.X, Height = Scene.ViewSize.Y,
                Elements = widgets.Deserialize<Torch.Tooling.UiLayoutElement[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []
            };
            layout.Instantiate(Scene.UI);
        }
        Scene.Logger.Information("Scene loaded.");
    }

    private abstract class ArtObject(string defaultKind,CourtyardRuntime? owner=null) : GameObject, ISceneSerializable
    {
        private Texture2D? sprite;
        private Rectangle region;
        private string kind = defaultKind;
        private Vector2 size = new(32, 32);
        private int seed = 1;
        private IReadOnlyList<PixelRect> drawing = [];
        public JsonElement SaveState() => JsonSerializer.SerializeToElement(new { kind, size = new[] { size.X, size.Y }, seed });
        public void LoadState(JsonElement state)
        {
            if (state.TryGetProperty("kind", out var k)) kind = k.GetString() ?? kind;
            if (state.TryGetProperty("size", out var s)) size = new(s[0].GetSingle(), s[1].GetSingle());
            if (state.TryGetProperty("seed", out var n)) seed = n.GetInt32();
            if(owner!=null && state.TryGetProperty("texture",out var file) && file.ValueKind==JsonValueKind.String &&
                owner.LoadSprite(file.GetString()!) is {} texture)
            {
                sprite=texture;
                region=state.TryGetProperty("source",out var offset)
                    ? new Rectangle(offset[0].GetSingle(),offset[1].GetSingle(),size.X,size.Y)
                    : new Rectangle(0,0,texture.Width,texture.Height);
                return;
            }
            drawing = PixelArt.Build(kind, Math.Clamp(size.X, 1, 2000), Math.Clamp(size.Y, 1, 2000), seed);
        }
        protected override void OnDraw()
        {
            var m = Transform.WorldMatrix;
            var sx = MathF.Sqrt(m.M11 * m.M11 + m.M12 * m.M12);
            var sy = MathF.Sqrt(m.M21 * m.M21 + m.M22 * m.M22);
            var rotation = MathF.Atan2(m.M12, m.M11) * 180 / MathF.PI;
            if(sprite is {} texture)
            {
                Raylib.DrawTexturePro(texture,region,new Rectangle(m.M31,m.M32,size.X*sx,size.Y*sy),Vector2.Zero,rotation,new Raylib_cs.Color(255,255,255,255));
                return;
            }
            foreach (var r in drawing)
            {
                if (r.Width <= 0 || r.Height <= 0) continue;
                var p = Vector2.Transform(new((float)r.X, (float)r.Y), m);
                var rgb = Convert.ToInt32(r.Color[1..], 16);
                var color = new Raylib_cs.Color((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)255);
                Raylib.DrawRectanglePro(new Rectangle(p.X, p.Y, (float)r.Width * sx, (float)r.Height * sy), Vector2.Zero, rotation, color);
            }
        }
    }
    private sealed class Ground() : ArtObject("ground");
    private sealed class Building() : ArtObject("building");
    private sealed class Tree() : ArtObject("tree");
    private sealed class Crate() : ArtObject("crate");
    private readonly Dictionary<string, Texture2D> textures = new();
    protected override void OnStop()
    {
        foreach(var texture in textures.Values) Raylib.UnloadTexture(texture);
        textures.Clear();
    }
    private Texture2D? LoadSprite(string name)
    {
        if(textures.TryGetValue(name,out var cached)) return cached;
        var root=Path.GetDirectoryName(Path.GetFullPath(scenePath))!;
        var full=Path.GetFullPath(Path.Combine(root,name));
        var relative=Path.GetRelativePath(root,full);
        if(Path.IsPathRooted(relative)||relative.StartsWith(".."+Path.DirectorySeparatorChar)||!File.Exists(full)) return null;
        var texture=Raylib.LoadTexture(full);
        if(texture.Width<=0) return null;
        textures[name]=texture; return texture;
    }
    private sealed class Shape(CourtyardRuntime game) : ArtObject("shape",game);
    private sealed class Actor() : ArtObject("actor")
    {
        protected override void OnUpdate(float deltaTime)
        {
            float x = (Input.IsDown(Torch.Key.D) || Input.IsDown(Torch.Key.Right) ? 1 : 0) - (Input.IsDown(Torch.Key.A) || Input.IsDown(Torch.Key.Left) ? 1 : 0);
            float y = (Input.IsDown(Torch.Key.S) || Input.IsDown(Torch.Key.Down) ? 1 : 0) - (Input.IsDown(Torch.Key.W) || Input.IsDown(Torch.Key.Up) ? 1 : 0);
            var direction = new Vector2(x, y);
            if (direction.LengthSquared() > 0) Transform.Position += Vector2.Normalize(direction) * 120 * deltaTime;
        }
    }
}
