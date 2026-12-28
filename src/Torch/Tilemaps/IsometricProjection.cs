using System.Numerics;

namespace Torch.Tilemaps;

public static class IsometricProjection
{
    public static Vector2 TileToWorld(float x, float y, float tileWidth, float tileHeight, int elevation = 0, float elevationStep = 0)
    {
        ValidateSize(tileWidth, tileHeight);
        return new((x - y) * tileWidth * 0.5f, (x + y) * tileHeight * 0.5f - elevation * elevationStep);
    }

    public static Vector2 WorldToTile(Vector2 world, float tileWidth, float tileHeight, int elevation = 0, float elevationStep = 0)
    {
        ValidateSize(tileWidth, tileHeight);
        var y = world.Y + elevation * elevationStep;
        return new(world.X / tileWidth + y / tileHeight, -world.X / tileWidth + y / tileHeight);
    }

    private static void ValidateSize(float tileWidth, float tileHeight)
    {
        if (!float.IsFinite(tileWidth) || !float.IsFinite(tileHeight) || tileWidth <= 0 || tileHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(tileWidth), "Isometric tile dimensions must be positive finite values.");
    }
}
