using System.Numerics;
using Torch;
using Torch.UI;

new Engine(new GameConfig { Title = "Torch - Tiny Collector", Width = 960, Height = 540 })
    .Run(new CollectorGame());

sealed class CollectorGame : Game
{
    private Texture playerTexture = null!;
    private Texture gemTexture = null!;
    private Player player = null!;
    private Gem gem = null!;
    private readonly InputMap input = new();
    private UiPanel menu = null!;
    private UiButton startButton = null!;
    private UiButton pauseButton = null!;
    private UiLabel hudScore = null!;
    private UiProgressBar collectionBar = null!;
    private bool playing;
    private int score;

    protected override void OnStart()
    {
        playerTexture = Texture.Solid(32, 32, new(80, 190, 255));
        gemTexture = Texture.Solid(20, 20, Color.Gold);
        input.Bind("move-left", Key.A);
        input.Bind("move-left", Key.Left);
        input.Bind("move-right", Key.D);
        input.Bind("move-right", Key.Right);
        input.Bind("move-up", Key.W);
        input.Bind("move-up", Key.Up);
        input.Bind("move-down", Key.S);
        input.Bind("move-down", Key.Down);
        player = Scene.Add(new Player(playerTexture, input, () => playing));
        gem = Scene.Add(new Gem(gemTexture, () => player.Position, () =>
        {
            score++;
            hudScore.Text = $"Gems collected: {score}";
            collectionBar.Value = score % 10;
        }, () => playing));
        Scene.Camera.Position = player.Position;
        BuildInterface();
    }

    protected override void OnStop()
    {
        playerTexture.Dispose();
        gemTexture.Dispose();
    }

    private void BuildInterface()
    {
        Scene.UI.Theme.ButtonBackground = new(50, 72, 98);
        Scene.UI.Theme.ButtonHover = new(73, 110, 150);
        Scene.UI.Theme.ButtonPressed = new(36, 55, 76);
        menu = Scene.UI.Root.Add(new UiPanel
        {
            MinimumSize = new(280, 220),
            MaximumSize = new(440, 320),
            Anchor = UiAnchor.Center,
            LayoutMode = UiLayoutMode.Vertical,
            Padding = new(24),
            Spacing = 10,
            Background = new(20, 27, 40, 248)
        });
        menu.Add(new UiLabel
        {
            Text = "Torch Collector",
            FontSize = 34,
            Height = 46,
            Alignment = UiTextAlignment.Center,
            HorizontalAlignment = UiAlignment.Stretch,
            Tint = Color.Gold
        });
        menu.Add(new UiLabel
        {
            Text = "Move with WASD or the arrow keys.",
            FontSize = 18,
            Height = 30,
            Alignment = UiTextAlignment.Center,
            HorizontalAlignment = UiAlignment.Stretch,
            Tint = new(190, 202, 220)
        });
        startButton = menu.Add(new UiButton
        {
            Text = "Start collecting",
            AccessibleName = "Start or resume game",
            Height = 48,
            HorizontalAlignment = UiAlignment.Stretch
        });
        startButton.Clicked += Resume;

        var hud = Scene.UI.Root.Add(new UiPanel
        {
            Width = 280,
            Height = 82,
            Position = new(16, 16),
            LayoutMode = UiLayoutMode.Vertical,
            Padding = new(12),
            Spacing = 5,
            Background = new(20, 27, 40, 230),
            IsVisible = false
        });
        hudScore = hud.Add(new UiLabel { Text = "Gems collected: 0", FontSize = 20, Height = 24 });
        collectionBar = hud.Add(new UiProgressBar { Maximum = 10, Height = 14, HorizontalAlignment = UiAlignment.Stretch });
        pauseButton = Scene.UI.Root.Add(new UiButton
        {
            Text = "Pause",
            AccessibleName = "Pause game",
            Width = 120,
            Height = 44,
            Anchor = UiAnchor.BottomRight,
            Position = new(-16, -16),
            IsVisible = false
        });
        pauseButton.Clicked += Pause;
    }

    private void Resume()
    {
        playing = true;
        menu.IsVisible = false;
        startButton.Text = "Resume";
        pauseButton.IsVisible = true;
        hudScore.Parent!.IsVisible = true;
    }

    private void Pause()
    {
        playing = false;
        menu.IsVisible = true;
        startButton.Text = "Resume game";
        pauseButton.IsVisible = false;
        hudScore.Parent!.IsVisible = false;
    }

    private sealed class Player(Texture texture, InputMap input, Func<bool> isPlaying) : GameObject
    {
        private readonly Sprite sprite = new(texture);
        public Vector2 Position { get; private set; }

        protected override void OnStart() => Scene!.Add(sprite);

        protected override void OnUpdate(float deltaTime)
        {
            if (!isPlaying())
                return;
            var direction = new Vector2(
                (input.IsDown("move-right") ? 1 : 0) - (input.IsDown("move-left") ? 1 : 0),
                (input.IsDown("move-down") ? 1 : 0) - (input.IsDown("move-up") ? 1 : 0));
            if (direction.LengthSquared() > 0)
                direction = Vector2.Normalize(direction);
            Position += direction * 220 * deltaTime;
            sprite.Position = Position;
            Scene!.Camera.Position = Position;
        }
    }

    private sealed class Gem(Texture texture, Func<Vector2> playerPosition, Action onCollected, Func<bool> isPlaying) : GameObject
    {
        private readonly Sprite sprite = new(texture);
        private static readonly Random Random = new();
        public Vector2 Position { get; private set; } = new(100, 0);

        protected override void OnStart() => Scene!.Add(sprite);

        protected override void OnUpdate(float deltaTime)
        {
            sprite.Position = Position;
            if (!isPlaying())
                return;
            if (Vector2.DistanceSquared(Position, playerPosition()) > 30 * 30)
                return;
            onCollected();
            Position = new(Random.Next(-400, 401), Random.Next(-250, 251));
        }
    }
}
