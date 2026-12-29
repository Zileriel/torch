namespace Torch.Animation;

public sealed class AnimatedSprite : Sprite
{
    private readonly Dictionary<string, SpriteAnimation> states = new(StringComparer.Ordinal);
    private SpriteAnimation? current;
    private float elapsed;
    private int frameIndex;

    public AnimatedSprite(Texture texture) : base(texture) { }

    public string? CurrentState { get; private set; }
    public int CurrentFrame => frameIndex;
    public bool IsPlaying { get; private set; }
    public float PlaybackSpeed { get; set; } = 1;
    public IReadOnlyDictionary<string, SpriteAnimation> States => states;
    public event Action<string>? StateChanged;

    public void AddState(string name, SpriteAnimation animation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(animation);
        foreach (var frame in animation.Frames)
            ValidateRegion(frame.Region);
        states[name] = animation;
    }

    public void Play(string state, bool restart = false)
    {
        if (!states.TryGetValue(state, out var animation))
            throw new KeyNotFoundException($"Animation state '{state}' is not defined.");
        if (!restart && string.Equals(CurrentState, state, StringComparison.Ordinal))
        {
            IsPlaying = true;
            return;
        }
        CurrentState = state;
        current = animation;
        frameIndex = 0;
        elapsed = 0;
        IsPlaying = true;
        SourceRegion = animation.Frames[0].Region;
        Tint = animation.Frames[0].Tint ?? Color.White;
        StateChanged?.Invoke(state);
    }

    public void Pause() => IsPlaying = false;
    public void Resume()
    {
        if (current is not null)
            IsPlaying = true;
    }

    protected override void OnUpdate(float deltaTime)
    {
        if (!IsPlaying || current is null)
            return;
        if (!float.IsFinite(PlaybackSpeed) || PlaybackSpeed <= 0)
            throw new InvalidOperationException("Animation playback speed must be positive and finite.");
        elapsed += deltaTime * PlaybackSpeed;
        while (elapsed >= current.Frames[frameIndex].Duration)
        {
            elapsed -= current.Frames[frameIndex].Duration;
            if (frameIndex == current.Frames.Count - 1)
            {
                if (!current.Loop)
                {
                    IsPlaying = false;
                    elapsed = 0;
                    return;
                }
                frameIndex = 0;
            }
            else
                frameIndex++;
            SourceRegion = current.Frames[frameIndex].Region;
            Tint = current.Frames[frameIndex].Tint ?? Color.White;
        }
    }

    private void ValidateRegion(TextureRegion region)
    {
        if (region.X + region.Width > Texture.Width || region.Y + region.Height > Texture.Height)
            throw new ArgumentOutOfRangeException(nameof(region), "Animation frames must fit inside the sprite texture.");
    }
}
