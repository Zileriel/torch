using System.Numerics;
using Torch;
using Torch.AI;
using Torch.Navigation;
using Torch.UI;

new Engine(new GameConfig { Title = "Torch - Navigation Lab", Width = 960, Height = 576, View = new(480, 288) })
    .Run(new NavigationGame());

sealed class NavigationGame : Game
{
    protected override void OnStart()
    {
        var grid = new NavigationGrid(20, 12, 24);
        for (var y = 0; y < grid.Height; y++)
        for (var x = 0; x < grid.Width; x++)
        {
            var wall = x == 0 || y == 0 || x == grid.Width - 1 || y == grid.Height - 1
                || x == 7 && y is >= 1 and <= 7 && y != 4
                || x == 13 && y is >= 4 and <= 10 && y != 8
                || y == 6 && x is >= 9 and <= 11;
            grid.SetWalkable(new(x, y), !wall);
        }
        Scene.Camera.Position = new(240, 144);
        Scene.Add(new MapView(grid) { DrawOrder = -100 });
        var debug = Scene.Add(new NavigationDebug(grid) { DrawOrder = -50 });
        var player = Scene.Add(new Player(grid));
        var guard = Scene.Add(new Guard(grid, player, debug));
        var status = Scene.UI.Root.Add(new UiLabel { Position = new(8, 5), Width = 360, Height = 18, FontSize = 14 });
        status.Bind(() => $"Guard: {guard.Mode}  |  Expanded: {guard.Expanded}", value => status.Text = value);
        Scene.UI.Root.Add(new UiLabel { Position = new(8, 268), Width = 460, Height = 18, FontSize = 14,
            Text = "WASD move  |  Tab navigation overlay" });
        Scene.Add(new Controls(() => debug.Enabled = !debug.Enabled));
    }

    private sealed class MapView(NavigationGrid grid) : GameObject
    {
        protected override void OnDraw()
        {
            for (var y = 0; y < grid.Height; y++)
            for (var x = 0; x < grid.Width; x++)
            {
                var position = grid.Origin + new Vector2(x, y) * grid.CellSize;
                Draw2D.Rectangle(position, new(grid.CellSize - 1), grid.Contains(new(x, y))
                    ? new(49, 76, 80) : new(104, 119, 136));
            }
        }
    }

    private sealed class Player(NavigationGrid grid) : GameObject
    {
        public Vector2 Velocity { get; private set; }
        protected override void OnStart() => Transform.Position = grid.CellCenter(new(2, 2));

        protected override void OnFixedUpdate(float deltaTime)
        {
            var direction = new Vector2((Input.IsDown(Key.D) || Input.IsDown(Key.Right) ? 1 : 0) - (Input.IsDown(Key.A) || Input.IsDown(Key.Left) ? 1 : 0),
                (Input.IsDown(Key.S) || Input.IsDown(Key.Down) ? 1 : 0) - (Input.IsDown(Key.W) || Input.IsDown(Key.Up) ? 1 : 0));
            Velocity = direction.LengthSquared() > 0 ? Vector2.Normalize(direction) * 110 : Vector2.Zero;
            var position = Move(grid, Transform.Position, Velocity * deltaTime, 6);
            Transform.Position = position;
        }

        protected override void OnDraw() => Draw2D.Circle(Transform.Position, 6, new(105, 205, 255));
    }

    private sealed class Guard : GameObject
    {
        private readonly NavigationGrid grid;
        private readonly Player player;
        private readonly NavigationDebug debug;
        private readonly SteeringAgent agent = new() { MaxSpeed = 85, MaxAcceleration = 1000 };
        private readonly PathFollower follower = new() { Tolerance = 3, SlowAtWaypoints = true };
        private readonly StateMachine<Guard> machine;
        private readonly BehaviorTree<Guard> decisions;
        private readonly IState<Guard> patrol;
        private readonly IState<Guard> chase;
        private readonly GridPoint[] patrolPoints = [new(17, 2), new(17, 9), new(3, 9), new(3, 2)];
        private int patrolIndex;
        private GridPoint? plannedGoal;
        private float replan;

