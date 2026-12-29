namespace Torch.Cinematics;

public enum PlaybackState { Stopped, Playing, Paused, Completed }

/// <summary>Forward playback. Seek samples properties and optionally fires crossed cues.</summary>
public sealed class TimelinePlayer
{
    private Timeline? timeline;
    private double time;
    private int revision;
    private float speed = 1;

    public PlaybackState State { get; private set; }
    public float Time => (float)time;
    public bool Loop { get; private set; }
    public float Speed
    {
        get => speed;
        set
        {
            if (!float.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
            speed = value;
        }
    }

    public event Action? Completed;

    public void Play(Timeline timeline, bool loop = false)
    {
        this.timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
        timeline.Seal();
        revision++;
        time = 0;
        Loop = loop;
        State = PlaybackState.Playing;
        var current = revision;
        timeline.Apply(0);
        FireAt(timeline, 0, current);
    }

    internal void FinishAtEnd(Timeline final)
    {
        revision++;
        timeline = final;
        final.Seal();
        Loop = false;
        time = final.Duration;
        State = PlaybackState.Completed;
        final.Apply(final.Duration);
    }

    public void Pause()
    {
        if (State != PlaybackState.Playing) return;
        revision++;
        State = PlaybackState.Paused;
    }

    public void Resume()
    {
        if (State != PlaybackState.Paused) return;
        revision++;
        State = PlaybackState.Playing;
    }

    public void Stop()
    {
        revision++;
        State = PlaybackState.Stopped;
        time = 0;
        timeline = null;
    }

    public void Seek(float target, bool fireCues = false)
    {
        if (!float.IsFinite(target)) throw new ArgumentOutOfRangeException(nameof(target));
        if (timeline is not { } active) return;
        var current = ++revision;
        var next = Math.Clamp(target, 0, active.Duration);
        var previous = time;
        if (fireCues && next > previous)
        {
            foreach (var cue in active.Cues)
            {
                if (cue.Time <= previous || cue.Time > next) continue;
                time = cue.Time;
                active.Apply(cue.Time);
                if (revision != current) return;
                cue.Callback();
                if (revision != current) return;
            }
        }
        else if (fireCues && next < previous)
        {
            foreach (var cue in active.Cues.Reverse())
            {
                if (cue.Time >= previous || cue.Time < next) continue;
                time = cue.Time;
                active.Apply(cue.Time);
                if (revision != current) return;
                cue.Callback();
                if (revision != current) return;
            }
        }
        time = next;
        active.Apply(next);
    }

    /// <summary>Returns unused wall time when playback completes.</summary>
    public float Advance(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0) throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (State != PlaybackState.Playing || timeline is not { } active) return deltaTime;
        var current = revision;
        double remaining = (double)deltaTime * speed;
        if (Loop && remaining / active.Duration > 10000)
            throw new ArgumentOutOfRangeException(nameof(deltaTime), "A single advance may cross at most 10,000 loops.");
        while (remaining > 0)
        {
            var end = Math.Min(active.Duration, time + remaining);
            var previous = time;
            foreach (var cue in active.Cues)
            {
                if (cue.Time <= previous || cue.Time > end) continue;
                time = cue.Time;
                active.Apply(cue.Time);
                if (revision != current) return 0;
                cue.Callback();
                if (revision != current) return 0;
            }
            remaining -= end - previous;
            time = end;
            active.Apply((float)time);
            if (revision != current) return 0;
            if (time < active.Duration) break;
            if (!Loop)
            {
                State = PlaybackState.Completed;
                Completed?.Invoke();
                return (float)(remaining / speed);
            }
            time = 0;
            active.Apply(0);
            FireAt(active, 0, current);
            if (revision != current) return 0;
        }
        return 0;
    }

    private void FireAt(Timeline active, float at, int current)
    {
        foreach (var cue in active.Cues)
        {
            if (revision != current) return;
            if (cue.Time != at) continue;
            cue.Callback();
            if (revision != current) return;
        }
    }
}
