using System.Numerics;

namespace Torch.UI;

public sealed class WorldCanvas : GameObject
{
    private Vector2 size;

    public WorldCanvas(Vector2 size)
    {
        Size = size;
        Canvas.Layout(size);
    }

    public UiCanvas Canvas { get; } = new();
    public Vector2 Size
    {
        get => size;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || value.X <= 0 || value.Y <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            size = value;
            Canvas.Layout(size);
        }
    }

    internal Vector2 ToLocal(Vector2 world) => world - Transform.Position;

    internal void DrawInCamera(Camera camera, Viewport viewport, bool snap)
    {
        Canvas.Layout(Size);
        var context = new UiDrawingContext(Transform.Position, Canvas.Scale, point => camera.WorldToScreen(point, viewport, snap),
            new(viewport.X, viewport.Y, viewport.Width, viewport.Height));
        Canvas.Draw(context);
    }

    protected override void OnDispose() => Canvas.Dispose();
}
