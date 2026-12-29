namespace Torch.Animation;

public readonly record struct AnimationFrame(TextureRegion Region, float Duration, Color? Tint = null);

public sealed class SpriteAnimation
{
    public SpriteAnimation(IEnumerable<AnimationFrame> frames, bool loop = true)
    {
        ArgumentNullException.ThrowIfNull(frames);
        Frames = frames.ToArray();
        if (Frames.Count == 0 || Frames.Any(frame => frame.Duration <= 0 || !float.IsFinite(frame.Duration) ||
            frame.Region.X < 0 || frame.Region.Y < 0 || frame.Region.Width <= 0 || frame.Region.Height <= 0))
            throw new ArgumentException("An animation needs valid frames with positive durations.", nameof(frames));
        Loop = loop;
        Duration = Frames.Sum(frame => frame.Duration);
    }

    public IReadOnlyList<AnimationFrame> Frames { get; }
    public bool Loop { get; }
    public float Duration { get; }
}
