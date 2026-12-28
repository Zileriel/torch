namespace Torch;

public sealed class InputMap
{
    private readonly Dictionary<string, HashSet<Key>> actions = new(StringComparer.Ordinal);

    public void Bind(string action, Key key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        if (!actions.TryGetValue(action, out var bindings))
            actions.Add(action, bindings = []);
        bindings.Add(key);
    }

    public bool Unbind(string action, Key key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        return actions.TryGetValue(action, out var bindings) && bindings.Remove(key);
    }

    public IReadOnlySet<Key> GetBindings(string action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        return actions.TryGetValue(action, out var bindings)
            ? new HashSet<Key>(bindings)
            : throw new KeyNotFoundException($"Input action '{action}' is not bound.");
    }

    public bool IsDown(string action) => Find(action).Any(Input.IsDown);
    public bool WasPressed(string action) => Find(action).Any(Input.WasPressed);

    private HashSet<Key> Find(string action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        return actions.TryGetValue(action, out var bindings)
            ? bindings
            : throw new KeyNotFoundException($"Input action '{action}' is not bound.");
    }
}
