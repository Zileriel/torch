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
    public static void Run(string path) => new Engine(new GameConfig
    {
        Title = "Torch · Courtyard runtime", Width = 960, Height = 540,
        AssetDirectory = Path.GetDirectoryName(Path.GetFullPath(path))!, EnableEditorInspection = true
    }).Run(new CourtyardRuntime(path));

    protected override void OnStart()
    {
        var registry = new ObjectRegistry();
        registry.Register("courtyard.ground", () => new Ground());
        registry.Register("courtyard.building", () => new Building());
        registry.Register("courtyard.tree", () => new Tree());
        registry.Register("courtyard.crate", () => new Crate());
        registry.Register("courtyard.actor", () => new Actor());
        registry.Register("editor.shape", () => new Shape());
        using var stream = File.OpenRead(scenePath);
        SceneSerializer.LoadInto(Scene, stream, registry);
        Scene.Logger.Information("Courtyard loaded. Move the explorer with WASD or arrow keys.");
    }

    private abstract class ArtObject(string defaultKind) : GameObject, ISceneSerializable
    {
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
            drawing = PixelArt.Build(kind, Math.Clamp(size.X, 1, 2000), Math.Clamp(size.Y, 1, 2000), seed);
        }
        protected override void OnDraw()
        {
            var m = Transform.WorldMatrix;
            var sx = MathF.Sqrt(m.M11 * m.M11 + m.M12 * m.M12);
            var sy = MathF.Sqrt(m.M21 * m.M21 + m.M22 * m.M22);
            var rotation = MathF.Atan2(m.M12, m.M11) * 180 / MathF.PI;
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
    private sealed class Shape() : ArtObject("shape");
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
