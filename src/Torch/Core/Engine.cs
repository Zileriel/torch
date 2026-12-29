using Raylib_cs;

namespace Torch;

public sealed class Engine
{
    private readonly GameConfig config;
    private bool running;

    public Engine(GameConfig? config = null, Logger? logger = null)
    {
        this.config = config ?? new();
        Logger = logger ?? new();
        if (this.config.Width <= 0 || this.config.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(config), "Window dimensions must be positive.");
        if (this.config.TargetFramesPerSecond <= 0)
            throw new ArgumentOutOfRangeException(nameof(config), "Target frame rate must be positive.");
        if (!double.IsFinite(this.config.FixedStep) || this.config.FixedStep <= 0)
            throw new ArgumentOutOfRangeException(nameof(config), "Fixed step must be positive.");
        ArgumentException.ThrowIfNullOrWhiteSpace(this.config.AssetDirectory);
    }

    public Logger Logger { get; }

    public void Run(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (running)
            throw new InvalidOperationException("This engine is already running.");

        running = true;
        var scene = new Scene(Logger, config.AssetDirectory, config.Width, config.Height);
        game.Scene = scene;
        var elapsed = 0.0;
        var windowInitialized = false;
        var audioInitialized = false;
        try
        {
            Raylib.InitWindow(config.Width, config.Height, config.Title);
            windowInitialized = true;
            Raylib.InitAudioDevice();
            audioInitialized = true;
            Raylib.SetTargetFPS(config.TargetFramesPerSecond);
            Logger.Information($"Started game '{config.Title}'.");
            game.Start();
            scene.Start();
            while (!Raylib.WindowShouldClose())
            {
                var deltaTime = Math.Min(Raylib.GetFrameTime(), 0.25f);
                elapsed += deltaTime;
                while (elapsed >= config.FixedStep)
                {
                    scene.FixedUpdate((float)config.FixedStep);
                    elapsed -= config.FixedStep;
                }

                scene.Update(deltaTime);
                Raylib.BeginDrawing();
                Raylib.ClearBackground(new Raylib_cs.Color(18, 20, 28, 255));
                scene.Draw(config.Width, config.Height);
                Raylib.EndDrawing();
            }
        }
        finally
        {
            try
            {
                scene.Dispose();
            }
            finally
            {
                try
                {
                    try
                    {
                        game.Stop();
                    }
                    finally
                    {
                        game.Scene = null!;
                    }
                }
                finally
                {
                    try
                    {
                        try
                        {
                            if (audioInitialized)
                                Raylib.CloseAudioDevice();
                        }
                        finally
                        {
                            if (windowInitialized)
                                Raylib.CloseWindow();
                        }
                        Logger.Information($"Stopped game '{config.Title}'.");
                    }
                    finally
                    {
                        running = false;
                    }
                }
            }
        }
    }
}

public abstract class Game
{
    public Scene Scene { get; internal set; } = null!;

    protected virtual void OnStart() { }
    protected virtual void OnStop() { }

    internal void Start() => OnStart();
    internal void Stop() => OnStop();
}
