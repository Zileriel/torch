using System.Numerics;
using Raylib_cs;

namespace Torch;

public sealed class Sprite : GameObject
{
    public Sprite(Texture texture) => Texture = texture ?? throw new ArgumentNullException(nameof(texture));

    public Texture Texture { get; }
    public Vector2 Position { get; set; }
    public Vector2 Scale { get; set; } = Vector2.One;
    public float Rotation { get; set; }
    public Color Tint { get; set; } = Color.White;

    protected override void OnDraw()
    {
        var source = new Rectangle(0, 0, Texture.Width, Texture.Height);
        var size = new Vector2(Texture.Width * Scale.X, Texture.Height * Scale.Y);
        var destination = new Rectangle(Position.X, Position.Y, size.X, size.Y);
        Raylib.DrawTexturePro(Texture.NativeTexture, source, destination, Vector2.Zero, Rotation,
            new(Tint.R, Tint.G, Tint.B, Tint.A));
    }
}