        public Guard(NavigationGrid grid, Player player, NavigationDebug debug)
        {
            this.grid = grid;
            this.player = player;
            this.debug = debug;
            machine = new(this);
            patrol = new State<Guard>((guard, dt) => guard.Follow(guard.patrolPoints[guard.patrolIndex], dt));
            chase = new State<Guard>((guard, dt) => guard.Follow(guard.grid.WorldToCell(guard.player.Transform.Position), dt));
            machine.Changed += (_, _) => { plannedGoal = null; replan = 0; };
            decisions = new(new BehaviorSelector<Guard>(
                new BehaviorSequence<Guard>(new BehaviorCondition<Guard>(guard => guard.CanSeePlayer()),
                    new BehaviorAction<Guard>((guard, _) => { guard.machine.Change(guard.chase); return BehaviorStatus.Success; })),
                new BehaviorAction<Guard>((guard, _) => { guard.machine.Change(guard.patrol); return BehaviorStatus.Success; })));
        }

        public string Mode => machine.Current == chase ? "Chase" : "Patrol";
        public int Expanded { get; private set; }

        protected override void OnStart()
        {
            agent.Position = grid.CellCenter(new(16, 9));
            Transform.Position = agent.Position;
            machine.Change(patrol);
        }

        protected override void OnFixedUpdate(float deltaTime)
        {
            decisions.Tick(this, deltaTime);
            machine.Update(deltaTime);
            Transform.Position = agent.Position;
        }

        protected override void OnDraw()
        {
            Draw2D.Circle(Transform.Position, 7, machine.Current == chase ? Color.Red : Color.Gold);
            if (agent.Velocity.LengthSquared() > 1)
                Draw2D.Line(Transform.Position, Transform.Position + Vector2.Normalize(agent.Velocity) * 11, 2, Color.White);
        }

        private bool CanSeePlayer() => Vector2.Distance(agent.Position, player.Transform.Position) < 190 &&
            grid.HasLineOfSight(grid.WorldToCell(agent.Position), grid.WorldToCell(player.Transform.Position));

        private void Follow(GridPoint goal, float deltaTime)
        {
            if (machine.Current == patrol && follower.Complete && plannedGoal == goal)
            {
                patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                goal = patrolPoints[patrolIndex];
            }
            replan -= deltaTime;
            if (plannedGoal != goal || replan <= 0)
            {
                var path = Pathfinding.FindPath(grid, grid.WorldToCell(agent.Position), goal, grid.Estimate);
                Expanded = path.Expanded;
                debug.Path = path.Nodes;
                follower.SetPath(path.Nodes.Skip(1).Select(grid.CellCenter));
                plannedGoal = goal;
                replan = 0.8f;
            }
            var desired = follower.DesiredVelocity(agent.Position, agent.MaxSpeed, 14);
            var previous = agent.Position;
            agent.Step(desired, deltaTime);
            var next = Move(grid, previous, agent.Position - previous, 6);
            if (next.X != agent.Position.X) agent.Velocity = new(0, agent.Velocity.Y);
            if (next.Y != agent.Position.Y) agent.Velocity = new(agent.Velocity.X, 0);
            agent.Position = next;
        }
    }

    private static Vector2 Move(NavigationGrid grid, Vector2 position, Vector2 delta, float radius)
    {
        bool Fits(Vector2 point) => new[] { new Vector2(-radius, -radius), new(radius, -radius), new(-radius, radius), new(radius, radius) }
            .All(offset => grid.Contains(grid.WorldToCell(point + offset)));
        var x = position + new Vector2(delta.X, 0);
        if (Fits(x)) position = x;
        var y = position + new Vector2(0, delta.Y);
        if (Fits(y)) position = y;
        return position;
    }

    private sealed class Controls(Action toggle) : GameObject
    {
        protected override void OnUpdate(float deltaTime)
        {
            if (Input.WasPressed(Key.Tab))
                toggle();
        }
    }
}
