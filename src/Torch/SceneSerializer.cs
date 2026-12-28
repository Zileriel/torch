using System.Numerics;
using System.Text.Json;

namespace Torch;

public static class SceneSerializer
{
    private const int Version = 1;

    public static void Save(Scene scene, ObjectRegistry registry, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(destination);
        var ids = scene.Objects.Select((gameObject, index) => (gameObject, index))
            .ToDictionary(pair => pair.gameObject, pair => pair.index);
        using var writer = new Utf8JsonWriter(destination, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteNumber("version", Version);
        writer.WritePropertyName("camera");
        writer.WriteStartObject();
        WriteVector(writer, "position", scene.Camera.Position);
        writer.WriteNumber("zoom", scene.Camera.Zoom);
        writer.WriteEndObject();
        writer.WritePropertyName("objects");
        writer.WriteStartArray();
        for (var index = 0; index < scene.Objects.Count; index++)
        {
            var gameObject = scene.Objects[index];
            writer.WriteStartObject();
            writer.WriteNumber("id", index);
            writer.WriteString("type", registry.GetId(gameObject));
            writer.WriteString("name", gameObject.Name);
            writer.WriteBoolean("enabled", gameObject.Enabled);
            WriteVector(writer, "position", gameObject.Transform.LocalPosition);
            WriteVector(writer, "scale", gameObject.Transform.LocalScale);
            writer.WriteNumber("rotation", gameObject.Transform.LocalRotation);
            if (gameObject is ISceneSerializable serializable)
            {
                writer.WritePropertyName("state");
                serializable.SaveState().WriteTo(writer);
            }
            if (gameObject.Transform.Parent is { } parent && ids.TryGetValue(parent.Owner, out var parentId))
                writer.WriteNumber("parent", parentId);
            writer.WritePropertyName("tags");
            writer.WriteStartArray();
            foreach (var tag in gameObject.Tags.Order(StringComparer.Ordinal))
                writer.WriteStringValue(tag);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public static Scene Load(Stream source, ObjectRegistry registry, Logger? logger = null, string? assetDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(registry);
        var scene = new Scene(logger, assetDirectory);
        try
        {
            LoadInto(scene, source, registry);
            return scene;
        }
        catch
        {
            scene.Dispose();
            throw;
        }
    }

    public static void LoadInto(Scene scene, Stream source, ObjectRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(registry);
        using var document = JsonDocument.Parse(source);
        var root = document.RootElement;
        if (!root.TryGetProperty("version", out var version) || version.GetInt32() != Version)
            throw new InvalidDataException("Unsupported scene document version.");
        var previousCameraPosition = scene.Camera.Position;
        var previousCameraZoom = scene.Camera.Zoom;
        var cameraPosition = previousCameraPosition;
        var cameraZoom = previousCameraZoom;
        var hasCamera = root.TryGetProperty("camera", out var camera);
        if (hasCamera)
        {
            cameraPosition = ReadVector(camera.GetProperty("position"));
            cameraZoom = camera.GetProperty("zoom").GetSingle();
            if (!float.IsFinite(cameraZoom) || cameraZoom <= 0)
                throw new InvalidDataException("Camera zoom must be a positive finite number.");
        }

        var createdObjects = new List<GameObject>();
        var addedObjects = new List<GameObject>();
        try
        {
            var records = new List<ObjectRecord>();
            var objects = new Dictionary<int, GameObject>();
            foreach (var element in root.GetProperty("objects").EnumerateArray())
            {
                var id = element.GetProperty("id").GetInt32();
                if (objects.ContainsKey(id))
                    throw new InvalidDataException($"Duplicate scene object id {id}.");
                var gameObject = registry.Create(element.GetProperty("type").GetString()!);
                createdObjects.Add(gameObject);
                gameObject.Name = element.GetProperty("name").GetString() ?? string.Empty;
                gameObject.Enabled = element.GetProperty("enabled").GetBoolean();
                gameObject.Transform.LocalPosition = ReadVector(element.GetProperty("position"));
                gameObject.Transform.LocalScale = ReadVector(element.GetProperty("scale"));
                gameObject.Transform.LocalRotation = element.GetProperty("rotation").GetSingle();
                foreach (var tag in element.GetProperty("tags").EnumerateArray())
                    gameObject.Tags.Add(tag.GetString()!);
                if (element.TryGetProperty("state", out var state))
                {
                    if (gameObject is not ISceneSerializable serializable)
                        throw new InvalidDataException($"Object type '{gameObject.GetType().Name}' cannot load custom state.");
                    serializable.LoadState(state.Clone());
                }
                int? parentId = element.TryGetProperty("parent", out var parent) ? parent.GetInt32() : null;
                objects.Add(id, gameObject);
                records.Add(new(id, gameObject, parentId));
            }

            foreach (var record in records)
            {
                if (record.ParentId is not { } parentId)
                    continue;
                if (!objects.TryGetValue(parentId, out var parent))
                    throw new InvalidDataException($"Scene object {record.Id} references missing parent {parentId}.");
                record.GameObject.Transform.SetParent(parent.Transform);
            }
            if (hasCamera)
            {
                scene.Camera.Position = cameraPosition;
                scene.Camera.Zoom = cameraZoom;
            }
            foreach (var record in records)
            {
                scene.Add(record.GameObject);
                addedObjects.Add(record.GameObject);
            }
        }
        catch
        {
            scene.Camera.Position = previousCameraPosition;
            scene.Camera.Zoom = previousCameraZoom;
            foreach (var gameObject in addedObjects)
                if (gameObject.Scene == scene)
                    scene.Remove(gameObject);
            foreach (var gameObject in createdObjects)
                gameObject.Dispose();
            throw;
        }
    }

    private static void WriteVector(Utf8JsonWriter writer, string name, Vector2 value)
    {
        writer.WritePropertyName(name);
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }

    private static Vector2 ReadVector(JsonElement value) => new(value[0].GetSingle(), value[1].GetSingle());

    private sealed record ObjectRecord(int Id, GameObject GameObject, int? ParentId);
}
