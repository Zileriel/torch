namespace Torch;

public abstract class GameObject : IDisposable
{
    private bool disposed;
    private bool started;
    private bool stopped;
    private int renderLayer;

    public Scene? Scene { get; internal set; }
    public Transform Transform { get; }
    [Torch.Tooling.EditorProperty(Category = "General")]
    public string Name { get; set; } = string.Empty;
    public HashSet<string> Tags { get; } = new(StringComparer.Ordinal);
    [Torch.Tooling.EditorProperty(Category = "General")]
    public bool Enabled { get; set; } = true;
    [Torch.Tooling.EditorProperty(Category = "Rendering", Minimum = 0, Maximum = 31)]
    public int RenderLayer
    {
        get => renderLayer;
        set
        {
            if (value is < 0 or > 31)
                throw new ArgumentOutOfRangeException(nameof(value));
            renderLayer = value;
        }
    }
    [Torch.Tooling.EditorProperty(Category = "Rendering")]
    public int DrawOrder { get; set; }
    public Material? Material { get; set; }
    internal bool IsDisposed => disposed;

    protected GameObject() => Transform = new(this);

    protected virtual void OnStart() { }
    protected virtual void OnStop() { }
    protected virtual void OnFixedUpdate(float deltaTime) { }
    protected virtual void OnUpdate(float deltaTime) { }
    protected virtual void OnDraw() { }
    protected virtual void OnDispose() { }

    internal void Start()
    {
        if (started)
            return;
        started = true;
        OnStart();
    }
    internal void Stop()
    {
        if (!started || stopped)
            return;
        stopped = true;
        OnStop();
    }
    internal void FixedUpdate(float deltaTime) => OnFixedUpdate(deltaTime);
    internal void Update(float deltaTime) => OnUpdate(deltaTime);
    internal void Draw() => OnDraw();

    public void Dispose()
    {
        if (Scene is { } scene)
        {
            scene.Remove(this);
            return;
        }
        if (disposed)
            return;
        disposed = true;
        OnDispose();
        GC.SuppressFinalize(this);
    }
}
