using System.Numerics;
using Torch.AI;
using Torch.Navigation;
using Torch.Tilemaps;

namespace Torch.Tests;

public sealed class NavigationTests
{
    [Fact]
    public void AStarAvoidsExpensiveCellsAndReportsCost()
    {
        var grid = new NavigationGrid(3, 2);
        grid.SetCost(new(1, 0), 10);
        var path = Pathfinding.FindPath(grid, new(0, 0), new(2, 0), grid.Estimate);
        Assert.True(path.Found);
        Assert.Equal(4, path.Cost);
        Assert.DoesNotContain(new GridPoint(1, 0), path.Nodes);
        Assert.Equal(new GridPoint(2, 0), path.Nodes[^1]);
    }

    [Fact]
    public void GridBlocksDiagonalCornersAndLineOfSight()
    {
        var grid = new NavigationGrid(2, 2) { AllowDiagonals = true };
        grid.SetWalkable(new(1, 0), false);
        grid.SetWalkable(new(0, 1), false);
        Assert.Empty(grid.GetNeighbors(new(0, 0)));
        Assert.False(grid.HasLineOfSight(new(0, 0), new(1, 1)));
        Assert.Equal(PathStatus.NoPath, Pathfinding.FindPath(grid, new(0, 0), new(1, 1), grid.Estimate).Status);
        grid.SetWalkable(new(1, 0), true);
        grid.SetWalkable(new(0, 1), true);
        var path = Pathfinding.FindPath(grid, new(0, 0), new(1, 1), grid.Estimate);
        Assert.Equal(MathF.Sqrt(2), path.Cost, 4);
        Assert.True(grid.HasLineOfSight(new(0, 0), new(1, 1)));
    }

