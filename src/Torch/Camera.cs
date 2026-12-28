using System.Numerics;
using Raylib_cs;

namespace Torch;

public sealed class Camera
{
    public Vector2 Position { get; set; }
    public float Zoom { get; set; } = 1;

    internal void Begin(int width, int height)
    {
        if (Zoom <= 0)
            throw new InvalidOperationException("Camera zoom must be greater than zero.");
        Raylib.BeginMode2D(new Camera2D
        {
            Target = Position,
            Offset = new(width / 2f, height / 2f),
            Rotation = 0,
            Zoom = Zoom
        });
    }

    internal static void End() => Raylib.EndMode2D();
}
