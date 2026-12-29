namespace Torch.Networking;

public static class NetworkSequence
{
    /// <summary>Compares wrapping sequence numbers within half the unsigned range.</summary>
    public static bool IsNewer(uint value, uint previous) => unchecked((int)(value - previous)) > 0;
}

/// <summary>Stores ordered snapshots and samples between adjacent ticks.</summary>
public sealed class SnapshotBuffer<T>
{
    private readonly List<(long Tick, T Value)> snapshots = new();
    private readonly Func<T, T, float, T> interpolate;
    private readonly int capacity;

    public SnapshotBuffer(Func<T, T, float, T> interpolate, int capacity = 32)
    {
        ArgumentNullException.ThrowIfNull(interpolate);
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        this.interpolate = interpolate;
        this.capacity = capacity;
    }

    public int Count => snapshots.Count;
    public void Add(long tick, T value)
    {
        var index = snapshots.FindIndex(s => s.Tick >= tick);
        if (index < 0) snapshots.Add((tick, value));
        else if (snapshots[index].Tick == tick) snapshots[index] = (tick, value);
        else snapshots.Insert(index, (tick, value));
        if (snapshots.Count > capacity) snapshots.RemoveAt(0);
    }

    public bool TrySample(double tick, out T value)
    {
        value = default!;
        if (snapshots.Count == 0 || !double.IsFinite(tick)) return false;
        if (tick <= snapshots[0].Tick) { value = snapshots[0].Value; return true; }
        for (var i = 1; i < snapshots.Count; i++)
        {
            var right = snapshots[i];
            if (tick > right.Tick) continue;
            var left = snapshots[i - 1];
            var amount = (float)((tick - left.Tick) / ((double)right.Tick - left.Tick));
            value = interpolate(left.Value, right.Value, amount);
            return true;
        }
        value = snapshots[^1].Value;
        return true;
    }

    public void Clear() => snapshots.Clear();
}
