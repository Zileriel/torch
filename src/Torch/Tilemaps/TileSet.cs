namespace Torch.Tilemaps;

public sealed class TileSet
{
    private readonly Dictionary<int, TileDefinition> definitions = [];

    public TileSet Add(int id, TileDefinition definition)
    {
        if (id < 0)
            throw new ArgumentOutOfRangeException(nameof(id));
        ArgumentNullException.ThrowIfNull(definition);
        if (!float.IsFinite(definition.SideDepth) || definition.SideDepth < 0)
            throw new ArgumentOutOfRangeException(nameof(definition), "Tile side depth must be finite and non-negative.");
        definitions[id] = definition;
        return this;
    }

    public TileDefinition Get(int id) => definitions.TryGetValue(id, out var definition)
        ? definition
        : throw new InvalidDataException($"Tile ID {id} is not defined in this tile set.");
}
