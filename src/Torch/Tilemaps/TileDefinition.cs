namespace Torch.Tilemaps;

public sealed record TileDefinition(Color Color, bool IsSolid = false)
{
    public float SideDepth { get; init; }
}
