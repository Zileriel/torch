namespace Torch;

public sealed class Scheduler
{
    private readonly List<ScheduledTask> tasks = [];
    private long nextId;
    private bool disposed;

    public TimerHandle Schedule(float delay, Action callback, bool repeat = false)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(callback);
        if (!float.IsFinite(delay) || delay <= 0)
            throw new ArgumentOutOfRangeException(nameof(delay), "Timer delay must be a positive finite number.");
        var task = new ScheduledTask(++nextId, delay, callback, repeat);
        tasks.Add(task);
        return new(this, task.Id);
    }

    internal void Advance(float deltaTime)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!float.IsFinite(deltaTime) || deltaTime < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        foreach (var task in tasks.ToArray())
        {
            if (task.Cancelled || !tasks.Contains(task))
                continue;
            task.Remaining -= deltaTime;
            if (task.Remaining > 0)
                continue;
            if (!task.Repeat)
                tasks.Remove(task);
            else
                task.Remaining += task.Delay;
            task.Callback();
        }
    }

    internal bool Cancel(long id)
    {
        var task = tasks.FirstOrDefault(candidate => candidate.Id == id);
        if (task is null)
            return false;
        task.Cancelled = true;
        tasks.Remove(task);
        return true;
    }

    internal void Dispose()
    {
        disposed = true;
        tasks.Clear();
    }

    private sealed class ScheduledTask(long id, float delay, Action callback, bool repeat)
    {
        public long Id { get; } = id;
        public float Delay { get; } = delay;
        public Action Callback { get; } = callback;
        public bool Repeat { get; } = repeat;
        public float Remaining { get; set; } = delay;
        public bool Cancelled { get; set; }
    }

    public sealed class TimerHandle
    {
        private readonly Scheduler scheduler;
        private readonly long id;
        internal TimerHandle(Scheduler scheduler, long id) => (this.scheduler, this.id) = (scheduler, id);
        public bool Cancel() => scheduler.Cancel(id);
    }
}
