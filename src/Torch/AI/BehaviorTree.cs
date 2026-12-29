namespace Torch.AI;

public enum BehaviorStatus { Success, Failure, Running }

public abstract class BehaviorNode<T>
{
    public BehaviorStatus Tick(T context, float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        return OnTick(context, deltaTime);
    }

    public virtual void Reset() { }
    protected abstract BehaviorStatus OnTick(T context, float deltaTime);
}

public sealed class BehaviorTree<T>(BehaviorNode<T> root)
{
    public BehaviorNode<T> Root { get; } = root ?? throw new ArgumentNullException(nameof(root));
    public BehaviorStatus Tick(T context, float deltaTime) => Root.Tick(context, deltaTime);
    public void Reset() => Root.Reset();
}

public sealed class BehaviorAction<T>(Func<T, float, BehaviorStatus> action) : BehaviorNode<T>
{
    protected override BehaviorStatus OnTick(T context, float deltaTime) => action(context, deltaTime);
}

public sealed class BehaviorCondition<T>(Func<T, bool> condition) : BehaviorNode<T>
{
    protected override BehaviorStatus OnTick(T context, float deltaTime) => condition(context) ? BehaviorStatus.Success : BehaviorStatus.Failure;
}

public sealed class BehaviorWait<T> : BehaviorNode<T>
{
    private readonly float duration;
    private float elapsed;
    public BehaviorWait(float duration)
    {
        if (!float.IsFinite(duration) || duration < 0)
            throw new ArgumentOutOfRangeException(nameof(duration));
        this.duration = duration;
    }

    protected override BehaviorStatus OnTick(T context, float deltaTime)
    {
        elapsed += deltaTime;
        if (elapsed < duration)
            return BehaviorStatus.Running;
        elapsed = 0;
        return BehaviorStatus.Success;
    }

    public override void Reset() => elapsed = 0;
}

public abstract class BehaviorGroup<T> : BehaviorNode<T>
{
    protected readonly BehaviorNode<T>[] Children;

    protected BehaviorGroup(IEnumerable<BehaviorNode<T>> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        Children = children.ToArray();
        if (Children.Length == 0 || Children.Any(child => child is null))
            throw new ArgumentException("A behavior group needs at least one child.", nameof(children));
    }

    public override void Reset()
    {
        foreach (var child in Children)
            child.Reset();
    }
}

public sealed class BehaviorSequence<T>(params BehaviorNode<T>[] children) : BehaviorGroup<T>(children)
{
    private int index;
    protected override BehaviorStatus OnTick(T context, float deltaTime)
    {
        while (index < Children.Length)
        {
            var status = Children[index].Tick(context, deltaTime);
            if (status == BehaviorStatus.Running)
                return status;
            if (status == BehaviorStatus.Failure)
            {
                Reset();
                return status;
            }
            index++;
        }
        Reset();
        return BehaviorStatus.Success;
    }

    public override void Reset() { index = 0; base.Reset(); }
}

public sealed class BehaviorSelector<T>(params BehaviorNode<T>[] children) : BehaviorGroup<T>(children)
{
    private int index;
    protected override BehaviorStatus OnTick(T context, float deltaTime)
    {
        while (index < Children.Length)
        {
            var status = Children[index].Tick(context, deltaTime);
            if (status == BehaviorStatus.Running)
                return status;
            if (status == BehaviorStatus.Success)
            {
                Reset();
                return status;
            }
            index++;
        }
        Reset();
        return BehaviorStatus.Failure;
    }

    public override void Reset() { index = 0; base.Reset(); }
}

public sealed class ReactiveSelector<T>(params BehaviorNode<T>[] children) : BehaviorGroup<T>(children)
{
    private int running = -1;
    protected override BehaviorStatus OnTick(T context, float deltaTime)
    {
        for (var index = 0; index < Children.Length; index++)
        {
            var status = Children[index].Tick(context, deltaTime);
            if (status == BehaviorStatus.Failure)
                continue;
            if (running >= 0 && running != index)
                Children[running].Reset();
            running = status == BehaviorStatus.Running ? index : -1;
            if (status == BehaviorStatus.Success)
                base.Reset();
            return status;
        }
        Reset();
        return BehaviorStatus.Failure;
    }

    public override void Reset() { running = -1; base.Reset(); }
}

public sealed class BehaviorInverter<T>(BehaviorNode<T> child) : BehaviorNode<T>
{
    protected override BehaviorStatus OnTick(T context, float deltaTime) => child.Tick(context, deltaTime) switch
    {
        BehaviorStatus.Success => BehaviorStatus.Failure,
        BehaviorStatus.Failure => BehaviorStatus.Success,
        _ => BehaviorStatus.Running
    };
    public override void Reset() => child.Reset();
}

public sealed class BehaviorRepeat<T> : BehaviorNode<T>
{
    private readonly BehaviorNode<T> child;
    private readonly int count;
    private int completed;

    public BehaviorRepeat(BehaviorNode<T> child, int count = -1)
    {
        this.child = child ?? throw new ArgumentNullException(nameof(child));
        if (count == 0 || count < -1)
            throw new ArgumentOutOfRangeException(nameof(count));
        this.count = count;
    }

    protected override BehaviorStatus OnTick(T context, float deltaTime)
    {
        var status = child.Tick(context, deltaTime);
        if (status == BehaviorStatus.Running)
            return status;
        child.Reset();
        if (status == BehaviorStatus.Failure) { completed = 0; return status; }
        if (count > 0 && ++completed >= count) { completed = 0; return BehaviorStatus.Success; }
        return BehaviorStatus.Running;
    }

    public override void Reset() { completed = 0; child.Reset(); }
}
