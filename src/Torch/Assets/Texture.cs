using Raylib_cs;

namespace Torch;

public enum TextureSampling { Nearest, Linear }

public sealed class Texture : IDisposable
{
    private readonly Texture2D texture;
    private bool disposed;
    private TextureSampling sampling;

    private Texture(Texture2D texture)
    {
        this.texture = texture;
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
    }

    public int Width => texture.Width;
    public int Height => texture.Height;
    public TextureSampling Sampling
    {
        get => sampling;
        set
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            Raylib.SetTextureFilter(texture, value == TextureSampling.Nearest ? TextureFilter.Point : TextureFilter.Bilinear);
            sampling = value;
        }
    }

    public static Texture Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var loaded = Raylib.LoadTexture(path);
        if (loaded.Id == 0)
            throw new IOException($"Could not load texture '{path}'.");
        return new(loaded);
    }

    public static Texture Solid(int width, int height, Color color)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Texture dimensions must be positive.");
        var image = Raylib.GenImageColor(width, height, new(color.R, color.G, color.B, color.A));
        try
        {
            return new(Raylib.LoadTextureFromImage(image));
        }
        finally
        {
            Raylib.UnloadImage(image);
        }
    }

    internal Texture2D NativeTexture
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return texture;
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        Raylib.UnloadTexture(texture);
        disposed = true;
        GC.SuppressFinalize(this);
    }
}
