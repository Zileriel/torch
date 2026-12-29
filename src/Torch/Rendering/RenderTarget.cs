using System.Numerics;
using Raylib_cs;

namespace Torch;

public sealed class RenderTarget : IDisposable
{
    private readonly RenderTexture2D target;
    private bool disposed;

    public RenderTarget(int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        target = Raylib.LoadRenderTexture(width, height);
        if (!Raylib.IsRenderTextureValid(target))
            throw new InvalidOperationException("Could not create the render target.");
        Width = width;
        Height = height;
        Raylib.SetTextureFilter(target.Texture, TextureFilter.Point);
    }

    public int Width { get; }
    public int Height { get; }

    internal void Begin()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Raylib.BeginTextureMode(target);
    }

    internal static void End() => Raylib.EndTextureMode();

    public void Render(Scene scene, Camera camera, Color? background = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(camera);
        Begin();
        try
        {
            var color = background ?? Color.Black;
            Raylib.ClearBackground(new(color.R, color.G, color.B, color.A));
            scene.DrawCamera(camera, Width, Height);
        }
        finally
        {
            End();
        }
    }

    public void Draw(Vector2 position, Vector2 size, Color? tint = null)
    {
        var color = tint ?? Color.White;
        Draw(new(position.X, position.Y, size.X, size.Y), color);
    }

    internal void Draw(Rectangle destination, Color color)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Raylib.DrawTexturePro(target.Texture, new(0, 0, Width, -Height), destination, Vector2.Zero, 0,
            new(color.R, color.G, color.B, color.A));
    }

    public void Dispose()
    {
        if (disposed)
            return;
        Raylib.UnloadRenderTexture(target);
        disposed = true;
    }
}
