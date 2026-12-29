using System.Numerics;
using Torch.Physics;
using Torch.Audio;
using Torch.UI;

namespace Torch;

public sealed class Scene : IDisposable
{
    private readonly List<GameObject> objects = [];
    private readonly Logger logger;
    private bool started;
    private bool disposed;

    public Scene(Logger? logger = null, string? assetDirectory = null, int viewportWidth = 960, int viewportHeight = 540)
    {
        this.logger = logger ?? new();
        Assets = new(assetDirectory ?? Directory.GetCurrentDirectory());
        UI = new();
        Physics = new();
        Audio = new(assetDirectory ?? Directory.GetCurrentDirectory());
        UI.Layout(new Vector2(viewportWidth, viewportHeight));
    }

    public Camera Camera { get; } = new();
    public IReadOnlyList<GameObject> Objects => objects;
    public AssetCache Assets { get; }
    public Scheduler Scheduler { get; } = new();
    public UiCanvas UI { get; }
    public PhysicsWorld Physics { get; }
    public AudioMixer Audio { get; }
    public Logger Logger => logger;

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
        foreach (var gameObject in objects.ToArray())
            if (gameObject.Scene == this && !gameObject.IsDisposed && gameObject.Enabled)
                gameObject.Update(deltaTime);
        UI.Update(deltaTime);
        Audio.Update();
        Scheduler.Advance(deltaTime);
    }

    internal void Draw(int width, int height)
    {
        Camera.Begin(width, height);
        try
        {
            foreach (var gameObject in objects)
                if (gameObject.Scene == this && !gameObject.IsDisposed && gameObject.Enabled)
                    gameObject.Draw();
        }
        finally
        {
            Camera.End();
        }
        UI.Layout(new Vector2(width, height));
        UI.Draw();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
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
