using System.Numerics;
using System.Text.Json;

namespace Torch.Tests;

public sealed class SceneTests
{
    [Fact]
    public void AddAssignsObjectToSceneAndFindsNamesAndTags()
    {
        using var scene = new Scene();
        var gameObject = scene.Add(new Probe { Name = "hero" });
        gameObject.Tags.Add("player");

        Assert.Same(scene, gameObject.Scene);
        Assert.Same(gameObject, scene.Find<Probe>());
        Assert.Same(gameObject, scene.Find("hero"));
        Assert.Contains(gameObject, scene.FindWithTag("player"));
    }

    [Fact]
    public void AddingAnObjectAddsItsTransformAncestorsAndChildren()
    {
        using var scene = new Scene();
        var parent = new Probe { Name = "parent" };
        var child = new Probe { Name = "child" };
        child.Transform.SetParent(parent.Transform);

        scene.Add(child);

        Assert.Equal(2, scene.Objects.Count);
        Assert.Same(scene, parent.Scene);
        Assert.Same(scene, child.Scene);
    }

    [Fact]
    public void SceneStartStartsObjectsAddedBeforeAndAfterStartExactlyOnce()
    {
        using var scene = new Scene();
        var first = scene.Add(new Probe());
        scene.Start();
        scene.Add(new Probe());
        scene.Start();

        Assert.Equal(1, first.StartCount);
        Assert.All(scene.Objects.Cast<Probe>(), gameObject => Assert.Equal(1, gameObject.StartCount));
    }

    [Fact]
    public void RemovingObjectDetachesChildrenAndDisposesObject()
    {
        using var scene = new Scene();
        var parent = scene.Add(new Probe());
        var child = scene.Add(new Probe());
        child.Transform.LocalPosition = new(8, 4);
        child.Transform.SetParent(parent.Transform);
        scene.Start();

        Assert.True(scene.Remove(parent));

        Assert.Null(parent.Scene);
        Assert.Equal(1, parent.DisposeCount);
        Assert.Equal(1, parent.StopCount);
        Assert.Same(scene, parent.SceneAtStop);
        Assert.Same(scene, child.Scene);
        Assert.Null(child.Transform.Parent);
        Assert.Equal(new Vector2(8, 4), child.Transform.Position);
    }

    [Fact]
    public void DisposingSceneDisposesItsObjectsOnce()
    {
        var scene = new Scene();
        var gameObject = scene.Add(new Probe());

        scene.Dispose();
        scene.Dispose();

        Assert.Equal(1, gameObject.DisposeCount);
        Assert.Null(gameObject.Scene);
        Assert.Empty(scene.Objects);
    }

    [Fact]
    public void DisposedObjectCannotBeAddedToAScene()
    {
        using var scene = new Scene();
        var gameObject = new Probe();
        gameObject.Dispose();

        Assert.Throws<ObjectDisposedException>(() => scene.Add(gameObject));
    }

    [Fact]
    public void DisposingSceneObjectRemovesItFromScene()
    {
        using var scene = new Scene();
        var gameObject = scene.Add(new Probe());
        scene.Start();

        gameObject.Dispose();

        Assert.Null(gameObject.Scene);
        Assert.Empty(scene.Objects);
        Assert.Equal(1, gameObject.StopCount);
        Assert.Equal(1, gameObject.DisposeCount);
    }

    private sealed class Probe : GameObject
    {
        public int StartCount { get; private set; }
        public int StopCount { get; private set; }
        public int DisposeCount { get; private set; }
        public Scene? SceneAtStop { get; private set; }
        protected override void OnStart() => StartCount++;
        protected override void OnStop()
        {
            StopCount++;
            SceneAtStop = Scene;
        }
        protected override void OnDispose() => DisposeCount++;
    }
}

public sealed class TransformTests
{
    [Fact]
    public void ChildWorldPositionUsesParentTranslationAndRotation()
    {
        var parent = new Probe();
        parent.Transform.LocalPosition = new(10, 20);
        parent.Transform.LocalRotation = 90;
        var child = new Probe();
        child.Transform.LocalPosition = new(2, 0);
        child.Transform.SetParent(parent.Transform);

        Assert.Equal(new Vector2(10, 22), child.Transform.Position, new VectorComparer(0.001f));
    }

    [Fact]
    public void ReparentCanPreserveWorldPosition()
    {
        var parent = new Probe();
        parent.Transform.LocalPosition = new(5, 6);
        var child = new Probe();
        child.Transform.LocalPosition = new(20, 30);
        var before = child.Transform.Position;

        child.Transform.SetParent(parent.Transform, true);

        Assert.Equal(before, child.Transform.Position, new VectorComparer(0.001f));
    }

    [Fact]
    public void RejectsTransformCycles()
    {
        var parent = new Probe();
        var child = new Probe();
        child.Transform.SetParent(parent.Transform);

        Assert.Throws<InvalidOperationException>(() => parent.Transform.SetParent(child.Transform));
    }

    private sealed class Probe : GameObject;

    private sealed class VectorComparer(float tolerance) : IEqualityComparer<Vector2>
    {
        public bool Equals(Vector2 left, Vector2 right) => Vector2.Distance(left, right) <= tolerance;
        public int GetHashCode(Vector2 value) => value.GetHashCode();
    }
}

