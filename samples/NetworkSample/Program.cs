using System.Net;
using System.Net.Sockets;
using System.Numerics;
using Torch;
using Torch.Networking;
using Torch.UI;

var role = args.Length > 0 ? args[0].ToLowerInvariant() : "server";
if (role is not ("server" or "client"))
{
    Console.Error.WriteLine("Usage: NetworkSample [server|client] [port] [IPv4 address]");
    return;
}
var port = args.Length > 1 ? int.Parse(args[1]) : 7777;
var address = args.Length > 2 ? IPAddress.Parse(args[2]) : IPAddress.Loopback;
using var session = new NetworkSession(new SocketTransport(new NetworkOptions { MaxConnections = 8 }),
    new MessageRegistry().Register<Welcome>(1).Register<MoveInput>(2).Register<WorldSnapshot>(3));
try
{
    var endpoint = new IPEndPoint(address, port);
    if (role == "server") session.StartServerAsync(endpoint).GetAwaiter().GetResult();
    else session.ConnectAsync(endpoint).GetAwaiter().GetResult();
}
catch (Exception error) when (error is SocketException or IOException or OperationCanceledException or ArgumentException)
{
    Console.Error.WriteLine($"Unable to start networking: {error.Message}");
    return;
}

new Engine(new GameConfig { Title = $"Torch - Network Arena ({role})", Width = 960, Height = 540, View = new(480, 270) })
    .Run(new ArenaGame(session));

sealed record Welcome(int PeerId);
sealed record MoveInput(uint Sequence, float X, float Y);
sealed record PlayerState(int Id, float X, float Y);
sealed record WorldSnapshot(long Tick, PlayerState[] Players);

sealed class ArenaGame(NetworkSession session) : Game
{
    protected override void OnStart()
    {
        Scene.Camera.Position = new(240, 135);
        var arena = Scene.Add(new Arena(session));
        var status = Scene.UI.Root.Add(new UiLabel { Position = new(8, 5), Width = 460, Height = 20, FontSize = 14 });
        status.Bind(() => arena.Status, value => status.Text = value);
        Scene.UI.Root.Add(new UiLabel { Position = new(8, 248), Width = 460, Height = 18, FontSize = 14,
            Text = "WASD / arrows to move  |  Server is authoritative" });
    }
}

sealed class Arena : GameObject
{
    private readonly NetworkSession session;
    private readonly Dictionary<int, Vector2> positions = new();
    private readonly Dictionary<int, Vector2> inputs = new();
    private readonly Dictionary<int, uint> sequences = new();
    private readonly Dictionary<int, SnapshotBuffer<Vector2>> buffers = new();
    private uint sequence;
    private long tick;
    private long latestSnapshot = -1;
    private double renderTick;
    private bool connected = true;
    private bool welcomed;

    public Arena(NetworkSession session)
    {
        this.session = session;
        if (session.IsServer) positions[0] = new(240, 135);
        session.PeerJoined += id =>
        {
            if (!session.IsServer) return;
            positions[id] = new(80 + (id * 53 % 320), 45 + (id * 31 % 175));
            session.Send(id, new Welcome(id));
        };
        session.PeerLeft += (id, _) =>
        {
            positions.Remove(id);
            inputs.Remove(id);
            sequences.Remove(id);
            if (!session.IsServer) { connected = false; buffers.Clear(); }
        };
        session.On<MoveInput>((id, input, _) =>
        {
            if (!session.IsServer || !float.IsFinite(input.X) || !float.IsFinite(input.Y)) return;
            if (sequences.TryGetValue(id, out var previous) && !NetworkSequence.IsNewer(input.Sequence, previous)) return;
            sequences[id] = input.Sequence;
            inputs[id] = Limit(new(input.X, input.Y));
        });
        session.On<Welcome>((_, welcome, _) => welcomed = welcome.PeerId == session.LocalPeerId);
        session.On<WorldSnapshot>((_, snapshot, _) =>
        {
            if (session.IsServer || snapshot.Tick <= latestSnapshot || snapshot.Players is null) return;
            latestSnapshot = snapshot.Tick;
            if (renderTick < 0 || Math.Abs(renderTick - latestSnapshot) > 30 || renderTick == 0)
                renderTick = latestSnapshot;
            var present = new HashSet<int>();
            foreach (var player in snapshot.Players)
            {
                if (player is null || !float.IsFinite(player.X) || !float.IsFinite(player.Y)) continue;
                present.Add(player.Id);
                if (!buffers.TryGetValue(player.Id, out var buffer))
                    buffers[player.Id] = buffer = new(Vector2.Lerp);
                buffer.Add(snapshot.Tick, new(player.X, player.Y));
            }
            foreach (var id in buffers.Keys.Where(id => !present.Contains(id)).ToArray()) buffers.Remove(id);
        });
    }

    public string Status => session.IsServer ? $"Server  |  Players: {positions.Count}" :
        connected ? $"Client {session.LocalPeerId}  |  Players: {buffers.Count}" : "Disconnected";

    protected override void OnFixedUpdate(float deltaTime)
    {
        session.Pump();
        var direction = new Vector2((Input.IsDown(Key.D) || Input.IsDown(Key.Right) ? 1 : 0) -
            (Input.IsDown(Key.A) || Input.IsDown(Key.Left) ? 1 : 0),
            (Input.IsDown(Key.S) || Input.IsDown(Key.Down) ? 1 : 0) -
            (Input.IsDown(Key.W) || Input.IsDown(Key.Up) ? 1 : 0));
        direction = Limit(direction);
        if (session.IsServer)
        {
            tick++;
            foreach (var id in positions.Keys.ToArray())
            {
                var move = id == 0 ? direction : inputs.GetValueOrDefault(id);
                positions[id] = Vector2.Clamp(positions[id] + move * (100 * deltaTime), new(12, 24), new(468, 240));
            }
            if (tick % 3 == 0)
                session.Broadcast(new WorldSnapshot(tick, positions.Select(p => new PlayerState(p.Key, p.Value.X, p.Value.Y)).ToArray()), Delivery.Unreliable);
        }
        else if (connected && welcomed)
        {
            session.Send(0, new MoveInput(++sequence, direction.X, direction.Y), Delivery.Unreliable);
            if (latestSnapshot >= 0) renderTick = Math.Min(renderTick + 1, latestSnapshot + 2);
        }
    }

    protected override void OnDraw()
    {
        Draw2D.Rectangle(Vector2.Zero, new(480, 270), new(25, 35, 45));
        for (var x = 0; x < 480; x += 24) Draw2D.Line(new(x, 0), new(x, 270), 1, new(39, 51, 62));
        for (var y = 0; y < 270; y += 24) Draw2D.Line(new(0, y), new(480, y), 1, new(39, 51, 62));
        if (session.IsServer)
            foreach (var (id, position) in positions) DrawPlayer(id, position, id == 0);
        else
            foreach (var (id, buffer) in buffers)
                if (buffer.TrySample(renderTick - 6, out var position)) DrawPlayer(id, position, id == session.LocalPeerId);
    }

    private static void DrawPlayer(int id, Vector2 position, bool local)
    {
        Draw2D.Circle(position, 9, local ? Color.Gold : new Color(90, 190, 245));
        Draw2D.Circle(position, 3, new Color((byte)(25 + (uint)id % 100), 35, 45));
    }

    private static Vector2 Limit(Vector2 v) => v.LengthSquared() > 1 ? Vector2.Normalize(v) : v;
}
