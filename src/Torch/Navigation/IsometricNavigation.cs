using System.Numerics;
using Torch.Tilemaps;

namespace Torch.Navigation;

public sealed class IsometricNavigation : INavigationGraph<GridPoint>
{
    private readonly IsometricTileMap map;
    private readonly int maximumStep;

    public IsometricNavigation(IsometricTileMap map, int maximumStep = 1)
    {
        this.map = map ?? throw new ArgumentNullException(nameof(map));
        this.maximumStep = maximumStep >= 0 ? maximumStep : throw new ArgumentOutOfRangeException(nameof(maximumStep));
    }

    public bool Contains(GridPoint node) => node.X >= 0 && node.Y >= 0 && node.X < map.Width && node.Y < map.Height && map.IsWalkable(node.X, node.Y);

    public IEnumerable<NavigationEdge<GridPoint>> GetNeighbors(GridPoint node)
    {
        if (!Contains(node))
            yield break;
        foreach (var (x, y) in map.GetNavigableNeighbors(node.X, node.Y, maximumStep))
            yield return new(new(x, y), 1);
    }

    public float Estimate(GridPoint from, GridPoint to) => Math.Abs((long)from.X - to.X) + Math.Abs((long)from.Y - to.Y);
    public Vector2 ToWorld(GridPoint point) => map.TileToWorld(point.X, point.Y);
}
