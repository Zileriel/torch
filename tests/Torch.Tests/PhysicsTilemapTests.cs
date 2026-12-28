using System.Numerics;
using Torch;
using Torch.Physics;
using Torch.Tilemaps;

namespace Torch.Tests;

public sealed class PhysicsTilemapTests
{
    [Fact]
    public void DynamicBodyCollidesAndCanBeQueried()
    {
        using var scene = new Scene();
        var ground = scene.Add(new TestObject());
        var groundBody = scene.Physics.CreateBody(ground, PhysicsBodyType.Static);
        groundBody.AddBox(new(100, 10));
        var actor = scene.Add(new TestObject());
        actor.Transform.Position = new(0, -18);
        var actorBody = scene.Physics.CreateBody(actor);
        actorBody.AddCircle(5);
        actorBody.LinearVelocity = new(0, 40);
        scene.Start();

        for (var i = 0; i < 30; i++)
            scene.FixedUpdate(1f / 60);

        Assert.True(actorBody.Position.Y < 0);
        Assert.Contains(scene.Physics.QueryAabb(new(-20, -20), new(20, 20)), hit => hit.Body == groundBody);
        Assert.NotNull(scene.Physics.Raycast(new(0, -30), new(0, 30)));
        Assert.NotNull(scene.Physics.OverlapPoint(new(0, -4)));
    }

    [Fact]
    public void TileMapRoundTripsAndBuildsStaticCollision()
    {
        var tiles = new TileSet().Add(0, new(Color.White)).Add(1, new(Color.Red, IsSolid: true));
        var map = new TileMap(4, 3, 16, tiles);
        map.SetTile(1, 1, 1);
        map.SetTile(2, 1, 1);
        using var data = new MemoryStream();
        map.Save(data);
        data.Position = 0;
        var loaded = TileMap.Load(data, tiles);
        Assert.Equal(1, loaded.GetTile(1, 1));
        Assert.Equal(1, loaded.GetTile(2, 1));

        using var scene = new Scene();
        scene.Add(loaded);
        scene.Start();
        var body = Assert.Single(scene.Physics.Bodies);
        Assert.Equal(PhysicsBodyType.Static, body.Type);
        Assert.Single(scene.Physics.QueryAabb(new(16, 16), new(48, 32)));
    }

    [Fact]
    public void CollisionStartedReportsOtherCollider()
    {
        using var scene = new Scene();
        var first = scene.Add(new TestObject());
        var firstBody = scene.Physics.CreateBody(first);
        firstBody.AddCircle(8);
        var second = scene.Add(new TestObject());
        second.Transform.Position = new(10, 0);
        var secondBody = scene.Physics.CreateBody(second, PhysicsBodyType.Static);
        secondBody.AddCircle(8);
        var other = default(GameObject);
        firstBody.CollisionStarted += contact =>
        {
            other = contact.OtherBody.Owner;
            contact.OtherBody.Enabled = false;
        };
        scene.Start();
        scene.FixedUpdate(1f / 60);
        Assert.Same(second, other);
        Assert.False(secondBody.Enabled);
    }

    private sealed class TestObject : GameObject;
}
