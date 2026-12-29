namespace Torch.Navigation;

public readonly record struct NavigationEdge<T>(T Node, float Cost);

public interface INavigationGraph<T> where T : notnull
{
    bool Contains(T node);
    IEnumerable<NavigationEdge<T>> GetNeighbors(T node);
}

public sealed class NavigationGraph<T> : INavigationGraph<T> where T : notnull
{
    private readonly Dictionary<T, Dictionary<T, float>> edges = [];

    public IEnumerable<T> Nodes => edges.Keys;
    public bool Contains(T node) => edges.ContainsKey(node);
    public bool AddNode(T node) => edges.TryAdd(node, []);

    public bool RemoveNode(T node)
    {
        if (!edges.Remove(node))
            return false;
        foreach (var neighbors in edges.Values)
            neighbors.Remove(node);
        return true;
    }

    public void Connect(T from, T to, float cost = 1, bool bidirectional = true)
    {
        if (!float.IsFinite(cost) || cost <= 0)
            throw new ArgumentOutOfRangeException(nameof(cost));
        if (!edges.ContainsKey(from) || !edges.ContainsKey(to))
            throw new KeyNotFoundException("Both nodes must be added before connecting them.");
        edges[from][to] = cost;
        if (bidirectional)
            edges[to][from] = cost;
    }

    public bool Disconnect(T from, T to, bool bidirectional = true)
    {
        if (!edges.TryGetValue(from, out var neighbors))
            return false;
        var removed = neighbors.Remove(to);
        if (bidirectional && edges.TryGetValue(to, out var reverse))
            reverse.Remove(from);
        return removed;
    }

    public IEnumerable<NavigationEdge<T>> GetNeighbors(T node) => edges.TryGetValue(node, out var neighbors)
        ? neighbors.Select(pair => new NavigationEdge<T>(pair.Key, pair.Value)) : [];
}
