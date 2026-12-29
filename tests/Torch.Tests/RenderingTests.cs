using System.Numerics;

namespace Torch.Tests;

public sealed class RenderingTests
{
    [Fact]
    public void IntegerPresentationCentersViewAndMapsPointer()
    {
        var area = PresentationArea.Fit(320, 180, 1000, 600, true);
        Assert.Equal(3, area.Scale);
        Assert.Equal(new Vector2(20, 30), new Vector2(area.X, area.Y));
        Assert.Equal(new Vector2(100, 50), area.ToView(new(320, 180)));
        Assert.False(area.Contains(new(0, 0)));
        Assert.True(area.Contains(new(20, 30)));
    }

    [Fact]
    public void IntegerPresentationCropsWhenWindowIsSmallerThanView()
    {
        var area = PresentationArea.Fit(320, 180, 200, 100, true);
        Assert.Equal(1, area.Scale);
        Assert.Equal(-60, area.X);
        Assert.Equal(-40, area.Y);
    }

    [Fact]
    public void FractionalPresentationFitsWindowWhenEnabled()
    {
        var area = PresentationArea.Fit(320, 180, 160, 90, false);
        Assert.Equal(0.5f, area.Scale);
        Assert.Equal(160, area.Width);
        Assert.Throws<ArgumentOutOfRangeException>(() => PresentationArea.Fit(0, 180, 160, 90, true));
    }

    [Fact]
    public void CameraConvertsCoordinatesWithViewportZoomAndSnap()
    {
        var camera = new Camera { Position = new(3.2f, -4.1f), Zoom = 2 };
        var viewport = new Viewport(20, 10, 100, 80);
        var point = new Vector2(12, 8);
        var screen = camera.WorldToScreen(point, viewport, true);
        Assert.Equal(point, camera.ScreenToWorld(screen, viewport, true));
        Assert.Equal(new Vector2(72, 52), camera.WorldToScreen(new(4, -3), viewport, true));
    }

    [Fact]
    public void SceneManagesAdditionalCamerasAndValidatesLayers()
    {
        using var scene = new Scene();
        var camera = scene.AddCamera(new());
        Assert.Equal(2, scene.Cameras.Count);
        Assert.Throws<InvalidOperationException>(() => scene.AddCamera(camera));
        Assert.False(scene.RemoveCamera(scene.Camera));
        Assert.True(scene.RemoveCamera(camera));
        var item = scene.Add(new Probe());
        Assert.Throws<ArgumentOutOfRangeException>(() => item.RenderLayer = 32);
    }

    [Fact]
    public void ScenePersistsCameraViewsAndRenderOrder()
    {
        var registry = new ObjectRegistry();
        registry.Register("probe", () => new Probe());
        using var source = new Scene();
        source.Camera.ClearColor = new(12, 24, 36);
        source.AddCamera(new() { Viewport = new(10, 20, 100, 80), Order = 2, LayerMask = 3, Zoom = 0.5f });
        source.Add(new Probe { RenderLayer = 4, DrawOrder = -3 });
        using var stream = new MemoryStream();
        SceneSerializer.Save(source, registry, stream);
        stream.Position = 0;
        using var loaded = SceneSerializer.Load(stream, registry);
        Assert.Equal(source.Camera.ClearColor, loaded.Camera.ClearColor);
        Assert.Equal(2, loaded.Cameras.Count);
        Assert.Equal(source.Cameras[1].Viewport, loaded.Cameras[1].Viewport);
        Assert.Equal(3u, loaded.Cameras[1].LayerMask);
        Assert.Equal(-3, loaded.Objects[0].DrawOrder);
        Assert.Equal(4, loaded.Objects[0].RenderLayer);
    }

    [Fact]
    public void ParticlesRespectCapacityAndLifetime()
    {
        using var emitter = new ParticleEmitter(new() { Capacity = 3, Rate = 0, Lifetime = 0.5f }) { Emitting = false };
        emitter.Emit(8);
        Assert.Equal(3, emitter.LiveCount);
        emitter.Update(0.5f);
        Assert.Equal(0, emitter.LiveCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ParticleEmitter(new() { Lifetime = 0 }));
    }

    [Fact]
    public void LightsAndShadowCastersValidateGeometry()
    {
        using var light = new Light2D();
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Radius = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Intensity = 2);
        Assert.Throws<ArgumentException>(() => new ShadowCaster([Vector2.Zero, Vector2.One]));
    }

    private sealed class Probe : GameObject;
}
