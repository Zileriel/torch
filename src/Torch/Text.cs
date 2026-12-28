using System.Numerics;
using Raylib_cs;

namespace Torch;

public sealed class Text : GameObject
{
    public string Value { get; set; } = string.Empty;
    public Vector2 Position { get => Transform.Position; set => Transform.Position = value; }
    public int FontSize { get; set; } = 20;
    public Color Tint { get; set; } = Color.White;

    protected override void OnDraw()
    {
        if (FontSize <= 0)
            throw new InvalidOperationException("Font size must be positive.");
        Raylib.DrawText(Value, (int)Position.X, (int)Position.Y, FontSize,
            new(Tint.R, Tint.G, Tint.B, Tint.A));
    }
}
