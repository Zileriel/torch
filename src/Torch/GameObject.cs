namespace Torch;

public abstract class GameObject : IDisposable
{
    private bool disposed;

    public Scene? Scene { get; internal set; }
    public bool Enabled { get; set; } = true;
    internal bool IsDisposed => disposed;

    protected virtual void OnStart() { }
    protected virtual void OnFixedUpdate(float deltaTime) { }
    protected virtual void OnUpdate(float deltaTime) { }
    protected virtual void OnDraw() { }
    protected virtual void OnDispose() { }

    internal void Start() => OnStart();
    internal void FixedUpdate(float deltaTime) => OnFixedUpdate(deltaTime);
    internal void Update(float deltaTime) => OnUpdate(deltaTime);
    internal void Draw() => OnDraw();

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        OnDispose();
        GC.SuppressFinalize(this);
    }
}
