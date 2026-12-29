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
        if (scene.WorldSize is { } size) WriteVector(writer, "sceneSize", size);
        writer.WritePropertyName("camera");
        WriteCamera(writer, scene.Camera);
        writer.WritePropertyName("cameras");
        writer.WriteStartArray();
        foreach (var camera in scene.Cameras.Skip(1))
            WriteCamera(writer, camera);
        writer.WriteEndArray();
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
            writer.WriteNumber("renderLayer", gameObject.RenderLayer);
            writer.WriteNumber("drawOrder", gameObject.DrawOrder);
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
        var worldSize = scene.WorldSize;
        if (root.TryGetProperty("sceneSize", out var dimensions))
        {
            var size = ReadVector(dimensions);
            if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0 || size.Y <= 0)
                throw new InvalidDataException("Scene dimensions must be finite and positive.");
            worldSize = size;
        }
        var previousCamera = new Camera();
        CopyCamera(scene.Camera, previousCamera);
        var loadedCamera = new Camera();
        CopyCamera(scene.Camera, loadedCamera);
        var hasCamera = root.TryGetProperty("camera", out var camera);
        if (hasCamera)
            ReadCamera(camera, loadedCamera);
        var extraCameras = new List<Camera>();
        if (root.TryGetProperty("cameras", out var cameras))
            foreach (var element in cameras.EnumerateArray())
            {
                var extra = new Camera();
                ReadCamera(element, extra);
                extraCameras.Add(extra);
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
                if (element.TryGetProperty("renderLayer", out var layer))
                    gameObject.RenderLayer = layer.GetInt32();
                if (element.TryGetProperty("drawOrder", out var order))
                    gameObject.DrawOrder = order.GetInt32();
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
                CopyCamera(loadedCamera, scene.Camera);
            foreach (var extra in extraCameras)
                scene.AddCamera(extra);
            foreach (var record in records)
            {
                scene.Add(record.GameObject);
                addedObjects.Add(record.GameObject);
            }
            scene.WorldSize = worldSize;
        }
        catch
        {
            CopyCamera(previousCamera, scene.Camera);
            foreach (var extra in extraCameras)
                scene.RemoveCamera(extra);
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

    private static void WriteCamera(Utf8JsonWriter writer, Camera camera)
    {
        writer.WriteStartObject();
        WriteVector(writer, "position", camera.Position);
        writer.WriteNumber("zoom", camera.Zoom);
        writer.WriteNumber("order", camera.Order);
        writer.WriteNumber("layerMask", camera.LayerMask);
        writer.WriteBoolean("enabled", camera.Enabled);
        if (camera.Viewport is { } view)
        {
            writer.WritePropertyName("viewport");
            writer.WriteStartArray();
            writer.WriteNumberValue(view.X);
            writer.WriteNumberValue(view.Y);
            writer.WriteNumberValue(view.Width);
            writer.WriteNumberValue(view.Height);
            writer.WriteEndArray();
        }
        if (camera.ClearColor is { } color)
        {
            writer.WritePropertyName("clearColor");
            writer.WriteStartArray();
            writer.WriteNumberValue(color.R);
            writer.WriteNumberValue(color.G);
            writer.WriteNumberValue(color.B);
            writer.WriteNumberValue(color.A);
            writer.WriteEndArray();
        }
        writer.WriteEndObject();
    }

    private static void ReadCamera(JsonElement element, Camera camera)
    {
        camera.Position = ReadVector(element.GetProperty("position"));
        var zoom = element.GetProperty("zoom").GetSingle();
        if (!float.IsFinite(zoom) || zoom <= 0 || !float.IsFinite(camera.Position.X) || !float.IsFinite(camera.Position.Y))
            throw new InvalidDataException("Camera position and zoom must be finite and zoom must be positive.");
        camera.Zoom = zoom;
        if (element.TryGetProperty("order", out var order))
            camera.Order = order.GetInt32();
        if (element.TryGetProperty("layerMask", out var mask))
            camera.LayerMask = mask.GetUInt32();
        if (element.TryGetProperty("enabled", out var enabled))
            camera.Enabled = enabled.GetBoolean();
        camera.Viewport = null;
        camera.ClearColor = null;
        if (element.TryGetProperty("viewport", out var viewport))
        {
            var view = new Viewport(viewport[0].GetInt32(), viewport[1].GetInt32(), viewport[2].GetInt32(), viewport[3].GetInt32());
            if (view.X < 0 || view.Y < 0 || view.Width <= 0 || view.Height <= 0)
                throw new InvalidDataException("Camera viewport dimensions are invalid.");
            camera.Viewport = view;
        }
        if (element.TryGetProperty("clearColor", out var color))
            camera.ClearColor = new(color[0].GetByte(), color[1].GetByte(), color[2].GetByte(), color[3].GetByte());
    }

    private static void CopyCamera(Camera source, Camera destination)
    {
        destination.Position = source.Position;
        destination.Zoom = source.Zoom;
        destination.Order = source.Order;
        destination.LayerMask = source.LayerMask;
        destination.Enabled = source.Enabled;
        destination.Viewport = source.Viewport;
        destination.ClearColor = source.ClearColor;
    }

    private static Vector2 ReadVector(JsonElement value) => new(value[0].GetSingle(), value[1].GetSingle());

    private sealed record ObjectRecord(int Id, GameObject GameObject, int? ParentId);
}
