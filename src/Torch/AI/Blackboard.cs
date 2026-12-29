namespace Torch.AI;

public sealed class Blackboard
{
    private readonly Dictionary<string, object?> values = new(StringComparer.Ordinal);
    public void Set<T>(string key, T value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        values[key] = value;
    }

    public T Get<T>(string key) => TryGet<T>(key, out var value) ? value : throw new KeyNotFoundException($"No {typeof(T).Name} value exists for '{key}'.");
    public bool TryGet<T>(string key, out T value)
    {
        if (values.TryGetValue(key, out var stored) && stored is T typed)
        {
            value = typed;
            return true;
        }
        value = default!;
        return false;
    }

    public bool Remove(string key) => values.Remove(key);
    public void Clear() => values.Clear();
}
