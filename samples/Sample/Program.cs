using System.Numerics;
using Torch;

new Engine(new GameConfig { Title = "Torch - Tiny Collector", Width = 960, Height = 540 })
    .Run(new CollectorGame());

sealed class CollectorGame : Game
{
    private Texture playerTexture = null!;
    private Texture gemTexture = null!;
    private Player player = null!;
    private Gem gem = null!;
    private Text scoreText = null!;
    private readonly InputMap input = new();
    private int score;

    protected override void OnStart()
    {
        playerTexture = Texture.Solid(32, 32, new(80, 190, 255));
        gemTexture = Texture.Solid(20, 20, Color.Gold);
        scoreText = Scene.Add(new Text
        {
            Position = new(-440, -245),
            FontSize = 24,
            Value = "Collect the gold squares  |  WASD / arrows"
        });
        input.Bind("move-left", Key.A);
        input.Bind("move-left", Key.Left);
        input.Bind("move-right", Key.D);
        input.Bind("move-right", Key.Right);
        input.Bind("move-up", Key.W);
        input.Bind("move-up", Key.Up);
        input.Bind("move-down", Key.S);
        input.Bind("move-down", Key.Down);
        player = Scene.Add(new Player(playerTexture, input, position => scoreText.Position = position + new Vector2(-440, -245)));
        gem = Scene.Add(new Gem(gemTexture, () => player.Position, () =>
        {
            score++;
            scoreText.Value = $"Gems: {score}  |  WASD / arrows";
        }));
        Scene.Camera.Position = player.Position;
    }

    protected override void OnStop()
    {
        playerTexture.Dispose();
        gemTexture.Dispose();
    }

    private sealed class Player(Texture texture, InputMap input, Action<Vector2> moveHud) : GameObject
    {
        private readonly Sprite sprite = new(texture);
        public Vector2 Position { get; private set; }

        protected override void OnStart() => Scene!.Add(sprite);

        protected override void OnUpdate(float deltaTime)
        {
            var direction = new Vector2(
                (input.IsDown("move-right") ? 1 : 0) - (input.IsDown("move-left") ? 1 : 0),
                (input.IsDown("move-down") ? 1 : 0) - (input.IsDown("move-up") ? 1 : 0));
            if (direction.LengthSquared() > 0)
                direction = Vector2.Normalize(direction);
            Position += direction * 220 * deltaTime;
            sprite.Position = Position;
            Scene!.Camera.Position = Position;
            moveHud(Position);
        }
    }

    private sealed class Gem(Texture texture, Func<Vector2> playerPosition, Action onCollected) : GameObject
    {
        private readonly Sprite sprite = new(texture);
        private static readonly Random Random = new();
        public Vector2 Position { get; private set; } = new(100, 0);

        protected override void OnStart() => Scene!.Add(sprite);

        protected override void OnUpdate(float deltaTime)
        {
            sprite.Position = Position;
            if (Vector2.DistanceSquared(Position, playerPosition()) > 30 * 30)
                return;
            onCollected();
            Position = new(Random.Next(-400, 401), Random.Next(-250, 251));
        }
    }
}
