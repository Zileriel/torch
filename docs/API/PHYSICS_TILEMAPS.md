# Physics and tilemaps

## Physics

Each `Scene` owns a `PhysicsWorld` at `Scene.Physics`. It steps after all game objects run `OnFixedUpdate`, using the same fixed delta as the engine. Dynamic body positions and rotations are copied back to their owner transforms after the step. Static and kinematic body transforms are read before the step.

Create bodies after their owner has joined the scene, usually in `GameObject.OnStart`:

```csharp
using System.Numerics;
using Torch.Physics;

var body = Scene!.Physics.CreateBody(this, PhysicsBodyType.Dynamic);
body.AddCircle(12);
body.LinearVelocity = new Vector2(80, 0);

var wall = Scene.Physics.CreateBody(wallObject, PhysicsBodyType.Static);
wall.AddBox(new Vector2(200, 16));
```

Bodies support `Static`, `Kinematic`, and `Dynamic` types. Colliders currently support boxes and circles. `PhysicsCollider` exposes sensor, friction, restitution, collision group, and an application-owned tag. Contact start/end notifications are dispatched after the backend step, so handlers can change body state or scene membership safely:

```csharp
body.CollisionStarted += contact =>
{
    if (contact.OtherCollider.Tag == "pickup")
        contact.OtherBody.Enabled = false;
};
```

`PhysicsWorld.QueryAabb(minimum, maximum)` returns overlapping fixture hits. `Raycast(start, end)` returns the first hit with point, normal, and normalized fraction. `OverlapPoint(point)` returns a fixture containing the point, if any. Bodies are removed automatically when their owner is removed from the scene.

## Tilemaps

`TileSet` maps integer IDs to `TileDefinition` values with a Torch `Color`, an `IsSolid` flag, and optional `SideDepth` for visible tile thickness. `TileMap` stores a rectangular grid and renders it in the world pass. It can save/load version 1 JSON through a stream:

```csharp
var tiles = new TileSet()
    .Add(0, new TileDefinition(new Color(56, 83, 72)))
    .Add(1, new TileDefinition(new Color(101, 111, 132), IsSolid: true));

using var stream = File.OpenRead("Assets/level.json");
var map = TileMap.Load(stream, tiles);
Scene.Add(map);
```

When started in a scene, the map creates one static body and combines adjacent solid cells in each row into box fixtures. The tilemap transform's position sets the map origin. Rotation, scale, texture atlases, and vertical collider merging are not implemented yet.

## Isometric projection and picking

`IsometricProjection.TileToWorld` and `WorldToTile` convert between grid and world coordinates for configurable diamond dimensions and elevation. `IsometricTileMap` stores elevation independently for each cell, sorts cells by projected depth for painter rendering, and supports `PickTile(worldPosition)` for pointer hit testing. Tile `SideDepth` controls base-layer extrusion; elevation adds to that depth. Solid cells create convex diamond fixtures through `PhysicsBody.AddPolygon`. `IsWalkable` and `GetNavigableNeighbors` expose cardinal grid neighbors while respecting solid cells and a maximum elevation step, ready for a pathfinding service.

```csharp
var map = new IsometricTileMap(12, 8, 64, 32, tiles, elevationStep: 12);
map.SetTile(5, 3, 1);
map.SetElevation(5, 3, 2);
Scene.Add(map);

if (map.PickTile(worldMousePosition) is { } cell)
    Console.WriteLine($"Tile {cell.X}, {cell.Y}");
```

See `samples/IsometricSample/Program.cs` for a moving physics body, an elevated map, and mouse picking.
