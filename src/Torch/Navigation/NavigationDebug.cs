using System.Numerics;

namespace Torch.Navigation;

public sealed class NavigationDebug(NavigationGrid grid) : GameObject
{
    public NavigationGrid Grid { get; } = grid ?? throw new ArgumentNullException(nameof(grid));
    public IReadOnlyList<GridPoint> Path { get; set; } = [];
    public bool ShowGrid { get; set; } = true;
    public Color BlockedColor { get; set; } = new(220, 65, 65, 80);
    public Color GridColor { get; set; } = new(255, 255, 255, 35);
    public Color PathColor { get; set; } = Color.Gold;

    protected override void OnDraw()
    {
        if (ShowGrid)
            for (var y = 0; y < Grid.Height; y++)
            for (var x = 0; x < Grid.Width; x++)
            {
                var cell = new GridPoint(x, y);
                var corner = Grid.Origin + new Vector2(x, y) * Grid.CellSize;
                if (!Grid.Contains(cell))
                    Draw2D.Rectangle(corner, new(Grid.CellSize), BlockedColor);
                Draw2D.Line(corner, corner + new Vector2(Grid.CellSize, 0), 1, GridColor);
                Draw2D.Line(corner, corner + new Vector2(0, Grid.CellSize), 1, GridColor);
            }
        DrawPath(Path.Select(Grid.CellCenter), PathColor);
    }

    public static void DrawPath(IEnumerable<Vector2> points, Color color, float thickness = 2)
    {
        ArgumentNullException.ThrowIfNull(points);
        Vector2? previous = null;
        foreach (var point in points)
        {
            if (previous is { } start)
                Draw2D.Line(start, point, thickness, color);
            Draw2D.Circle(point, thickness * 1.5f, color);
            previous = point;
        }
    }
}
