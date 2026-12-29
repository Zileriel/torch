using System.Numerics;
using Torch;
using Torch.Animation;
using Torch.Audio;
using Torch.Physics;
using Torch.Tilemaps;
using Torch.UI;

new Engine(new GameConfig { Title = "Torch - Isometric Explorer", Width = 960, Height = 540,
    AssetDirectory = AppContext.BaseDirectory })
    .Run(new IsometricGame());

sealed class IsometricGame : Game
{
    private IsometricTileMap map = null!;
    private IsoPlayer player = null!;
    private UiLabel hint = null!;
    private Texture avatarTexture = null!;
    private AudioClip selectSound = null!;

    protected override void OnStart()
    {
        var tileSet = new TileSet()
            .Add(0, new TileDefinition(new(74, 124, 92)) { SideDepth = 8 })
            .Add(1, new TileDefinition(new(107, 120, 144), IsSolid: true) { SideDepth = 12 })
            .Add(2, new(new(151, 139, 94), IsSolid: true));
        var authored = new IsometricTileMap(14, 10, 64, 32, tileSet, elevationStep: 12);
        for (var y = 0; y < authored.Height; y++)
            for (var x = 0; x < authored.Width; x++)
                if (x == 0 || y == 0 || x == authored.Width - 1 || y == authored.Height - 1)
                    authored.SetTile(x, y, 1);
        for (var y = 3; y <= 5; y++)
            for (var x = 6; x <= 8; x++)
            {
                authored.SetTile(x, y, 2);
                authored.SetElevation(x, y, 1 + (x == 7 && y == 4 ? 1 : 0));
            }
        using var data = new MemoryStream();
        authored.Save(data);
        data.Position = 0;
        map = IsometricTileMap.Load(data, tileSet);
        var center = IsometricProjection.TileToWorld((map.Width - 1) / 2f, (map.Height - 1) / 2f,
            map.TileWidth, map.TileHeight);
        map.Transform.Position = -center;
        Scene.Add(map);

        avatarTexture = Texture.Solid(32, 32, Color.White);
        selectSound = Scene.Audio.LoadSound("Assets/select.wav");
        player = Scene.Add(new IsoPlayer(map, new(3, 4), avatarTexture));
        Scene.Camera.Position = player.Transform.Position;
        hint = Scene.UI.Root.Add(new UiLabel
        {
            Text = "WASD / arrows: move on the grid   •   click: pick a tile",
            Position = new(18, 18), Width = 500, Height = 32, FontSize = 18,
            Tint = Color.White
        });
        Scene.Add(new Picker(map, player, hint, selectSound));
    }

    protected override void OnStop() => avatarTexture.Dispose();

    private sealed class Picker(IsometricTileMap map, IsoPlayer player, UiLabel hint, AudioClip selectSound) : GameObject
    {
        protected override void OnUpdate(float deltaTime)
        {
            _ = deltaTime;
            Scene!.Camera.Position = player.Transform.Position;
            if (!Input.WasMousePressed(MouseButton.Left))
                return;
            var screenCenter = new Vector2(480, 270);
            var world = Input.MousePosition - screenCenter + Scene.Camera.Position;
            if (map.PickTile(world) is { } tile)
            {
                hint.Text = $"Picked ({tile.X}, {tile.Y}) at elevation {map.GetElevation(tile.X, tile.Y)}";
                Scene.Audio.Play(selectSound, Scene.Audio.Effects, volume: 0.45f);
            }
            else
                hint.Text = "No tile under pointer";
        }
    }

    private sealed class IsoPlayer(IsometricTileMap map, Vector2 tile, Texture texture) : GameObject
    {
        private readonly InputMap input = new();
        private PhysicsBody body = null!;

        protected override void OnStart()
        {
            input.Bind("left", Key.A); input.Bind("left", Key.Left);
            input.Bind("right", Key.D); input.Bind("right", Key.Right);
            input.Bind("up", Key.W); input.Bind("up", Key.Up);
            input.Bind("down", Key.S); input.Bind("down", Key.Down);
            Transform.Position = map.TileToWorld((int)tile.X, (int)tile.Y);
            body = Scene!.Physics.CreateBody(this);
            body.AddCircle(9, density: 1);
            body.LinearDamping = 8;
            body.FixedRotation = true;
            var sprite = new AnimatedSprite(texture);
            sprite.Scale = new Vector2(0.625f);
            var frame = new TextureRegion(0, 0, texture.Width, texture.Height);
            sprite.AddState("idle", new SpriteAnimation([
                new(frame, 0.24f, new Color(80, 190, 255)),
                new(frame, 0.24f, new Color(115, 215, 255))
            ]));
            Scene.Add(sprite);
            sprite.Transform.SetParent(Transform);
            sprite.Play("idle");
        }

        protected override void OnFixedUpdate(float deltaTime)
        {
            _ = deltaTime;
            var x = (input.IsDown("right") ? 1 : 0) - (input.IsDown("left") ? 1 : 0);
            var y = (input.IsDown("down") ? 1 : 0) - (input.IsDown("up") ? 1 : 0);
            var direction = new Vector2((x - y) * map.TileWidth * 0.5f, (x + y) * map.TileHeight * 0.5f);
            if (direction.LengthSquared() > 0)
                direction = Vector2.Normalize(direction);
            body.LinearVelocity = direction * 130;
        }

    }
}
