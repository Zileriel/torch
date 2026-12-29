using System.Net;

namespace Torch.Networking;

/// <summary>Dispatches transport events on the calling thread when Pump is invoked.</summary>
public sealed class NetworkSession : IDisposable
{
    private readonly INetworkTransport transport;
    private readonly MessageRegistry registry;
    private readonly HashSet<int> peers = new();
    private readonly Dictionary<Type, Action<int, object, Delivery>> handlers = new();

    public NetworkSession(INetworkTransport transport, MessageRegistry registry)
    {
        this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
        this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    public bool IsServer => transport.IsServer;
    public int LocalPeerId => transport.LocalPeerId;
    public IPEndPoint? LocalEndPoint => transport.LocalEndPoint;
    public IReadOnlyCollection<int> Peers => peers.ToArray();
    public event Action<int>? PeerJoined;
    public event Action<int, string?>? PeerLeft;
    public event Action<int, string>? ProtocolError;
    public event Action<string>? TransportError;

    public Task StartServerAsync(IPEndPoint endpoint, CancellationToken cancellation = default) =>
        transport.StartServerAsync(endpoint, cancellation);
    public Task ConnectAsync(IPEndPoint endpoint, CancellationToken cancellation = default) =>
        transport.ConnectAsync(endpoint, cancellation);

    public void On<T>(Action<int, T, Delivery> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (handlers.ContainsKey(typeof(T))) throw new InvalidOperationException("A handler is already registered for this type.");
        handlers.Add(typeof(T), (peer, message, delivery) => handler(peer, (T)message, delivery));
    }

    public bool Send<T>(int peer, T message, Delivery delivery = Delivery.Reliable) =>
        peers.Contains(peer) && transport.Send(peer, registry.Encode(message), delivery);

    public int Broadcast<T>(T message, Delivery delivery = Delivery.Reliable)
    {
        var bytes = registry.Encode(message);
        var count = 0;
        foreach (var peer in peers)
            if (transport.Send(peer, bytes, delivery)) count++;
        return count;
    }

    public int Pump(int maxEvents = 256)
    {
        if (maxEvents <= 0) throw new ArgumentOutOfRangeException(nameof(maxEvents));
        var count = 0;
        while (count < maxEvents && transport.TryReceive(out var e))
        {
            count++;
            switch (e.Kind)
            {
                case NetworkEventKind.Connected:
                    if (peers.Add(e.PeerId)) PeerJoined?.Invoke(e.PeerId);
                    break;
                case NetworkEventKind.Disconnected:
                    if (peers.Remove(e.PeerId)) PeerLeft?.Invoke(e.PeerId, e.Error);
                    break;
                case NetworkEventKind.Error:
                    TransportError?.Invoke(e.Error ?? "Transport error.");
                    break;
                case NetworkEventKind.Data:
                    if (!peers.Contains(e.PeerId)) break;
                    if (!registry.TryDecode(e.Data, out var message, out var error))
                    {
                        ProtocolError?.Invoke(e.PeerId, error!);
                        transport.Disconnect(e.PeerId);
                    }
                    else if (handlers.TryGetValue(message!.GetType(), out var handler))
                        handler(e.PeerId, message, e.Delivery);
                    break;
            }
        }
        return count;
    }

    public void Disconnect(int peer) => transport.Disconnect(peer);
    public void Dispose() => transport.Dispose();
}
