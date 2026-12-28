using System.Numerics;
using Raylib_cs;

namespace Torch;

public sealed class Camera
{
    private float zoom = 1;

    public Vector2 Position { get; set; }
    public float Zoom
    {
        get => zoom;
        set
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Camera zoom must be a positive finite number.");
            zoom = value;
        }
    }

    internal void Begin(int width, int height)
    {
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
