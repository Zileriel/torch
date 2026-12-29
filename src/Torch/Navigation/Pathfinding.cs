namespace Torch.Navigation;

public enum PathStatus { Found, NoPath, InvalidEndpoint, SearchLimit }

public sealed record PathResult<T>(PathStatus Status, IReadOnlyList<T> Nodes, float Cost, int Expanded) where T : notnull
{
    public bool Found => Status == PathStatus.Found;
}

public static class Pathfinding
{
    public static PathResult<T> FindPath<T>(INavigationGraph<T> graph, T start, T goal,
        Func<T, T, float>? heuristic = null, int maxExpanded = int.MaxValue, CancellationToken cancellation = default) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (maxExpanded <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxExpanded));
        if (!graph.Contains(start) || !graph.Contains(goal))
            return new(PathStatus.InvalidEndpoint, [], 0, 0);

        float Estimate(T node)
        {
            var value = heuristic?.Invoke(node, goal) ?? 0;
            return float.IsFinite(value) && value >= 0 ? value : throw new ArgumentException("Heuristics must be finite and nonnegative.", nameof(heuristic));
        }

        var frontier = new PriorityQueue<(T Node, float Cost), (float Score, float Estimate, long Sequence)>();
        var costs = new Dictionary<T, float> { [start] = 0 };
        var previous = new Dictionary<T, T>();
        var estimate = Estimate(start);
        long sequence = 0;
        frontier.Enqueue((start, 0), (estimate, estimate, sequence++));
        var expanded = 0;
        while (frontier.TryDequeue(out var entry, out _))
        {
            cancellation.ThrowIfCancellationRequested();
            if (entry.Cost != costs[entry.Node])
                continue;
            if (EqualityComparer<T>.Default.Equals(entry.Node, goal))
            {
                var path = new List<T> { goal };
                var node = goal;
                while (previous.TryGetValue(node, out var parent))
                {
                    path.Add(parent);
                    node = parent;
                }
                path.Reverse();
                return new(PathStatus.Found, path.AsReadOnly(), entry.Cost, expanded);
            }
            if (expanded >= maxExpanded)
                return new(PathStatus.SearchLimit, [], 0, expanded);
            expanded++;
            foreach (var edge in graph.GetNeighbors(entry.Node))
            {
                if (!float.IsFinite(edge.Cost) || edge.Cost <= 0 || !graph.Contains(edge.Node))
                    throw new InvalidOperationException("Navigation edges must lead to valid nodes with positive finite costs.");
                var cost = entry.Cost + edge.Cost;
                if (!float.IsFinite(cost))
                    throw new InvalidOperationException("Navigation cost overflowed.");
                if (costs.TryGetValue(edge.Node, out var known) && cost >= known)
                    continue;
                costs[edge.Node] = cost;
                previous[edge.Node] = entry.Node;
                estimate = Estimate(edge.Node);
                frontier.Enqueue((edge.Node, cost), (cost + estimate, estimate, sequence++));
            }
        }
        return new(PathStatus.NoPath, [], 0, expanded);
    }
}
