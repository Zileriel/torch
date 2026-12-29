namespace Torch.Audio;

public sealed class AudioBus
{
    private float volume = 1;

    public AudioBus(string name, AudioBus? parent = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Parent = parent;
    }

    public string Name { get; }
    public AudioBus? Parent { get; }
    public bool Muted { get; set; }
    public float Volume
    {
        get => volume;
        set
        {
            if (!float.IsFinite(value) || value is < 0 or > 1)
                throw new ArgumentOutOfRangeException(nameof(value), "Bus volume must be between zero and one.");
            volume = value;
        }
    }

    public float EffectiveVolume => (Muted ? 0 : Volume) * (Parent?.EffectiveVolume ?? 1);
}
