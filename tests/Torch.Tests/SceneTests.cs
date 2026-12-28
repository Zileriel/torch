namespace Torch.Tests;

public sealed class SceneTests
{
    [Fact]
    public void AddAssignsObjectToScene()
    {
        using var scene = new Scene();
        var gameObject = scene.Add(new Probe());

        Assert.Same(scene, gameObject.Scene);
        Assert.Contains(gameObject, scene.Objects);
    }

    [Fact]
    public void ObjectCannotBelongToTwoScenes()
    {
        using var first = new Scene();
        using var second = new Scene();
        var gameObject = first.Add(new Probe());

        Assert.Throws<InvalidOperationException>(() => second.Add(gameObject));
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

    private sealed class Probe : GameObject
    {
        public int DisposeCount { get; private set; }
        protected override void OnDispose() => DisposeCount++;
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
}
