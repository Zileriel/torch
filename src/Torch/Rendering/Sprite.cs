using System.Numerics;
using Raylib_cs;

namespace Torch;

public class Sprite : GameObject
{
    private TextureRegion? sourceRegion;

    public Sprite(Texture texture) => Texture = texture ?? throw new ArgumentNullException(nameof(texture));

    public Texture Texture { get; }
    public Vector2 Position { get => Transform.Position; set => Transform.Position = value; }
    public Vector2 Scale { get => Transform.LocalScale; set => Transform.LocalScale = value; }
    public float Rotation { get => Transform.LocalRotation; set => Transform.LocalRotation = value; }
    public Color Tint { get; set; } = Color.White;
    public TextureRegion? SourceRegion
    {
        get => sourceRegion;
        set
        {
            if (value is { } region && (region.X < 0 || region.Y < 0 || region.Width <= 0 || region.Height <= 0 ||
                region.X + region.Width > Texture.Width || region.Y + region.Height > Texture.Height))
                throw new ArgumentOutOfRangeException(nameof(value), "The source region must fit inside the sprite texture.");
            sourceRegion = value;
        }
    }

    protected override void OnDraw()
    {
        if (!Transform.TryDecompose(Transform.WorldMatrix, out var scale, out var rotation, out var position))
            return;
        if (Scene?.SnapSprites == true)
            position = new(MathF.Round(position.X), MathF.Round(position.Y));
        var region = SourceRegion;
        var source = region is { } rectangle
            ? new Rectangle(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height)
            : new Rectangle(0, 0, Texture.Width, Texture.Height);
        var size = new Vector2(source.Width * scale.X, source.Height * scale.Y);
        var destination = new Rectangle(position.X, position.Y, size.X, size.Y);
        Raylib.DrawTexturePro(Texture.NativeTexture, source, destination, Vector2.Zero, rotation * (180 / MathF.PI),
            new(Tint.R, Tint.G, Tint.B, Tint.A));
    }
}
