using System.Numerics;
using System.Text.Json;
using Raylib_cs;
using Torch.Physics;

namespace Torch.Tilemaps;

public sealed class TileMap : GameObject
{
    private readonly int[] tiles;
    private readonly TileSet tileSet;

    public TileMap(int width, int height, float tileSize, TileSet tileSet)
    {
        if (width <= 0 || height <= 0 || tileSize <= 0 || !float.IsFinite(tileSize))
            throw new ArgumentOutOfRangeException(nameof(width), "Map dimensions and tile size must be positive.");
        Width = width;
        Height = height;
        TileSize = tileSize;
        this.tileSet = tileSet ?? throw new ArgumentNullException(nameof(tileSet));
        tiles = new int[checked(width * height)];
    }

    public int Width { get; }
    public int Height { get; }
    public float TileSize { get; }

    public int GetTile(int x, int y) => tiles[Index(x, y)];

    public void SetTile(int x, int y, int id)
    {
        _ = tileSet.Get(id);
        tiles[Index(x, y)] = id;
    }

    public void Save(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        JsonSerializer.Serialize(stream, new TileMapData(1, Width, Height, TileSize, tiles));
    }

    public static TileMap Load(Stream stream, TileSet tileSet)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var data = JsonSerializer.Deserialize<TileMapData>(stream)
            ?? throw new InvalidDataException("Tile map data is empty.");
        if (data.Version != 1 || data.Width <= 0 || data.Height <= 0 || data.TileSize <= 0 ||
            data.Tiles is null || data.Tiles.Length != checked(data.Width * data.Height))
            throw new InvalidDataException("Tile map data has an unsupported version or invalid dimensions.");
        var map = new TileMap(data.Width, data.Height, data.TileSize, tileSet);
        for (var i = 0; i < data.Tiles.Length; i++)
        {
            _ = tileSet.Get(data.Tiles[i]);
            map.tiles[i] = data.Tiles[i];
        }
        return map;
    }

    protected override void OnStart()
    {
        var body = Scene!.Physics.CreateBody(this, PhysicsBodyType.Static);
        for (var y = 0; y < Height; y++)
        {
            var x = 0;
            while (x < Width)
            {
                if (!tileSet.Get(tiles[y * Width + x]).IsSolid)
                {
                    x++;
                    continue;
                }
                var start = x;
                while (x < Width && tileSet.Get(tiles[y * Width + x]).IsSolid)
                    x++;
                body.AddBox(new((x - start) * TileSize, TileSize),
                    new(((start + x) * TileSize / 2), (y + 0.5f) * TileSize));
            }
        }
    }

    protected override void OnDraw()
    {
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var color = tileSet.Get(tiles[y * Width + x]).Color;
                var left = Transform.Position.X + x * TileSize;
                var top = Transform.Position.Y + y * TileSize;
                Raylib.DrawRectangleV(new(left, top), new(TileSize, TileSize), new(color.R, color.G, color.B, color.A));
                Raylib.DrawRectangleLines((int)left, (int)top, (int)TileSize, (int)TileSize, new(0, 0, 0, 24));
            }
    }

    private int Index(int x, int y)
    {
        if ((uint)x >= Width || (uint)y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), "Tile coordinates are outside the map.");
        return y * Width + x;
    }

    private sealed record TileMapData(int Version, int Width, int Height, float TileSize, int[] Tiles);
}
