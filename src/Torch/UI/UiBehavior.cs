using System.Numerics;
using Torch.Animation;

namespace Torch.UI;

public sealed class UiScrollEvent(Vector2 position, float delta)
{
    public Vector2 Position { get; } = position;
    public float Delta { get; } = delta;
    public bool Handled { get; set; }
}

public interface IUiBinding : IDisposable
{
    bool IsDisposed { get; }
    void Update();
}

public sealed class UiBinding<T>(Func<T> read, Action<T> apply) : IUiBinding
{
    private bool initialized;
    private T? previous;
    public bool IsDisposed { get; private set; }

    public void Update()
    {
        if (IsDisposed)
            return;
        var value = read();
        if (initialized && EqualityComparer<T>.Default.Equals(previous, value))
            return;
        apply(value);
        previous = value;
        initialized = true;
    }

    public void Dispose() => IsDisposed = true;
}

public sealed class UiTwoWayBinding<T> : IUiBinding
{
    private readonly UiBinding<T> binding;
    private readonly Action<Action<T>> unsubscribe;
    private readonly Action<T> changed;
    private bool applying;

    internal UiTwoWayBinding(Func<T> read, Action<T> apply, Action<T> write,
        Action<Action<T>> subscribe, Action<Action<T>> unsubscribe)
    {
        this.unsubscribe = unsubscribe;
        binding = new(read, value =>
        {
            applying = true;
            try { apply(value); }
            finally { applying = false; }
        });
        changed = value => { if (!applying) write(value); };
        subscribe(changed);
        Update();
    }

    public bool IsDisposed { get; private set; }
    public void Update() => binding.Update();
    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        unsubscribe(changed);
        binding.Dispose();
    }
}

public sealed class UiAnimation
{
    private readonly Action<float> apply;
    private readonly float duration;
    private readonly Easing easing;
    private float elapsed;

    internal UiAnimation(float duration, Easing easing, Action<float> apply)
    {
        if (!float.IsFinite(duration) || duration <= 0)
            throw new ArgumentOutOfRangeException(nameof(duration));
        this.duration = duration;
        this.easing = easing;
        this.apply = apply;
    }

    public bool IsComplete { get; private set; }
    public void Cancel() => IsComplete = true;

    internal void Update(float deltaTime)
    {
        if (IsComplete)
            return;
        elapsed = MathF.Min(duration, elapsed + deltaTime);
        apply(EasingFunctions.Evaluate(easing, elapsed / duration));
        IsComplete = elapsed >= duration;
    }
}

public abstract partial class UiElement
{
    private readonly List<IUiBinding> bindings = [];
    private readonly List<UiAnimation> animations = [];

    public UiBinding<T> Bind<T>(Func<T> read, Action<T> apply)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(apply);
        var binding = new UiBinding<T>(read, apply);
        bindings.Add(binding);
        binding.Update();
        return binding;
    }

    public UiTwoWayBinding<T> BindTwoWay<T>(Func<T> read, Action<T> apply, Action<T> write,
        Action<Action<T>> subscribe, Action<Action<T>> unsubscribe)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(apply);
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(unsubscribe);
        var binding = new UiTwoWayBinding<T>(read, apply, write, subscribe, unsubscribe);
        bindings.Add(binding);
        return binding;
    }

    public UiAnimation AnimateOpacity(float target, float duration, Easing easing = Easing.Linear)
    {
        if (!float.IsFinite(target) || target is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(target));
        var start = Opacity;
        var animation = new UiAnimation(duration, easing, t => Opacity = float.Lerp(start, target, t));
        animations.Add(animation);
        return animation;
    }

    public UiAnimation AnimatePosition(Vector2 target, float duration, Easing easing = Easing.Linear)
    {
        var start = Position;
        var animation = new UiAnimation(duration, easing, t => Position = Vector2.Lerp(start, target, t));
        animations.Add(animation);
        return animation;
    }

    private void UpdateBindingsAndAnimations(float deltaTime)
    {
        foreach (var binding in bindings)
            binding.Update();
        bindings.RemoveAll(binding => binding.IsDisposed);
        foreach (var animation in animations)
            animation.Update(deltaTime);
        animations.RemoveAll(animation => animation.IsComplete);
    }
}
