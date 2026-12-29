namespace Torch.Animation;

public readonly record struct FloatKeyframe(float Time, float Value, Easing Easing = Easing.Linear);

public sealed class FloatKeyframeTrack
{
    private readonly FloatKeyframe[] frames;

    public FloatKeyframeTrack(IEnumerable<FloatKeyframe> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        this.frames = frames.OrderBy(frame => frame.Time).ToArray();
        if (this.frames.Length == 0 || this.frames.Any(frame => !float.IsFinite(frame.Time) || !float.IsFinite(frame.Value) || frame.Time < 0))
            throw new ArgumentException("A keyframe track needs finite, non-negative keyframes.", nameof(frames));
        for (var i = 1; i < this.frames.Length; i++)
            if (this.frames[i].Time <= this.frames[i - 1].Time)
                throw new ArgumentException("Keyframe times must be unique and strictly increasing.", nameof(frames));
    }

    public float Duration => frames[^1].Time;

    public float Sample(float time)
    {
        if (time <= frames[0].Time)
            return frames[0].Value;
        if (time >= Duration)
            return frames[^1].Value;
        var upper = Array.FindIndex(frames, frame => frame.Time > time);
        var start = frames[upper - 1];
        var end = frames[upper];
        var amount = (time - start.Time) / (end.Time - start.Time);
        var eased = EasingFunctions.Evaluate(start.Easing, amount);
        return start.Value + (end.Value - start.Value) * eased;
    }
}
