using System.Numerics;

namespace Torch.UI;

public enum UiLayoutMode { Absolute, Horizontal, Vertical, Grid, Wrap }
public enum UiDock { Left, Top, Right, Bottom, Fill }
public enum UiAlignment { Start, Center, End, Stretch }
public enum UiTextAlignment { Left, Center, Right }

public readonly record struct UiAnchor(Vector2 Factor)
{
    public static UiAnchor TopLeft => new(Vector2.Zero);
    public static UiAnchor Top => new(new(0.5f, 0));
    public static UiAnchor TopRight => new(Vector2.UnitX);
    public static UiAnchor Left => new(new(0, 0.5f));
    public static UiAnchor Center => new(new(0.5f));
    public static UiAnchor Right => new(new(1, 0.5f));
    public static UiAnchor BottomLeft => new(Vector2.UnitY);
    public static UiAnchor Bottom => new(new(0.5f, 1));
    public static UiAnchor BottomRight => new(Vector2.One);
}

public readonly record struct UiThickness(float Left, float Top, float Right, float Bottom)
{
    public UiThickness(float uniform) : this(uniform, uniform, uniform, uniform) { }
    public float Horizontal => Left + Right;
    public float Vertical => Top + Bottom;
    public static UiThickness Zero => default;
}

public readonly record struct UiRect(float X, float Y, float Width, float Height)
{
    public Vector2 Position => new(X, Y);
    public Vector2 Size => new(Width, Height);
    public bool Contains(Vector2 point) => point.X >= X && point.Y >= Y && point.X <= X + Width && point.Y <= Y + Height;
    public UiRect Intersect(UiRect other)
    {
        var x = MathF.Max(X, other.X);
        var y = MathF.Max(Y, other.Y);
        return new(x, y, MathF.Max(0, MathF.Min(X + Width, other.X + other.Width) - x),
            MathF.Max(0, MathF.Min(Y + Height, other.Y + other.Height) - y));
    }
    public UiRect Inset(UiThickness thickness) => new(
        X + thickness.Left,
        Y + thickness.Top,
        MathF.Max(0, Width - thickness.Horizontal),
        MathF.Max(0, Height - thickness.Vertical));
}

public sealed class UiTheme
{
    public Color PanelBackground { get; set; } = new(25, 30, 42, 245);
    public Color ButtonBackground { get; set; } = new(51, 65, 88, 255);
    public Color ButtonHover { get; set; } = new(72, 98, 134, 255);
    public Color ButtonPressed { get; set; } = new(39, 51, 71, 255);
    public Color ButtonFocused { get; set; } = new(87, 147, 205, 255);
    public Color ButtonDisabled { get; set; } = new(64, 67, 74, 255);
    public Color Text { get; set; } = Color.White;
    public Color MutedText { get; set; } = new(174, 186, 204, 255);
    public Color ProgressTrack { get; set; } = new(44, 49, 61, 255);
    public Color ProgressFill { get; set; } = new(76, 195, 139, 255);
    public Color FieldBackground { get; set; } = new(35, 42, 56, 255);
    public Color Accent { get; set; } = new(87, 147, 205, 255);
}

public sealed class UiPointerEvent(Vector2 position)
{
    public Vector2 Position { get; } = position;
    public bool Handled { get; set; }
}
