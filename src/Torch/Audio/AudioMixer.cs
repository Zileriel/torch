using Raylib_cs;

namespace Torch.Audio;

public sealed class AudioMixer : IDisposable
{
    private readonly string assetRoot;
    private readonly Dictionary<string, AudioClip> clips;
    private readonly Dictionary<string, MusicClip> musicClips;
    private readonly List<(AudioClip Clip, AudioBus Bus, float Volume)> activeSounds = [];
    private readonly List<(MusicClip Clip, AudioBus Bus, float Volume)> activeMusic = [];
    private bool disposed;

    public AudioMixer(string assetRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assetRoot);
        this.assetRoot = Path.GetFullPath(assetRoot);
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        clips = new(comparer);
        musicClips = new(comparer);
        Master = new("Master");
        Effects = new("Effects", Master);
        Music = new("Music", Master);
    }

    public AudioBus Master { get; }
    public AudioBus Effects { get; }
    public AudioBus Music { get; }

    public AudioClip LoadSound(string path)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var fullPath = Resolve(path);
        if (clips.TryGetValue(fullPath, out var cached))
            return cached;
        EnsureAudioReady();
        var sound = Raylib.LoadSound(fullPath);
        if (!Raylib.IsSoundValid(sound))
            throw new IOException($"Could not load sound '{fullPath}'.");
        return clips[fullPath] = new(fullPath, sound);
    }

    public MusicClip LoadMusic(string path)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var fullPath = Resolve(path);
        if (musicClips.TryGetValue(fullPath, out var cached))
            return cached;
        EnsureAudioReady();
        var music = Raylib.LoadMusicStream(fullPath);
        if (!Raylib.IsMusicValid(music))
            throw new IOException($"Could not load music '{fullPath}'.");
        return musicClips[fullPath] = new(fullPath, music);
    }

    public void Play(AudioClip clip, AudioBus? bus = null, float volume = 1, float pitch = 1, float pan = 0.5f)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(clip);
        if (!clips.Values.Contains(clip))
            throw new InvalidOperationException("Audio clips must be loaded by this scene's audio mixer.");
        ValidatePlayback(volume, pitch, pan);
        var target = bus ?? Effects;
        Raylib.SetSoundVolume(clip.Sound, volume * target.EffectiveVolume);
        Raylib.SetSoundPitch(clip.Sound, pitch);
        Raylib.SetSoundPan(clip.Sound, pan);
        Raylib.PlaySound(clip.Sound);
        activeSounds.Add((clip, target, volume));
    }

    public void Stop(AudioClip clip)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(clip);
        Raylib.StopSound(clip.Sound);
        activeSounds.RemoveAll(voice => ReferenceEquals(voice.Clip, clip));
    }

    public void PlayMusic(MusicClip clip, bool loop = true, AudioBus? bus = null, float volume = 1)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(clip);
        if (!musicClips.Values.Contains(clip))
            throw new InvalidOperationException("Music clips must be loaded by this scene's audio mixer.");
        if (!float.IsFinite(volume) || volume is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(volume), "Music volume must be between zero and one.");
        StopMusic(clip);
        var music = clip.Music;
        music.Looping = loop;
        clip.Music = music;
        var target = bus ?? Music;
        Raylib.SetMusicVolume(clip.Music, volume * target.EffectiveVolume);
        Raylib.PlayMusicStream(clip.Music);
        activeMusic.Add((clip, target, volume));
    }

    public void PauseMusic(MusicClip clip)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(clip);
        Raylib.PauseMusicStream(clip.Music);
    }

    public void ResumeMusic(MusicClip clip)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(clip);
        Raylib.ResumeMusicStream(clip.Music);
    }

    public void StopMusic(MusicClip clip)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(clip);
        Raylib.StopMusicStream(clip.Music);
        activeMusic.RemoveAll(voice => ReferenceEquals(voice.Clip, clip));
    }

    internal void Update()
    {
        if (disposed)
            return;
        for (var i = activeSounds.Count - 1; i >= 0; i--)
        {
            var voice = activeSounds[i];
            if (!Raylib.IsSoundPlaying(voice.Clip.Sound))
                activeSounds.RemoveAt(i);
            else
                Raylib.SetSoundVolume(voice.Clip.Sound, voice.Volume * voice.Bus.EffectiveVolume);
        }
        for (var i = activeMusic.Count - 1; i >= 0; i--)
        {
            var voice = activeMusic[i];
            if (!Raylib.IsMusicStreamPlaying(voice.Clip.Music))
            {
                activeMusic.RemoveAt(i);
                continue;
            }
            Raylib.SetMusicVolume(voice.Clip.Music, voice.Volume * voice.Bus.EffectiveVolume);
            Raylib.UpdateMusicStream(voice.Clip.Music);
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        foreach (var clip in clips.Values)
            Raylib.UnloadSound(clip.Sound);
        foreach (var clip in musicClips.Values)
            Raylib.UnloadMusicStream(clip.Music);
        clips.Clear();
        musicClips.Clear();
        activeSounds.Clear();
        activeMusic.Clear();
    }

    private string Resolve(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path, assetRoot);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Audio asset was not found: '{fullPath}'.", fullPath);
        return fullPath;
    }

    private static void EnsureAudioReady()
    {
        if (!Raylib.IsAudioDeviceReady())
            throw new InvalidOperationException("Audio playback requires an active Torch engine audio device.");
    }

    private static void ValidatePlayback(float volume, float pitch, float pan)
    {
        if (!float.IsFinite(volume) || volume is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(volume), "Playback volume must be between zero and one.");
        if (!float.IsFinite(pitch) || pitch <= 0)
            throw new ArgumentOutOfRangeException(nameof(pitch), "Pitch must be positive and finite.");
        if (!float.IsFinite(pan) || pan is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(pan), "Pan must be between zero and one.");
    }
}
