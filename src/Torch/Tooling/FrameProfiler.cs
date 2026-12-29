using System.Diagnostics;
using System.Globalization;

namespace Torch.Tooling;

public readonly record struct ProfileSample(string Name, double Milliseconds, long AllocatedBytes, int Calls);
public sealed record ProfileFrame(long Number, double Milliseconds, IReadOnlyList<ProfileSample> Samples);

/// <summary>Game-thread CPU profiler with a bounded frame history.</summary>
public sealed class FrameProfiler
{
    private readonly Queue<ProfileFrame> history = new();
    private readonly Dictionary<string, ProfileSample> samples = new(StringComparer.Ordinal);
    private long started;
    private long frame;
    private bool capturing;
    private int capacity = 240;

    public bool Enabled { get; set; }
    public int Capacity
    {
        get => capacity;
        set
        {
            if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
            capacity = value;
            while (history.Count > capacity) history.Dequeue();
        }
    }

    public IReadOnlyList<ProfileFrame> Frames => history.ToArray();
    public ProfileFrame? LatestFrame { get; private set; }
    public void Clear() { history.Clear(); LatestFrame = null; }

    internal void BeginFrame()
    {
        if (!Enabled) return;
        samples.Clear();
        started = Stopwatch.GetTimestamp();
        capturing = true;
    }

    internal void EndFrame()
    {
        if (!capturing) return;
        capturing = false;
        LatestFrame = new(++frame, Stopwatch.GetElapsedTime(started).TotalMilliseconds, Array.AsReadOnly(samples.Values.ToArray()));
        history.Enqueue(LatestFrame);
        while (history.Count > capacity) history.Dequeue();
    }

    public IDisposable? Measure(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return capturing ? new Scope(this, name) : null;
    }

    private void Record(string name, long timestamp, long allocated)
    {
        if (!capturing) return;
        var ms = Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds;
        var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        var previous = samples.GetValueOrDefault(name);
        samples[name] = new(name, previous.Milliseconds + ms, previous.AllocatedBytes + bytes, previous.Calls + 1);
    }

    public void WriteCsv(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteLine("frame,frame_ms,scope,scope_ms,allocated_bytes,calls");
        foreach (var item in history)
        {
            if (item.Samples.Count == 0)
                writer.WriteLine(FormattableString.Invariant($"{item.Number},{item.Milliseconds:F4},,0,0,0"));
            foreach (var sample in item.Samples)
            {
                var name = "\"" + sample.Name.Replace("\"", "\"\"") + "\"";
                writer.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{item.Number},{item.Milliseconds:F4},{name},{sample.Milliseconds:F4},{sample.AllocatedBytes},{sample.Calls}"));
            }
        }
    }

    private sealed class Scope : IDisposable
    {
        private FrameProfiler? owner;
        private readonly string name;
        private readonly long timestamp = Stopwatch.GetTimestamp();
        private readonly long allocated = GC.GetAllocatedBytesForCurrentThread();
        public Scope(FrameProfiler owner, string name) { this.owner = owner; this.name = name; }
        public void Dispose()
        {
            var profiler = owner;
            owner = null;
            profiler?.Record(name, timestamp, allocated);
        }
    }
}
