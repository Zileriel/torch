using System.Numerics;
using Raylib_cs;

namespace Torch;

public sealed class Sprite : GameObject
{
    public Sprite(Texture texture) => Texture = texture ?? throw new ArgumentNullException(nameof(texture));

    public Texture Texture { get; }
    public Vector2 Position { get => Transform.Position; set => Transform.Position = value; }
    public Vector2 Scale { get => Transform.LocalScale; set => Transform.LocalScale = value; }
    public float Rotation { get => Transform.LocalRotation; set => Transform.LocalRotation = value; }
    public Color Tint { get; set; } = Color.White;

    protected override void OnDraw()
    {
        if (!Transform.TryDecompose(Transform.WorldMatrix, out var scale, out var rotation, out var position))
            return;
        var source = new Rectangle(0, 0, Texture.Width, Texture.Height);
        var size = new Vector2(Texture.Width * scale.X, Texture.Height * scale.Y);
        var destination = new Rectangle(position.X, position.Y, size.X, size.Y);
        Raylib.DrawTexturePro(Texture.NativeTexture, source, destination, Vector2.Zero, rotation * (180 / MathF.PI),
            new(Tint.R, Tint.G, Tint.B, Tint.A));
    }
}
