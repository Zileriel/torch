using System.Numerics;
using Torch;
using Torch.UI;

new Engine(new GameConfig { Title = "TorchGame", View = new(480, 270), AssetDirectory = Path.Combine(AppContext.BaseDirectory, "assets") })
    .Run(new TorchGame());

sealed class TorchGame : Game
{
    protected override void OnStart()
    {
        Scene.Camera.Position = new(240, 135);
        Scene.Profiler.Enabled = true;
        var label = Scene.UI.Root.Add(new UiLabel { Position = new(8, 8), Width = 440, Height = 20, FontSize = 14 });
        label.Bind(() => Scene.Profiler.LatestFrame?.Milliseconds ?? 0, ms => label.Text = $"WASD move  |  {ms:F1} ms");
        Scene.Add(new Player());
    }

    protected override void OnStop() => Scene.Profiler.Enabled = false;

    sealed class Player : GameObject
    {
        protected override void OnStart() => Transform.Position = new(240, 135);
        protected override void OnFixedUpdate(float deltaTime)
        {
            var direction = new Vector2((Input.IsDown(Key.D) ? 1 : 0) - (Input.IsDown(Key.A) ? 1 : 0),
                (Input.IsDown(Key.S) ? 1 : 0) - (Input.IsDown(Key.W) ? 1 : 0));
            Transform.Position += direction * (100 * deltaTime);
        }
        protected override void OnDraw() => Draw2D.Circle(Transform.Position, 10, Color.Gold);
    }
}
