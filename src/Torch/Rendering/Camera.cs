using System.Numerics;
using Raylib_cs;

namespace Torch;

[Torch.Tooling.EditorType("Camera", Category = "Rendering")]
public sealed class Camera
{
    private float zoom = 1;

    [Torch.Tooling.EditorProperty(Category = "Transform")]
    public Vector2 Position { get; set; }
    public Viewport? Viewport { get; set; }
    public int Order { get; set; }
    public uint LayerMask { get; set; } = uint.MaxValue;
    public bool Enabled { get; set; } = true;
    public Color? ClearColor { get; set; }
    [Torch.Tooling.EditorProperty(Category = "Rendering", Minimum = 0.0001)]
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

    public Vector2 WorldToScreen(Vector2 point, Viewport viewport, bool snap = false) =>
        (point - Target(snap)) * Zoom + new Vector2(viewport.X + viewport.Width / 2f, viewport.Y + viewport.Height / 2f);

    public Vector2 ScreenToWorld(Vector2 point, Viewport viewport, bool snap = false) =>
        (point - new Vector2(viewport.X + viewport.Width / 2f, viewport.Y + viewport.Height / 2f)) / Zoom + Target(snap);

    private Vector2 Target(bool snap) => snap ? new(MathF.Round(Position.X * Zoom) / Zoom, MathF.Round(Position.Y * Zoom) / Zoom) : Position;

    internal Viewport GetViewport(int width, int height)
    {
        var viewport = Viewport ?? new(0, 0, width, height);
        if (viewport.X < 0 || viewport.Y < 0 || viewport.Width <= 0 || viewport.Height <= 0 ||
            viewport.X > width - viewport.Width || viewport.Y > height - viewport.Height)
            throw new InvalidOperationException("Camera viewport must fit inside the view.");
        return viewport;
    }

    internal void Begin(Viewport viewport, bool snap)
    {
        Raylib.BeginMode2D(new Camera2D
        {
            Target = Target(snap),
            Offset = new(viewport.X + viewport.Width / 2f, viewport.Y + viewport.Height / 2f),
            Rotation = 0,
            Zoom = Zoom
        });
    }

    internal static void End() => Raylib.EndMode2D();
}