public sealed class PersistenceTests
{
    [Fact]
    public void SceneRoundTripPreservesHierarchyObjectsAndCamera()
    {
        var registry = new ObjectRegistry();
        registry.Register("probe", () => new Probe());
        using var source = new Scene();
        var parent = source.Add(new Probe { Name = "root", Value = 42 });
        parent.Tags.Add("solid");
        var child = source.Add(new Probe { Name = "child" });
        child.Transform.LocalPosition = new(3, 5);
        child.Transform.SetParent(parent.Transform);
        source.Camera.Position = new(11, 12);
        source.Camera.Zoom = 1.75f;
        using var stream = new MemoryStream();

        SceneSerializer.Save(source, registry, stream);
        stream.Position = 0;
        using var loaded = SceneSerializer.Load(stream, registry);

        var loadedParent = loaded.Find("root")!;
        var loadedChild = loaded.Find("child")!;
        Assert.Same(loadedParent.Transform, loadedChild.Transform.Parent);
        Assert.Contains("solid", loadedParent.Tags);
        Assert.Equal(42, ((Probe)loadedParent).Value);
        Assert.Equal(new Vector2(11, 12), loaded.Camera.Position);
        Assert.Equal(1.75f, loaded.Camera.Zoom);
    }

    [Fact]
    public void LoadIntoStartedSceneStartsLoadedObjects()
    {
        var registry = new ObjectRegistry();
        registry.Register("probe", () => new Probe());
        using var source = new Scene();
        source.Add(new Probe { Name = "incoming" });
        using var stream = new MemoryStream();
        SceneSerializer.Save(source, registry, stream);
        stream.Position = 0;
        using var target = new Scene();
        target.Start();

        SceneSerializer.LoadInto(target, stream, registry);

        Assert.Equal(1, ((Probe)target.Find("incoming")!).StartCount);
    }

    [Fact]
    public void PrefabRoundTripCreatesConfiguredInstances()
    {
        var registry = new ObjectRegistry();
        registry.Register("probe", () => new Probe());
        var prefab = new Prefab(registry, "probe")
        {
            Name = "gem",
            Position = new(20, 30),
            Rotation = 15
        };
        prefab.State = JsonSerializer.SerializeToElement(new { Value = 7 });
        prefab.Tags.Add("collectible");
        using var stream = new MemoryStream();
        prefab.Save(stream);
        stream.Position = 0;
        var loaded = Prefab.Load(stream, registry);
        using var scene = new Scene();

        var instance = loaded.Instantiate(scene);

        Assert.Equal("gem", instance.Name);
        Assert.Equal(new Vector2(20, 30), instance.Transform.LocalPosition);
        Assert.Equal(15, instance.Transform.LocalRotation);
        Assert.Equal(7, ((Probe)instance).Value);
        Assert.Contains("collectible", instance.Tags);
    }

    private sealed class Probe : GameObject, ISceneSerializable
    {
        public int Value { get; set; }
        public int StartCount { get; private set; }
        protected override void OnStart() => StartCount++;
        public JsonElement SaveState() => JsonSerializer.SerializeToElement(new { Value });
        public void LoadState(JsonElement state) => Value = state.GetProperty("Value").GetInt32();
    }
}

public sealed class SchedulerTests
{
    [Fact]
    public void ScheduleRunsAfterDelayAndOnlyOnceByDefault()
    {
        var scheduler = new Scheduler();
        var calls = 0;
        scheduler.Schedule(0.5f, () => calls++);

        scheduler.Advance(0.25f);
        Assert.Equal(0, calls);
        scheduler.Advance(0.25f);
        scheduler.Advance(0.5f);

        Assert.Equal(1, calls);
    }

    [Fact]
    public void RepeatingTimerCanBeCancelled()
    {
        var scheduler = new Scheduler();
        var calls = 0;
        var timer = scheduler.Schedule(0.25f, () => calls++, repeat: true);
        scheduler.Advance(0.25f);
        Assert.True(timer.Cancel());
        scheduler.Advance(1);

        Assert.Equal(1, calls);
        Assert.False(timer.Cancel());
    }
}

public sealed class InputMapTests
{
    [Fact]
    public void SupportsMultipleBindingsAndRebinding()
    {
        var map = new InputMap();
        map.Bind("jump", Key.Space);
        map.Bind("jump", Key.W);
        Assert.Equal(new HashSet<Key> { Key.Space, Key.W }, map.GetBindings("jump"));

        Assert.True(map.Unbind("jump", Key.W));
        Assert.Equal(new HashSet<Key> { Key.Space }, map.GetBindings("jump"));
    }
}

public sealed class LoggerTests
{
    [Fact]
    public void SendsStructuredEntriesToListeners()
    {
        var logger = new Logger();
        LogEntry? actual = null;
        logger.MessageWritten += entry => actual = entry;

        logger.Warning("Missing asset");

        Assert.Equal(LogLevel.Warning, actual?.Level);
        Assert.Equal("Missing asset", actual?.Message);
    }
}

public sealed class EngineConfigTests
{
    [Fact]
    public void RejectsNonPositiveWindowDimensions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Engine(new GameConfig { Width = 0 }));
    }

    [Fact]
    public void RejectsInvalidFixedStep()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Engine(new GameConfig { FixedStep = 0 }));
    }

    [Fact]
    public void RejectsInvalidCameraZoom()
    {
        var camera = new Camera();
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.Zoom = 0);
    }
}

public sealed class AssetCacheTests
{
    [Fact]
    public void MissingTextureReportsResolvedPath()
    {
        using var cache = new AssetCache(Path.GetTempPath());

        Assert.Throws<FileNotFoundException>(() => cache.LoadTexture("torch-missing-texture.png"));
    }
}
