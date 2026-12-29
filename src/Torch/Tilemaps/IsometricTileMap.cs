using System.Numerics;
using System.Text.Json;
using Raylib_cs;
using Torch.Physics;

namespace Torch.Tilemaps;

public sealed class IsometricTileMap : GameObject
{
    private readonly int[] tiles;
    private readonly int[] elevations;
    private readonly TileSet tileSet;

    public IsometricTileMap(int width, int height, float tileWidth, float tileHeight, TileSet tileSet, float elevationStep = 12)
    {
        if (width <= 0 || height <= 0 || tileWidth <= 0 || tileHeight <= 0 || elevationStep < 0 ||
            !float.IsFinite(tileWidth) || !float.IsFinite(tileHeight) || !float.IsFinite(elevationStep))
            throw new ArgumentOutOfRangeException(nameof(width), "Map dimensions and projection sizes must be positive and finite.");
        Width = width;
        Height = height;
        TileWidth = tileWidth;
        TileHeight = tileHeight;
        ElevationStep = elevationStep;
        this.tileSet = tileSet ?? throw new ArgumentNullException(nameof(tileSet));
        tiles = new int[checked(width * height)];
        elevations = new int[tiles.Length];
    }

    public int Width { get; }
    public int Height { get; }
    public float TileWidth { get; }
    public float TileHeight { get; }
    public float ElevationStep { get; }

    public int GetTile(int x, int y) => tiles[Index(x, y)];
    public int GetElevation(int x, int y) => elevations[Index(x, y)];
    public bool IsWalkable(int x, int y) => !tileSet.Get(tiles[Index(x, y)]).IsSolid;

