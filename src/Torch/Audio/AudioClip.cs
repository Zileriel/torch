using Raylib_cs;

namespace Torch.Audio;

public sealed class AudioClip
{
    internal AudioClip(string path, Sound sound)
    {
        Path = path;
        Sound = sound;
    }

    public string Path { get; }
    internal Sound Sound { get; }
}
