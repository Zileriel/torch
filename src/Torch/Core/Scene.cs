using System.Numerics;
using Torch.Physics;
using Torch.Cinematics;
using Torch.Audio;
using Torch.UI;
using Raylib_cs;

namespace Torch;

public sealed class Scene : IDisposable
{
    private readonly List<GameObject> objects = [];
    private readonly Logger logger;
    private bool started;
    private bool disposed;
    private readonly List<Camera> cameras = [];
    private readonly UiNavigation uiNavigation = new();

    public Scene(Logger? logger = null, string? assetDirectory = null, int viewportWidth = 960, int viewportHeight = 540)
    {
        this.logger = logger ?? new();
        Assets = new(assetDirectory ?? Directory.GetCurrentDirectory());
        UI = new();
        Physics = new();
        Audio = new(assetDirectory ?? Directory.GetCurrentDirectory());
        cameras.Add(Camera);
        ViewSize = new(viewportWidth, viewportHeight);
        Renderer = new(this);
        UI.Layout(new Vector2(viewportWidth, viewportHeight));
    }

    public Camera Camera { get; } = new();
    public IReadOnlyList<Camera> Cameras => cameras;
    /// <summary>Optional design bounds centered on world zero. Physics and movement remain unrestricted.</summary>
    public Vector2? WorldSize { get; set; }
    public Vector2 ViewSize { get; private set; }
    public bool SnapCamera { get; private set; }
    public bool SnapSprites { get; private set; }
    public Renderer Renderer { get; }
    public Torch.Tooling.FrameProfiler Profiler { get; } = new();
    public CinematicDirector Cinematics { get; } = new();
    public bool UiCapturesKeyboard => UI.CapturesKeyboard || objects.OfType<WorldCanvas>().Any(canvas => canvas.Enabled && canvas.Canvas.CapturesKeyboard);
    public IReadOnlyList<GameObject> Objects => objects;
    public AssetCache Assets { get; }
    public Scheduler Scheduler { get; } = new();
    public UiCanvas UI { get; }
    public PhysicsWorld Physics { get; }
    public AudioMixer Audio { get; }
    public Logger Logger => logger;

    public Camera AddCamera(Camera camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (cameras.Contains(camera))
            throw new InvalidOperationException("The camera is already in this scene.");
        cameras.Add(camera);
        return camera;
    }

    public bool RemoveCamera(Camera camera) => !ReferenceEquals(camera, Camera) && cameras.Remove(camera);

    public Vector2 ScreenToWorld(Vector2 point, Camera? camera = null)
    {
        var target = camera ?? Camera;
        return target.ScreenToWorld(point, target.GetViewport((int)ViewSize.X, (int)ViewSize.Y), SnapCamera);
    }

    internal void ConfigureView(ViewSettings view)
    {
        ViewSize = new(view.Width, view.Height);
        SnapCamera = view.SnapCamera;
        SnapSprites = view.SnapSprites;
        UI.Layout(ViewSize);
    }