    public IEnumerable<(int X, int Y)> GetNavigableNeighbors(int x, int y, int maximumStep = 1)
    {
        var index = Index(x, y);
        if (maximumStep < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumStep));
        if (tileSet.Get(tiles[index]).IsSolid)
            yield break;
        foreach (var (offsetX, offsetY) in new[] { (0, -1), (1, 0), (0, 1), (-1, 0) })
        {
            var neighborX = x + offsetX;
            var neighborY = y + offsetY;
            if ((uint)neighborX >= Width || (uint)neighborY >= Height)
                continue;
            var neighborIndex = Index(neighborX, neighborY);
            if (!tileSet.Get(tiles[neighborIndex]).IsSolid &&
                Math.Abs(elevations[index] - elevations[neighborIndex]) <= maximumStep)
                yield return (neighborX, neighborY);
        }
    }

    public void SetTile(int x, int y, int id)
    {
        _ = tileSet.Get(id);
        tiles[Index(x, y)] = id;
    }

    public void SetElevation(int x, int y, int elevation)
    {
        if (elevation < 0)
            throw new ArgumentOutOfRangeException(nameof(elevation), "Elevation cannot be negative.");
        elevations[Index(x, y)] = elevation;
    }

    public Vector2 TileToWorld(int x, int y) => IsometricProjection.TileToWorld(x, y, TileWidth, TileHeight,
        GetElevation(x, y), ElevationStep) + Transform.Position;

    public (int X, int Y)? PickTile(Vector2 worldPosition)
    {
        var local = worldPosition - Transform.Position;
        var cells = Enumerable.Range(0, tiles.Length)
            .Select(index => (X: index % Width, Y: index / Width))
            .OrderByDescending(cell => cell.X + cell.Y)
            .ThenByDescending(cell => elevations[Index(cell.X, cell.Y)]);
        foreach (var cell in cells)
        {
            var center = IsometricProjection.TileToWorld(cell.X, cell.Y, TileWidth, TileHeight,
                elevations[Index(cell.X, cell.Y)], ElevationStep);
            var delta = local - center;
            if (MathF.Abs(delta.X) / (TileWidth * 0.5f) + MathF.Abs(delta.Y) / (TileHeight * 0.5f) <= 1)
                return cell;
        }
        return null;
    }

    public void Save(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        JsonSerializer.Serialize(stream, new Data(1, Width, Height, TileWidth, TileHeight, ElevationStep, tiles, elevations));
    }

    public static IsometricTileMap Load(Stream stream, TileSet tileSet)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var data = JsonSerializer.Deserialize<Data>(stream) ?? throw new InvalidDataException("Isometric map data is empty.");
        if (data.Version != 1 || data.Width <= 0 || data.Height <= 0 || data.TileWidth <= 0 || data.TileHeight <= 0 ||
            data.ElevationStep < 0 || data.Tiles is null || data.Elevations is null ||
            data.Tiles.Length != checked(data.Width * data.Height) || data.Elevations.Length != data.Tiles.Length ||
            data.Elevations.Any(elevation => elevation < 0))
            throw new InvalidDataException("Isometric map data has an unsupported version or invalid dimensions.");
        var map = new IsometricTileMap(data.Width, data.Height, data.TileWidth, data.TileHeight, tileSet, data.ElevationStep);
        for (var i = 0; i < data.Tiles.Length; i++)
        {
            _ = tileSet.Get(data.Tiles[i]);
            map.tiles[i] = data.Tiles[i];
            map.elevations[i] = data.Elevations[i];
        }
        return map;
    }

    protected override void OnStart()
    {
        var body = Scene!.Physics.CreateBody(this, PhysicsBodyType.Static);
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                if (!tileSet.Get(tiles[Index(x, y)]).IsSolid)
                    continue;
                var center = IsometricProjection.TileToWorld(x, y, TileWidth, TileHeight,
                    elevations[Index(x, y)], ElevationStep);
                body.AddPolygon([
                    center + new Vector2(0, -TileHeight / 2),
                    center + new Vector2(TileWidth / 2, 0),
                    center + new Vector2(0, TileHeight / 2),
                    center + new Vector2(-TileWidth / 2, 0)
                ], density: 0);
            }
    }

    protected override void OnDraw()
    {
        var order = Enumerable.Range(0, tiles.Length)
            .OrderBy(index => (index % Width + index / Width) * TileHeight * 0.5f - elevations[index] * ElevationStep)
            .ThenBy(index => index % Width);
        foreach (var index in order)
        {
            var x = index % Width;
            var y = index / Width;
            var definition = tileSet.Get(tiles[index]);
            var center = Transform.Position + IsometricProjection.TileToWorld(x, y, TileWidth, TileHeight,
                elevations[index], ElevationStep);
            var top = center + new Vector2(0, -TileHeight / 2);
            var right = center + new Vector2(TileWidth / 2, 0);
            var bottom = center + new Vector2(0, TileHeight / 2);
            var left = center + new Vector2(-TileWidth / 2, 0);

            var sideDepth = MathF.Max(definition.SideDepth, ElevationStep * elevations[index]);
            if (sideDepth > 0)
            {
                var drop = new Vector2(0, sideDepth);
                DrawFace(top, left, drop, Shade(definition.Color, 0.74f));
                DrawFace(top, right, drop, Shade(definition.Color, 0.82f));
                DrawFace(right, bottom, drop, Shade(definition.Color, 0.62f));
                DrawFace(bottom, left, drop, Shade(definition.Color, 0.52f));
            }
            var color = new Raylib_cs.Color(definition.Color.R, definition.Color.G, definition.Color.B, definition.Color.A);
            Raylib.DrawTriangle(top, left, center, color);
            Raylib.DrawTriangle(top, center, right, color);
            Raylib.DrawTriangle(center, left, bottom, color);
            Raylib.DrawTriangle(center, bottom, right, color);
            Raylib.DrawLineV(top, right, new(0, 0, 0, 30));
            Raylib.DrawLineV(right, bottom, new(0, 0, 0, 30));
            Raylib.DrawLineV(bottom, left, new(0, 0, 0, 30));
            Raylib.DrawLineV(left, top, new(0, 0, 0, 30));
        }
    }

    private int Index(int x, int y)
    {
        if ((uint)x >= Width || (uint)y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), "Tile coordinates are outside the map.");
        return y * Width + x;
    }

    private static Raylib_cs.Color Shade(Color color, float amount) => new((byte)(color.R * amount),
        (byte)(color.G * amount), (byte)(color.B * amount), color.A);

    private static void DrawFace(Vector2 start, Vector2 end, Vector2 drop, Raylib_cs.Color color)
    {
        Raylib.DrawTriangle(start, end, end + drop, color);
        Raylib.DrawTriangle(start, end + drop, start + drop, color);
    }

    private sealed record Data(int Version, int Width, int Height, float TileWidth, float TileHeight,
        float ElevationStep, int[] Tiles, int[] Elevations);
}
