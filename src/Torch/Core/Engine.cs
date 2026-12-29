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
        if (this.config.View is { } view && (view.Width <= 0 || view.Height <= 0))
            throw new ArgumentOutOfRangeException(nameof(config), "View dimensions must be positive.");
    }

    public Logger Logger { get; }

    public void Run(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (running)
            throw new InvalidOperationException("This engine is already running.");

        running = true;
        var view = config.View ?? new ViewSettings(config.Width, config.Height);
        var scene = new Scene(Logger, config.AssetDirectory, view.Width, view.Height);
        scene.ConfigureView(view);
        game.Scene = scene;
        var elapsed = 0.0;
        var windowInitialized = false;
        var audioInitialized = false;
        var plugins = new Torch.Plugins.PluginHost();
        var inspection = config.EnableEditorInspection && Environment.GetEnvironmentVariable("TORCH_INSPECT") == "1"
            ? new Torch.Tooling.RuntimeInspection() : null;
        if (inspection is not null)
        {
            scene.Profiler.Enabled = true;
            Logger.MessageWritten += inspection.Log;
        }
        try
        {
            if (config.Resizable)
                Raylib.SetConfigFlags(ConfigFlags.ResizableWindow);
            Raylib.InitWindow(config.Width, config.Height, config.Title);
            windowInitialized = true;
            Raylib.InitAudioDevice();
            audioInitialized = true;
            Raylib.SetTargetFPS(config.TargetFramesPerSecond);
            Input.Presentation = PresentationArea.Fit(view.Width, view.Height, config.Width, config.Height, view.IntegerScale);
            Logger.Information($"Started game '{config.Title}'.");
            plugins.Start(config.Plugins, scene);
            game.Start();
            scene.Start();
            while (!Raylib.WindowShouldClose())
            {
                var area = PresentationArea.Fit(view.Width, view.Height, Math.Max(1, Raylib.GetScreenWidth()),
                    Math.Max(1, Raylib.GetScreenHeight()), view.IntegerScale);
                Input.Presentation = area;
                var deltaTime = Math.Min(Raylib.GetFrameTime(), 0.25f);
                scene.Profiler.BeginFrame();
                try
                {
                    var advance = inspection?.Advance() ?? true;
                    using (scene.Profiler.Measure("fixed"))
                    {
                        if (advance) elapsed += deltaTime;
                        while (elapsed >= config.FixedStep)
                        {
                            scene.FixedUpdate((float)config.FixedStep);
                            elapsed -= config.FixedStep;
                        }
                    }
                    if (advance)
                        using (scene.Profiler.Measure("update"))
                            scene.Update(deltaTime);
                    using (scene.Profiler.Measure("render"))
                    {
                        Raylib.BeginDrawing();
                        Raylib.ClearBackground(new Raylib_cs.Color(18, 20, 28, 255));
                        scene.Renderer.Draw(view.Width, view.Height, area);
                        Raylib.EndDrawing();
                    }
                }
                finally
                {
                    scene.Profiler.EndFrame();
                    inspection?.Publish(scene);
                }
            }
        }
        finally
        {
            if (inspection is not null) Logger.MessageWritten -= inspection.Log;
            try
            {
                try { plugins.Dispose(); }
                finally { scene.Dispose(); }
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
                        Input.Presentation = null;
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
