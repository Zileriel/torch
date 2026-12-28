namespace Torch;

public sealed class Scene : IDisposable
{
    private readonly List<GameObject> objects = [];
    private bool started;
    private bool disposed;

    public Camera Camera { get; } = new();
    public IReadOnlyList<GameObject> Objects => objects;

    public T Add<T>(T gameObject) where T : GameObject
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(gameObject);
        ObjectDisposedException.ThrowIf(gameObject.IsDisposed, gameObject);
        if (gameObject.Scene is not null)
            throw new InvalidOperationException("An object can belong to only one scene at a time.");
        gameObject.Scene = this;
        objects.Add(gameObject);
        if (started)
            gameObject.Start();
        return gameObject;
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
            if (gameObject.Enabled)
                gameObject.FixedUpdate(deltaTime);
    }

    internal void Update(float deltaTime)
    {
        foreach (var gameObject in objects.ToArray())
            if (gameObject.Enabled)
                gameObject.Update(deltaTime);
    }

    internal void Draw(int width, int height)
    {
        Camera.Begin(width, height);
        try
        {
            foreach (var gameObject in objects)
                if (gameObject.Enabled)
                    gameObject.Draw();
        }
        finally
        {
            Camera.End();
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        foreach (var gameObject in objects)
        {
            gameObject.Dispose();
            gameObject.Scene = null;
        }
        objects.Clear();
    }
}
