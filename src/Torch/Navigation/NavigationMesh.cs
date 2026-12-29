using System.Numerics;

namespace Torch.Navigation;

public sealed class NavigationMesh
{
    private readonly Vector2[][] polygons;
    private readonly Vector2[] centers;
    private readonly NavigationGraph<int> graph = new();
    private readonly Dictionary<(int, int), Vector2> portals = [];

    public NavigationMesh(IEnumerable<IEnumerable<Vector2>> polygons)
    {
        ArgumentNullException.ThrowIfNull(polygons);
        this.polygons = polygons.Select(polygon => polygon.ToArray()).ToArray();
        if (this.polygons.Length == 0)
            throw new ArgumentException("A navigation mesh needs at least one polygon.", nameof(polygons));
        centers = new Vector2[this.polygons.Length];
        var edges = new Dictionary<(Vector2, Vector2), int>();
        var shared = new HashSet<(Vector2, Vector2)>();
        for (var index = 0; index < this.polygons.Length; index++)
        {
            var polygon = this.polygons[index];
            ValidatePolygon(polygon);
            centers[index] = polygon.Aggregate(Vector2.Zero, (sum, point) => sum + point / polygon.Length);
            graph.AddNode(index);
            for (var i = 0; i < polygon.Length; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Length];
                var edge = Compare(a, b) <= 0 ? (a, b) : (b, a);
                if (!edges.TryGetValue(edge, out var neighbor))
                    edges.Add(edge, index);
                else
                {
                    if (!shared.Add(edge))
                        throw new ArgumentException("A mesh edge cannot belong to more than two polygons.", nameof(polygons));
                    var midpoint = (a + b) / 2;
                    portals[(index, neighbor)] = midpoint;
                    portals[(neighbor, index)] = midpoint;
                }
            }
        }
        foreach (var ((from, to), _) in portals.Where(pair => pair.Key.Item1 < pair.Key.Item2))
            graph.Connect(from, to, Vector2.Distance(centers[from], centers[to]));
    }

    public int PolygonCount => polygons.Length;
    public IReadOnlyList<Vector2> GetPolygon(int index) => Array.AsReadOnly(polygons[index]);

    public int? FindPolygon(Vector2 point)
    {
        for (var index = 0; index < polygons.Length; index++)
            if (Contains(polygons[index], point))
                return index;
        return null;
    }

    public PathResult<Vector2> FindPath(Vector2 start, Vector2 goal, CancellationToken cancellation = default)
    {
        if (FindPolygon(start) is not { } from || FindPolygon(goal) is not { } to)
            return new(PathStatus.InvalidEndpoint, [], 0, 0);
        var result = Pathfinding.FindPath(graph, from, to, (a, b) => Vector2.Distance(centers[a], centers[b]), cancellation: cancellation);
        if (!result.Found)
            return new(result.Status, [], 0, result.Expanded);
        var points = new List<Vector2> { start };
        for (var i = 1; i < result.Nodes.Count; i++)
            points.Add(portals[(result.Nodes[i - 1], result.Nodes[i])]);
        if (points[^1] != goal)
            points.Add(goal);
        var distance = 0f;
        for (var i = 1; i < points.Count; i++)
            distance += Vector2.Distance(points[i - 1], points[i]);
        return new(PathStatus.Found, points.AsReadOnly(), distance, result.Expanded);
    }

    private static void ValidatePolygon(Vector2[] polygon)
    {
        if (polygon.Length < 3 || polygon.Any(point => !float.IsFinite(point.X) || !float.IsFinite(point.Y)))
            throw new ArgumentException("Navigation polygons need at least three finite vertices.", nameof(polygon));
        var sign = 0;
        for (var i = 0; i < polygon.Length; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Length];
            if (a == b)
                throw new ArgumentException("Navigation polygons cannot have zero length edges.", nameof(polygon));
            foreach (var point in polygon)
            {
                var cross = Cross(b - a, point - a);
                if (MathF.Abs(cross) < 0.0001f)
                    continue;
                var current = Math.Sign(cross);
                if (sign != 0 && current != sign)
                    throw new ArgumentException("Navigation polygons must be convex and ordered around their boundary.", nameof(polygon));
                sign = current;
            }
        }
        if (sign == 0)
            throw new ArgumentException("Navigation polygons must have nonzero area.", nameof(polygon));
    }

    private static bool Contains(Vector2[] polygon, Vector2 point)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
            return false;
        var sign = 0;
        for (var i = 0; i < polygon.Length; i++)
        {
            var cross = Cross(polygon[(i + 1) % polygon.Length] - polygon[i], point - polygon[i]);
            if (MathF.Abs(cross) < 0.0001f)
                continue;
            var current = Math.Sign(cross);
            if (sign != 0 && sign != current)
                return false;
            sign = current;
        }
        return true;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    private static int Compare(Vector2 a, Vector2 b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y);
}