    public T Add<T>(T gameObject) where T : GameObject
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(gameObject);
        AddTree(gameObject);
        return gameObject;
    }

    public bool Remove(GameObject gameObject)
    {
        ArgumentNullException.ThrowIfNull(gameObject);
        if (!ReferenceEquals(gameObject.Scene, this))
            return false;
        gameObject.Transform.DetachChildrenPreservingWorld();
        gameObject.Transform.DetachFromParentPreservingWorld();
        objects.Remove(gameObject);
        Physics.RemoveOwner(gameObject);
        logger.Trace($"Removed game object '{gameObject.Name}'.");
        try
        {
            gameObject.Stop();
        }
        finally
        {
            gameObject.Scene = null;
            gameObject.Dispose();
        }
        return true;
    }

    public T? Find<T>() where T : GameObject => objects.OfType<T>().FirstOrDefault();
    public GameObject? Find(string name) => objects.FirstOrDefault(gameObject => gameObject.Name == name);
    public IEnumerable<GameObject> FindWithTag(string tag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        return objects.Where(gameObject => gameObject.Tags.Contains(tag));
    }

    internal void Start()
    {
        started = true;
        foreach (var gameObject in objects.ToArray())
            gameObject.Start();
    }

    internal void FixedUpdate(float deltaTime)
    {
        foreach (var gameObject in objects.ToArray())
            if (gameObject.Scene == this && !gameObject.IsDisposed && gameObject.Enabled)
                gameObject.FixedUpdate(deltaTime);
        Physics.Step(deltaTime);
    }

    internal void Update(float deltaTime)
    {
        Cinematics.Advance(deltaTime);
        foreach (var gameObject in objects.ToArray())
            if (gameObject.Scene == this && !gameObject.IsDisposed && gameObject.Enabled)
                gameObject.Update(deltaTime);
        UpdateUI(deltaTime);
        Audio.Update();
        Scheduler.Advance(deltaTime);
    }

    internal int DrawCamera(Camera camera, int width, int height)
    {
        var viewport = camera.GetViewport(width, height);
        if (camera.ClearColor is { } color)
            Raylib.DrawRectangle(viewport.X, viewport.Y, viewport.Width, viewport.Height, new(color.R, color.G, color.B, color.A));
        Raylib.BeginScissorMode(viewport.X, viewport.Y, viewport.Width, viewport.Height);
        camera.Begin(viewport, SnapCamera);
        var drawn = 0;
        try
        {
            foreach (var gameObject in objects.Where(item => item.Scene == this && !item.IsDisposed && item.Enabled &&
                         (camera.LayerMask & (1u << item.RenderLayer)) != 0)
                     .OrderBy(item => item.RenderLayer).ThenBy(item => item.DrawOrder))
            {
                var material = gameObject.Material;
                material?.Begin();
                try
                {
                    if (gameObject is WorldCanvas worldCanvas)
                        worldCanvas.DrawInCamera(camera, viewport, SnapCamera);
                    else
                        gameObject.Draw();
                    drawn++;
                }
                finally
                {
                    material?.End();
                }
            }
        }
        finally
        {
            Camera.End();
            Raylib.EndScissorMode();
        }
        return drawn;
    }

    internal void DrawUI(int width, int height)
    {
        UI.Layout(new Vector2(width, height));
        UI.Draw();
    }

    private void UpdateUI(float deltaTime)
    {
        var worldCanvases = objects.OfType<WorldCanvas>().Where(canvas => canvas.Enabled && !canvas.IsDisposed)
            .OrderBy(canvas => canvas.RenderLayer).ThenBy(canvas => canvas.DrawOrder).ToArray();
        UI.UpdateElements(deltaTime);
        UI.Layout(ViewSize);
        foreach (var canvas in worldCanvases)
        {
            canvas.Canvas.Layout(canvas.Size);
            canvas.Canvas.UpdateElements(deltaTime);
        }
        var input = UiCanvas.ReadInput(uiNavigation, deltaTime);
        var world = ScreenToWorld(input.Pointer);
        var pointerCanvas = UI.HasPointerCapture ? UI : worldCanvases.Select(item => item.Canvas).FirstOrDefault(canvas => canvas.HasPointerCapture);
        if (pointerCanvas is null)
        {
            if (UI.HasTarget(input.Pointer))
                pointerCanvas = UI;
            else
            {
                var viewport = Camera.GetViewport((int)ViewSize.X, (int)ViewSize.Y);
                var inViewport = Camera.Enabled && new UiRect(viewport.X, viewport.Y, viewport.Width, viewport.Height).Contains(input.Pointer);
                pointerCanvas = inViewport ? worldCanvases.Reverse().FirstOrDefault(canvas =>
                    (Camera.LayerMask & (1u << canvas.RenderLayer)) != 0 && canvas.Canvas.HasTarget(canvas.ToLocal(world)))?.Canvas ?? UI : UI;
            }
        }
        if (input.Pressed)
        {
            if (pointerCanvas != UI)
            {
                UI.DismissPopups();
                UI.ClearFocus();
            }
            foreach (var canvas in worldCanvases)
                if (canvas.Canvas != pointerCanvas)
                {
                    canvas.Canvas.DismissPopups();
                    canvas.Canvas.ClearFocus();
                }
        }
        var keyboardCanvas = input.Pressed ? pointerCanvas : UI.FocusedElement is not null ? UI
            : worldCanvases.Select(canvas => canvas.Canvas).FirstOrDefault(canvas => canvas.FocusedElement is not null) ?? UI;
        var outside = new Vector2(float.MinValue);
        input.Apply(UI, pointerCanvas == UI ? input.Pointer : outside, pointerCanvas == UI, keyboardCanvas == UI);
        foreach (var canvas in worldCanvases)
            input.Apply(canvas.Canvas, pointerCanvas == canvas.Canvas ? canvas.ToLocal(world) : outside,
                pointerCanvas == canvas.Canvas, keyboardCanvas == canvas.Canvas);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        Cinematics.Stop();
        List<Exception>? errors = null;
        foreach (var gameObject in objects.ToArray())
        {
            try
            {
                gameObject.Transform.DetachChildrenPreservingWorld();
                gameObject.Transform.DetachFromParentPreservingWorld();
                gameObject.Stop();
            }
            catch (Exception exception)
            {
                (errors ??= []).Add(exception);
            }
            try
            {
                gameObject.Scene = null;
                gameObject.Dispose();
            }
            catch (Exception exception)
            {
                (errors ??= []).Add(exception);
            }
            finally
            {
                gameObject.Scene = null;
            }
        }
        objects.Clear();
        Renderer.Dispose();
        UI.Dispose();
        Physics.Dispose();
        Audio.Dispose();
        try
        {
            Assets.Dispose();
        }
        catch (Exception exception)
        {
            (errors ??= []).Add(exception);
        }
        finally
        {
            Scheduler.Dispose();
        }
        if (errors is not null)
            throw new AggregateException("One or more scene resources failed to stop or dispose.", errors);
    }

    private void AddTree(GameObject gameObject)
    {
        if (gameObject.IsDisposed)
            throw new ObjectDisposedException(gameObject.GetType().Name);
        if (ReferenceEquals(gameObject.Scene, this))
            return;
        if (gameObject.Scene is not null)
            throw new InvalidOperationException("An object can belong to only one scene at a time.");
        if (gameObject.Transform.Parent is { } parent)
            AddTree(parent.Owner);
        if (ReferenceEquals(gameObject.Scene, this))
            return;
        gameObject.Scene = this;
        objects.Add(gameObject);
        logger.Trace($"Added game object '{gameObject.Name}'.");
        if (started)
            gameObject.Start();
        foreach (var child in gameObject.Transform.Children.ToArray())
            AddTree(child.Owner);
    }
}
