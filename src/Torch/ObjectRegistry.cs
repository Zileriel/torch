namespace Torch;

public sealed class ObjectRegistry
{
    private readonly Dictionary<string, Registration> byId = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, Registration> byType = [];

    public void Register<T>(string id, Func<T> factory) where T : GameObject
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(factory);
        if (byId.ContainsKey(id))
            throw new InvalidOperationException($"Object type id '{id}' is already registered.");
        var type = typeof(T);
        if (byType.ContainsKey(type))
            throw new InvalidOperationException($"Object type '{type.Name}' is already registered.");
        var registration = new Registration(id, type, () => factory());
        byId.Add(id, registration);
        byType.Add(type, registration);
    }

    public GameObject Create(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (!byId.TryGetValue(id, out var registration))
            throw new KeyNotFoundException($"Object type id '{id}' is not registered.");
        return registration.Factory() ?? throw new InvalidOperationException($"Factory for '{id}' returned null.");
    }

    internal string GetId(GameObject gameObject) => byType.TryGetValue(gameObject.GetType(), out var registration)
        ? registration.Id
        : throw new InvalidOperationException($"Object type '{gameObject.GetType().Name}' is not registered.");

    private sealed record Registration(string Id, Type Type, Func<GameObject> Factory);
}
