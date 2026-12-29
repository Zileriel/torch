using System.Numerics;
using Torch.Animation;

namespace Torch.Cinematics;

/// <summary>Owns playback for a sequence of timelines on the game thread.</summary>
public sealed class CinematicDirector
{
    private readonly TimelinePlayer player = new();
    private Timeline[] sequence = [];
    private int index;
    private int revision;

    public ScreenTransition Transition { get; } = new();
    public PlaybackState State => player.State;
    public bool IsPlaying => State == PlaybackState.Playing;
    public int SequenceIndex => index;
    public float Time => player.Time;
    public float Speed { get => player.Speed; set => player.Speed = value; }
    public event Action? Completed;

    public void Play(Timeline timeline, bool loop = false)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        revision++;
        sequence = [timeline];
        index = 0;
        player.Play(timeline, loop);
    }

    public void PlaySequence(IEnumerable<Timeline> timelines)
    {
        ArgumentNullException.ThrowIfNull(timelines);
        var items = timelines.ToArray();
        if (items.Length == 0 || items.Any(t => t is null))
            throw new ArgumentException("A sequence needs at least one timeline.", nameof(timelines));
        revision++;
        sequence = items;
        index = 0;
        player.Play(sequence[0]);
    }

    public void Pause() => player.Pause();
    public void Resume() => player.Resume();
    public void Stop()
    {
        revision++;
        player.Stop();
        sequence = [];
        index = 0;
    }

    /// <summary>Applies the final shot end state without firing skipped cues.</summary>
    public void Skip()
    {
        if (sequence.Length == 0 || State is not (PlaybackState.Playing or PlaybackState.Paused)) return;
        var current = ++revision;
        index = sequence.Length - 1;
        player.FinishAtEnd(sequence[index]);
        if (revision == current) Completed?.Invoke();
    }

    public void Seek(float time, bool fireCues = false) => player.Seek(time, fireCues);

    public void Advance(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0) throw new ArgumentOutOfRangeException(nameof(deltaTime));
        var current = revision;
        var remaining = deltaTime;
        while (player.State == PlaybackState.Playing)
        {
            remaining = player.Advance(remaining);
            if (current != revision || player.State != PlaybackState.Completed) return;
            if (index + 1 >= sequence.Length)
            {
                Completed?.Invoke();
                return;
            }
            index++;
            player.Play(sequence[index]);
            if (current != revision || remaining <= 0) return;
        }
    }
}

/// <summary>A full-view color overlay drawn after screen-space UI.</summary>
public sealed class ScreenTransition
{
    private float opacity;
    public Color Color { get; set; } = Color.Black;
    public float Opacity
    {
        get => opacity;
        set
        {
            if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            opacity = Math.Clamp(value, 0, 1);
        }
    }

    public Timeline FadeTo(float target, float duration, Easing easing = Easing.SmoothStep)
    {
        if (!float.IsFinite(target) || target < 0 || target > 1) throw new ArgumentOutOfRangeException(nameof(target));
        return new Timeline(duration).Add(new PropertyTrack<float>(
            [new(0, Opacity, easing), new(duration, target)],
            (a, b, t) => a + (b - a) * t, value => Opacity = value));
    }

    internal void Draw(int width, int height)
    {
        if (Opacity <= 0) return;
        var alpha = (byte)MathF.Round(Color.A * Opacity);
        Raylib_cs.Raylib.DrawRectangle(0, 0, width, height, new(Color.R, Color.G, Color.B, alpha));
    }
}
