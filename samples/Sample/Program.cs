using System.Numerics;
using Torch;
using Torch.Physics;
using Torch.Tilemaps;
using Torch.UI;

new Engine(new GameConfig { Title = "Torch - Explorer", Width = 960, Height = 540 })
    .Run(new ExplorerGame());

sealed class ExplorerGame : Game
{
    private readonly HashSet<GameObject> collected = [];
    private Player player = null!;
    private UiPanel menu = null!;
    private UiButton menuButton = null!;
    private UiButton pauseButton = null!;
    private UiLabel scoreLabel = null!;
    private UiPanel hud = null!;
    private bool playing;

    protected override void OnStart()
    {
        var tiles = new TileSet()
            .Add(0, new(new(56, 83, 72)))
            .Add(1, new(new(101, 111, 132), IsSolid: true));
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "level.json");
        using (var stream = File.OpenRead(path))
        {
            var map = TileMap.Load(stream, tiles);
            map.Transform.Position = new(-map.Width * map.TileSize / 2, -map.Height * map.TileSize / 2);
            Scene.Add(map);
        }

        player = Scene.Add(new Player(() => playing, OnCollision));
        foreach (var position in new[] { new Vector2(-176, -144), new Vector2(208, -80), new Vector2(-48, 144), new Vector2(272, 144) })
            Scene.Add(new Gem(position));
        Scene.Camera.Position = player.Transform.Position;
        BuildInterface();
    }

    private void OnCollision(PhysicsContact contact)
    {
        if (contact.OtherCollider.Tag != "gem" || !collected.Add(contact.OtherBody.Owner))
            return;
        scoreLabel.Text = $"Gems: {collected.Count} / 4";
        contact.OtherBody.Enabled = false;
    }

    private void BuildInterface()
    {
        Scene.UI.Theme.ButtonBackground = new(50, 72, 98);
        Scene.UI.Theme.ButtonHover = new(73, 110, 150);
        menu = Scene.UI.Root.Add(new UiPanel
        {
            MinimumSize = new(300, 215), MaximumSize = new(440, 300), Anchor = UiAnchor.Center,
            LayoutMode = UiLayoutMode.Vertical, Padding = new(24), Spacing = 10,
            Background = new(20, 27, 40, 248)
        });
        menu.Add(new UiLabel { Text = "Torch Explorer", FontSize = 34, Height = 46, Alignment = UiTextAlignment.Center, Tint = Color.Gold });
        menu.Add(new UiLabel { Text = "Move with WASD or arrow keys. Find the gems.", FontSize = 17, Height = 40,
            Alignment = UiTextAlignment.Center, Tint = new(190, 202, 220) });
        menuButton = menu.Add(new UiButton { Text = "Start exploring", Height = 48, HorizontalAlignment = UiAlignment.Stretch });
        menuButton.Clicked += Resume;

        hud = Scene.UI.Root.Add(new UiPanel { Width = 220, Height = 58, Position = new(16, 16), Padding = new(12),
            Background = new(20, 27, 40, 230), IsVisible = false });
        scoreLabel = hud.Add(new UiLabel { Text = "Gems: 0 / 4", FontSize = 20, Height = 28 });
        pauseButton = Scene.UI.Root.Add(new UiButton { Text = "Pause", Width = 120, Height = 44,
            Anchor = UiAnchor.BottomRight, Position = new(-16, -16), IsVisible = false });
        pauseButton.Clicked += Pause;
    }

    private void Resume()
    {
        playing = true;
        menu.IsVisible = false;
        hud.IsVisible = true;
        pauseButton.IsVisible = true;
    }

    private void Pause()
    {
        playing = false;
        menuButton.Text = "Resume exploring";
        menu.IsVisible = true;
        hud.IsVisible = false;
        pauseButton.IsVisible = false;
    }

    private sealed class Player(Func<bool> isPlaying, Action<PhysicsContact> onCollision) : GameObject
    {
        private readonly InputMap input = new();
        public PhysicsBody Body { get; private set; } = null!;

        protected override void OnStart()
        {
            input.Bind("left", Key.A); input.Bind("left", Key.Left);
            input.Bind("right", Key.D); input.Bind("right", Key.Right);
            input.Bind("up", Key.W); input.Bind("up", Key.Up);
            input.Bind("down", Key.S); input.Bind("down", Key.Down);
            Transform.Position = Vector2.Zero;
            Body = Scene!.Physics.CreateBody(this);
            Body.CollisionStarted += onCollision;
            Body.AddCircle(11, density: 1).Restitution = 0;
            Body.LinearDamping = 8;
        }

        protected override void OnFixedUpdate(float deltaTime)
        {
            _ = deltaTime;
            if (!isPlaying())
            {
                Body.LinearVelocity = Vector2.Zero;
                return;
            }
            var direction = new Vector2((input.IsDown("right") ? 1 : 0) - (input.IsDown("left") ? 1 : 0),
                (input.IsDown("down") ? 1 : 0) - (input.IsDown("up") ? 1 : 0));
            if (direction.LengthSquared() > 0)
                direction = Vector2.Normalize(direction);
            Body.LinearVelocity = direction * 150;
        }

        protected override void OnUpdate(float deltaTime)
        {
            _ = deltaTime;
            Scene!.Camera.Position = Transform.Position;
        }

        protected override void OnDraw()
        {
            Raylib_cs.Raylib.DrawCircleV(Transform.Position, 11, new Raylib_cs.Color(80, 190, 255, 255));
        }
    }

    private sealed class Gem(Vector2 position) : GameObject
    {
        protected override void OnStart()
        {
            Transform.Position = position;
            var body = Scene!.Physics.CreateBody(this, PhysicsBodyType.Static);
            var collider = body.AddCircle(9, density: 0);
            collider.IsSensor = true;
            collider.Tag = "gem";
        }

        protected override void OnDraw() => Raylib_cs.Raylib.DrawCircleV(Transform.Position, 9,
            new Raylib_cs.Color(255, 204, 77, 255));
    }
}
