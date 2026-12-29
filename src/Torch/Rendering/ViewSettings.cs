using System.Numerics;

namespace Torch;

public sealed record ViewSettings(int Width, int Height)
{
    public bool IntegerScale { get; init; } = true;
    public bool SnapCamera { get; init; } = true;
    public bool SnapSprites { get; init; } = true;
}

public readonly record struct Viewport(int X, int Y, int Width, int Height);

public readonly record struct PresentationArea(float X, float Y, float Width, float Height, float Scale)
{
    public static PresentationArea Fit(int viewWidth, int viewHeight, int windowWidth, int windowHeight, bool integerScale)
    {
        if (viewWidth <= 0 || viewHeight <= 0 || windowWidth <= 0 || windowHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(viewWidth), "View and window dimensions must be positive.");
        var scale = MathF.Min((float)windowWidth / viewWidth, (float)windowHeight / viewHeight);
        if (integerScale)
            scale = MathF.Max(1, MathF.Floor(scale));
        var width = viewWidth * scale;
        var height = viewHeight * scale;
        return new(MathF.Floor((windowWidth - width) / 2), MathF.Floor((windowHeight - height) / 2), width, height, scale);
    }

    public Vector2 ToView(Vector2 point) => (point - new Vector2(X, Y)) / Scale;
    public bool Contains(Vector2 point) => point.X >= X && point.Y >= Y && point.X < X + Width && point.Y < Y + Height;
}
