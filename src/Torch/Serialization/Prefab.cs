using System.Numerics;
using System.Text.Json;

namespace Torch;

public sealed class Prefab
{
    private const int Version = 1;
    private readonly ObjectRegistry registry;

    public Prefab(ObjectRegistry registry, string typeId)
    {
        this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
        ArgumentException.ThrowIfNullOrWhiteSpace(typeId);
        TypeId = typeId;
    }

    public string TypeId { get; }
    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public int RenderLayer { get; set; }
    public int DrawOrder { get; set; }
    public Vector2 Position { get; set; }
    public Vector2 Scale { get; set; } = Vector2.One;
    public float Rotation { get; set; }
    public JsonElement? State { get; set; }
    public HashSet<string> Tags { get; } = new(StringComparer.Ordinal);

    public GameObject Instantiate(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var gameObject = registry.Create(TypeId);
        gameObject.Name = Name;
        gameObject.Enabled = Enabled;
        gameObject.RenderLayer = RenderLayer;
        gameObject.DrawOrder = DrawOrder;
        gameObject.Transform.LocalPosition = Position;
        gameObject.Transform.LocalScale = Scale;
        gameObject.Transform.LocalRotation = Rotation;
        gameObject.Tags.UnionWith(Tags);
        if (State is { } state)
        {
            if (gameObject is not ISceneSerializable serializable)
                throw new InvalidOperationException($"Object type '{gameObject.GetType().Name}' cannot load custom state.");
            serializable.LoadState(state.Clone());
        }
        return scene.Add(gameObject);
    }

    public void Save(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        using var writer = new Utf8JsonWriter(destination, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteNumber("version", Version);
        writer.WriteString("type", TypeId);
        writer.WriteString("name", Name);
        writer.WriteBoolean("enabled", Enabled);
        writer.WriteNumber("renderLayer", RenderLayer);
        writer.WriteNumber("drawOrder", DrawOrder);
        writer.WritePropertyName("position");
        WriteVector(writer, Position);
        writer.WritePropertyName("scale");
        WriteVector(writer, Scale);
        writer.WriteNumber("rotation", Rotation);
        if (State is { } state)
        {
            writer.WritePropertyName("state");
            state.WriteTo(writer);
        }
        writer.WritePropertyName("tags");
        writer.WriteStartArray();
        foreach (var tag in Tags.Order(StringComparer.Ordinal))
            writer.WriteStringValue(tag);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public static Prefab Load(Stream source, ObjectRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(registry);
        using var document = JsonDocument.Parse(source);
        var root = document.RootElement;
        if (!root.TryGetProperty("version", out var version) || version.GetInt32() != Version)
            throw new InvalidDataException("Unsupported prefab document version.");
        var prefab = new Prefab(registry, root.GetProperty("type").GetString()!)
        {
            Name = root.GetProperty("name").GetString() ?? string.Empty,
            Enabled = root.GetProperty("enabled").GetBoolean(),
            Position = ReadVector(root.GetProperty("position")),
            Scale = ReadVector(root.GetProperty("scale")),
            Rotation = root.GetProperty("rotation").GetSingle()
        };
        if (root.TryGetProperty("renderLayer", out var layer))
            prefab.RenderLayer = layer.GetInt32();
        if (root.TryGetProperty("drawOrder", out var order))
            prefab.DrawOrder = order.GetInt32();
        if (root.TryGetProperty("state", out var state))
            prefab.State = state.Clone();
        foreach (var tag in root.GetProperty("tags").EnumerateArray())
            prefab.Tags.Add(tag.GetString()!);
        return prefab;
    }

    private static void WriteVector(Utf8JsonWriter writer, Vector2 value)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }

    private static Vector2 ReadVector(JsonElement value) => new(value[0].GetSingle(), value[1].GetSingle());
}
