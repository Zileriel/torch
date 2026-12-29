using Torch.Animation;

namespace Torch.Cinematics;

public readonly record struct TimelineKey<T>(float Time, T Value, Easing Easing = Easing.Linear);

/// <summary>Samples a property using the easing on the outgoing key.</summary>
public sealed class PropertyTrack<T>
{
    private readonly TimelineKey<T>[] keys;
    private readonly Func<T, T, float, T> interpolate;
    private readonly Action<T> set;

    public PropertyTrack(IEnumerable<TimelineKey<T>> keys, Func<T, T, float, T> interpolate, Action<T> set)
    {
        ArgumentNullException.ThrowIfNull(keys);
        this.interpolate = interpolate ?? throw new ArgumentNullException(nameof(interpolate));
        this.set = set ?? throw new ArgumentNullException(nameof(set));
        this.keys = keys.OrderBy(k => k.Time).ToArray();
        if (this.keys.Length == 0 || this.keys.Any(k => !float.IsFinite(k.Time) || k.Time < 0 || !Enum.IsDefined(k.Easing)))
            throw new ArgumentException("Track keys need finite, non-negative times.", nameof(keys));
        for (var i = 1; i < this.keys.Length; i++)
            if (this.keys[i].Time <= this.keys[i - 1].Time)
                throw new ArgumentException("Key times must be unique.", nameof(keys));
    }

    public float End => keys[^1].Time;
    public T Sample(float time)
    {
        if (!float.IsFinite(time)) throw new ArgumentOutOfRangeException(nameof(time));
        if (time <= keys[0].Time) return keys[0].Value;
        for (var i = 1; i < keys.Length; i++)
        {
            if (time > keys[i].Time) continue;
            var a = keys[i - 1];
            var b = keys[i];
            var t = EasingFunctions.Evaluate(a.Easing, (time - a.Time) / (b.Time - a.Time));
            return interpolate(a.Value, b.Value, t);
        }
        return keys[^1].Value;
    }

    internal void Apply(float time) => set(Sample(time));
}

public readonly record struct TimelineCue(float Time, Action Callback);

public sealed class Timeline
{
    private readonly List<Action<float>> tracks = [];
    private readonly List<TimelineCue> cues = [];
    private bool sealedForPlayback;

    public Timeline(float duration)
    {
        if (!float.IsFinite(duration) || duration <= 0) throw new ArgumentOutOfRangeException(nameof(duration));
        Duration = duration;
    }

    public float Duration { get; }
    internal IReadOnlyList<TimelineCue> Cues => cues;
    internal void Seal() => sealedForPlayback = true;
    private void CheckEditable()
    {
        if (sealedForPlayback) throw new InvalidOperationException("A played timeline cannot be edited.");
    }

    public Timeline Add<T>(PropertyTrack<T> track)
    {
        CheckEditable();
        ArgumentNullException.ThrowIfNull(track);
        if (track.End > Duration) throw new ArgumentException("Track exceeds timeline duration.", nameof(track));
        tracks.Add(track.Apply);
        return this;
    }

    public Timeline Cue(float time, Action callback)
    {
        CheckEditable();
        ArgumentNullException.ThrowIfNull(callback);
        if (!float.IsFinite(time) || time < 0 || time > Duration) throw new ArgumentOutOfRangeException(nameof(time));
        var index = cues.FindIndex(c => c.Time > time);
        if (index < 0) cues.Add(new(time, callback));
        else cues.Insert(index, new(time, callback));
        return this;
    }

    internal void Apply(float time)
    {
        foreach (var track in tracks) track(time);
    }
}