    [Fact]
    public void GridCoordinatesAndSearchLimitsArePredictable()
    {
        var grid = new NavigationGrid(4, 4, 10, new(-20, 5));
        Assert.Equal(new GridPoint(-1, -1), grid.WorldToCell(new(-20.1f, 4.9f)));
        Assert.Equal(new Vector2(-5, 20), grid.CellCenter(new(1, 1)));
        Assert.Equal(PathStatus.InvalidEndpoint, Pathfinding.FindPath(grid, new(-1, 0), new(2, 2)).Status);
        Assert.Equal(PathStatus.SearchLimit, Pathfinding.FindPath(grid, new(0, 0), new(3, 3), maxExpanded: 1).Status);
        Assert.Throws<OperationCanceledException>(() => Pathfinding.FindPath(grid, new(0, 0), new(3, 3), cancellation: new(true)));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.SetCost(new(0, 0), 0));
    }

    [Fact]
    public void GraphSupportsDirectedEdgesAndRemoval()
    {
        var graph = new NavigationGraph<string>();
        graph.AddNode("a"); graph.AddNode("b"); graph.AddNode("c");
        graph.Connect("a", "b", 2, false);
        graph.Connect("b", "c", 3, false);
        Assert.Equal(5, Pathfinding.FindPath(graph, "a", "c").Cost);
        Assert.Equal(PathStatus.NoPath, Pathfinding.FindPath(graph, "c", "a").Status);
        graph.RemoveNode("b");
        Assert.Equal(PathStatus.NoPath, Pathfinding.FindPath(graph, "a", "c").Status);
    }

    [Fact]
    public void IsometricGraphHonorsElevationAndSolids()
    {
        var tiles = new TileSet().Add(0, new(Color.White)).Add(1, new(Color.Black, IsSolid: true));
        using var map = new IsometricTileMap(3, 1, 64, 32, tiles);
        map.SetElevation(1, 0, 2);
        var graph = new IsometricNavigation(map, 1);
        Assert.Equal(PathStatus.NoPath, Pathfinding.FindPath(graph, new(0, 0), new(2, 0), graph.Estimate).Status);
        map.SetElevation(1, 0, 1);
        Assert.True(Pathfinding.FindPath(graph, new(0, 0), new(2, 0), graph.Estimate).Found);
        map.SetTile(1, 0, 1);
        Assert.Equal(PathStatus.NoPath, Pathfinding.FindPath(graph, new(0, 0), new(2, 0), graph.Estimate).Status);
    }

    [Fact]
    public void MeshRoutesThroughSharedPortalsAndRejectsConcavePolygons()
    {
        var mesh = new NavigationMesh([
            new Vector2[] { new(0, 0), new(10, 0), new(10, 10), new(0, 10) },
            new Vector2[] { new(10, 0), new(20, 0), new(20, 10), new(10, 10) }
        ]);
        var path = mesh.FindPath(new(2, 3), new(18, 7));
        Assert.True(path.Found);
        Assert.Equal(new Vector2(10, 5), path.Nodes[1]);
        Assert.Equal(PathStatus.InvalidEndpoint, mesh.FindPath(new(-1, 0), new(18, 7)).Status);
        Assert.Throws<ArgumentException>(() => new NavigationMesh([
            new Vector2[] { new(0, 0), new(10, 0), new(4, 4), new(10, 10), new(0, 10) }
        ]));
    }

    [Fact]
    public void SteeringLimitsAccelerationAndFollowsWaypoints()
    {
        var agent = new SteeringAgent { MaxSpeed = 10, MaxAcceleration = 4 };
        agent.Step(new(20, 0), 0.5f);
        Assert.Equal(new Vector2(2, 0), agent.Velocity);
        Assert.Equal(new Vector2(1, 0), agent.Position);
        var follower = new PathFollower { Tolerance = 1 };
        follower.SetPath([Vector2.Zero, new(10, 0)]);
        Assert.Equal(new Vector2(5, 0), follower.DesiredVelocity(Vector2.Zero, 5, 2));
        Assert.Equal(Vector2.Zero, follower.DesiredVelocity(new(10, 0), 5, 2));
        Assert.True(follower.Complete);
    }

    [Fact]
    public void StateMachineQueuesTransitionsFromEnter()
    {
        var log = new List<string>();
        var machine = new StateMachine<List<string>>(log);
        var second = new State<List<string>>(enter: list => list.Add("second enter"));
        var first = new State<List<string>>(enter: list => { list.Add("first enter"); machine.Change(second); },
            exit: list => list.Add("first exit"));
        machine.Change(first);
        Assert.Same(second, machine.Current);
        Assert.Equal(["first enter", "first exit", "second enter"], log);
        machine.Stop();
        Assert.Null(machine.Current);
    }

    [Fact]
    public void BehaviorSequenceRetainsProgressAndResetsAfterSuccess()
    {
        var calls = 0;
        var tree = new BehaviorTree<int>(new BehaviorSequence<int>(
            new BehaviorAction<int>((_, _) => { calls++; return BehaviorStatus.Success; }), new BehaviorWait<int>(0.5f)));
        Assert.Equal(BehaviorStatus.Running, tree.Tick(0, 0.2f));
        Assert.Equal(BehaviorStatus.Running, tree.Tick(0, 0.2f));
        Assert.Equal(BehaviorStatus.Success, tree.Tick(0, 0.2f));
        Assert.Equal(1, calls);
        Assert.Equal(BehaviorStatus.Running, tree.Tick(0, 0.1f));
        Assert.Equal(2, calls);
    }

    [Fact]
    public void ReactiveSelectorPreemptsRunningChild()
    {
        var context = new Decision();
        var running = new RunningNode();
        var tree = new BehaviorTree<Decision>(new ReactiveSelector<Decision>(
            new BehaviorCondition<Decision>(value => value.Alert), running));
        Assert.Equal(BehaviorStatus.Running, tree.Tick(context, 0.1f));
        context.Alert = true;
        Assert.Equal(BehaviorStatus.Success, tree.Tick(context, 0.1f));
        Assert.True(running.Resets > 0);
    }

    private sealed class Decision { public bool Alert { get; set; } }
    private sealed class RunningNode : BehaviorNode<Decision>
    {
        public int Resets { get; private set; }
        protected override BehaviorStatus OnTick(Decision context, float deltaTime) => BehaviorStatus.Running;
        public override void Reset() => Resets++;
    }
}
