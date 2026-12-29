using Raylib_cs;

namespace Torch.Audio;

public sealed class MusicClip
{
    internal MusicClip(string path, Music music)
    {
        Path = path;
        Music = music;
    }

    public string Path { get; }
    internal Music Music { get; set; }
}
