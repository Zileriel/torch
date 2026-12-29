namespace Torch.AI;

public interface IState<T>
{
    void Enter(T context);
    void Update(T context, float deltaTime);
    void Exit(T context);
}

public sealed class State<T>(Action<T, float>? update = null, Action<T>? enter = null, Action<T>? exit = null) : IState<T>
{
    public void Enter(T context) => enter?.Invoke(context);
    public void Update(T context, float deltaTime) => update?.Invoke(context, deltaTime);
    public void Exit(T context) => exit?.Invoke(context);
}

public sealed class StateMachine<T>(T context)
{
    private IState<T>? pending;
    private bool transitioning;
    private bool hasPending;

    public IState<T>? Current { get; private set; }
    public event Action<IState<T>?, IState<T>?>? Changed;

    public void Change(IState<T>? state)
    {
        pending = state;
        hasPending = true;
        if (transitioning)
            return;
        transitioning = true;
        try
        {
            var transitions = 0;
            while (hasPending)
            {
                if (++transitions > 32)
                    throw new InvalidOperationException("State transitions are cycling.");
                var next = pending;
                hasPending = false;
                if (ReferenceEquals(Current, next))
                    continue;
                var previous = Current;
                Current = null;
                previous?.Exit(context);
                Current = next;
                next?.Enter(context);
                Changed?.Invoke(previous, next);
            }
        }
        finally
        {
            transitioning = false;
        }
    }

    public void Update(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        Current?.Update(context, deltaTime);
    }

    public void Stop() => Change(null);
}
