# AI and navigation

## Grid paths

`NavigationGrid` stores walkability and traversal costs in square cells. Costs are at least one. Cardinal movement is the default. Set `AllowDiagonals` to permit diagonals when both adjacent cells are open.

```csharp
using Torch.Navigation;

var grid = new NavigationGrid(20, 12, 24);
grid.SetWalkable(new(7, 4), false);
var start = grid.WorldToCell(actorPosition);
var goal = grid.WorldToCell(targetPosition);
var path = Pathfinding.FindPath(grid, start, goal, grid.Estimate);
if (path.Found)
    follower.SetPath(path.Nodes.Select(grid.CellCenter));
```

`FindPath` returns the status, nodes, total cost, and number of expanded nodes. It accepts a search limit and cancellation token. Cancellation throws `OperationCanceledException`. A missing heuristic uses Dijkstra's algorithm. For optimal A* paths, use a heuristic that never overestimates the remaining cost.

`NavigationGrid.FromTileMap` copies walkability from tile IDs and the map's current position. Rebuild or update the grid after changes. `IsometricNavigation` reads the live isometric map and respects its solid tiles and maximum elevation step. Its `ToWorld` method converts grid points to projected positions.

## Graphs and meshes

`NavigationGraph<T>` supports explicit nodes and directed or bidirectional edges. Implement `INavigationGraph<T>` to supply a custom graph. Edges must have positive finite costs.

`NavigationMesh` accepts convex polygons with vertices ordered around each boundary. Adjacent polygons must share an entire edge with identical coordinates. Its paths pass through shared edge midpoints. Provide clearance for the agent when authoring polygons. Mesh generation and dynamic obstacle carving are outside this API.

## Steering

`Steering` computes desired velocities for seeking, fleeing, arriving, pursuit, and separation. `SteeringAgent` limits speed and acceleration when stepping. `PathFollower` advances through world-space waypoints and can slow at each waypoint.

```csharp
var desired = follower.DesiredVelocity(agent.Position, agent.MaxSpeed, 14);
agent.Step(desired, deltaTime);
Transform.Position = agent.Position;
```

The agent does not resolve collisions. Use physics or game-specific movement checks before applying the position. Replan when obstacles or targets change.

## Decisions

`StateMachine<T>` calls state enter, update, and exit hooks. `State<T>` accepts delegates for small states. Transitions requested during enter or exit are queued, with a cycle limit. Call `Stop` to exit the current state.

`BehaviorTree<T>` ticks a root node. Sequences and selectors remember running children. `ReactiveSelector` checks priorities again each tick and resets a preempted child. Actions, conditions, waits, inversion, and repetition are available. Call `Reset` when abandoning a tree. `Blackboard` stores typed values by name for shared decisions.

## Debugging

Add `NavigationDebug` to a scene and assign its `Path` to draw a grid and route. `NavigationDebug.DrawPath` draws arbitrary world-space routes from a draw callback.

Run `dotnet run --project samples/AiSample` for a guard that patrols and chases a player using a behavior tree, state machine, A*, and steering. Move with WASD or arrows. Tab toggles the navigation overlay.
