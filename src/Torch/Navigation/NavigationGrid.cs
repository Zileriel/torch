using System.Numerics;
using Torch.Tilemaps;

namespace Torch.Navigation;

public readonly record struct GridPoint(int X, int Y);

public sealed class NavigationGrid : INavigationGraph<GridPoint>
{
    private readonly bool[] walkable;
    private readonly float[] costs;
    private static readonly GridPoint[] Directions = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0),
        new(1, -1), new(1, 1), new(-1, 1), new(-1, -1)];

    public NavigationGrid(int width, int height, float cellSize = 1, Vector2 origin = default)
    {
        if (width <= 0 || height <= 0 || !float.IsFinite(cellSize) || cellSize <= 0 || !float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
            throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        CellSize = cellSize;
        Origin = origin;
        walkable = new bool[checked(width * height)];
        costs = new float[walkable.Length];
        Array.Fill(walkable, true);
        Array.Fill(costs, 1);
    }

    public int Width { get; }
    public int Height { get; }
    public float CellSize { get; }
    public Vector2 Origin { get; }
    public bool AllowDiagonals { get; set; }
    public bool InBounds(GridPoint point) => (uint)point.X < Width && (uint)point.Y < Height;
    public bool Contains(GridPoint point) => InBounds(point) && walkable[Index(point)];
    public void SetWalkable(GridPoint point, bool value) => walkable[Index(point)] = value;
    public float GetCost(GridPoint point) => costs[Index(point)];
    public void SetCost(GridPoint point, float cost)
    {
        if (!float.IsFinite(cost) || cost < 1)
            throw new ArgumentOutOfRangeException(nameof(cost), "Cell costs must be at least one.");
        costs[Index(point)] = cost;
    }

    public GridPoint WorldToCell(Vector2 point) => new((int)MathF.Floor((point.X - Origin.X) / CellSize),
        (int)MathF.Floor((point.Y - Origin.Y) / CellSize));
    public Vector2 CellCenter(GridPoint point) => Origin + new Vector2(point.X + 0.5f, point.Y + 0.5f) * CellSize;

    public IEnumerable<NavigationEdge<GridPoint>> GetNeighbors(GridPoint node)
    {
        if (!Contains(node))
            yield break;
        for (var i = 0; i < (AllowDiagonals ? 8 : 4); i++)
        {
            var direction = Directions[i];
            var next = new GridPoint(node.X + direction.X, node.Y + direction.Y);
            if (!Contains(next))
                continue;
            if (i >= 4 && (!Contains(new(node.X + direction.X, node.Y)) || !Contains(new(node.X, node.Y + direction.Y))))
                continue;
            yield return new(next, GetCost(next) * (i >= 4 ? MathF.Sqrt(2) : 1));
        }
    }

    public float Estimate(GridPoint from, GridPoint to)
    {
        var dx = Math.Abs((long)from.X - to.X);
        var dy = Math.Abs((long)from.Y - to.Y);
        return AllowDiagonals ? Math.Max(dx, dy) + (MathF.Sqrt(2) - 1) * Math.Min(dx, dy) : dx + dy;
    }

    public bool HasLineOfSight(GridPoint from, GridPoint to)
    {
        if (!Contains(from) || !Contains(to))
            return false;
        var x = from.X;
        var y = from.Y;
        var dx = Math.Abs(to.X - x);
        var dy = Math.Abs(to.Y - y);
        var sx = Math.Sign(to.X - x);
        var sy = Math.Sign(to.Y - y);
        var error = dx - dy;
        while (x != to.X || y != to.Y)
        {
            var twice = 2L * error;
            var nextX = x;
            var nextY = y;
            if (twice > -dy) { error -= dy; nextX += sx; }
            if (twice < dx) { error += dx; nextY += sy; }
            if (nextX != x && nextY != y && (!Contains(new(nextX, y)) || !Contains(new(x, nextY))))
                return false;
            x = nextX;
            y = nextY;
            if (!Contains(new(x, y)))
                return false;
        }
        return true;
    }

    public static NavigationGrid FromTileMap(TileMap map, Func<int, bool> isWalkable)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(isWalkable);
        var grid = new NavigationGrid(map.Width, map.Height, map.TileSize, map.Transform.Position);
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
            grid.SetWalkable(new(x, y), isWalkable(map.GetTile(x, y)));
        return grid;
    }

    private int Index(GridPoint point) => InBounds(point) ? point.Y * Width + point.X : throw new ArgumentOutOfRangeException(nameof(point));
}
