namespace Torch.Audio;

public sealed class AudioSource : GameObject
{
    public AudioClip? Clip { get; set; }
    public AudioBus? Bus { get; set; }
    public float Volume { get; set; } = 1;
    public float Pitch { get; set; } = 1;
    public float Pan { get; set; } = 0.5f;

    public void Play()
    {
        var clip = Clip ?? throw new InvalidOperationException("Set an audio clip before playback.");
        (Scene ?? throw new InvalidOperationException("An audio source must belong to a scene before playback."))
            .Audio.Play(clip, Bus, Volume, Pitch, Pan);
    }

    public void StopPlayback()
    {
        if (Clip is not null && Scene is { } scene)
            scene.Audio.Stop(Clip);
    }

    protected override void OnStop() => StopPlayback();
}
