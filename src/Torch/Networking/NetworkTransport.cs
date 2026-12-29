using System.Net;

namespace Torch.Networking;

public enum Delivery { Reliable, Unreliable }
public enum NetworkEventKind { Connected, Disconnected, Data, Error }

public readonly record struct NetworkEvent(NetworkEventKind Kind, int PeerId, ReadOnlyMemory<byte> Data = default,
    Delivery Delivery = Delivery.Reliable, string? Error = null);

public sealed record NetworkOptions
{
    public int MaxConnections { get; init; } = 32;
    public int MaxReliableBytes { get; init; } = 65536;
    public int MaxDatagramBytes { get; init; } = 1200;
    public int QueueCapacity { get; init; } = 2048;
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);

    internal void Validate()
    {
        if (MaxConnections <= 0 || MaxReliableBytes <= 0 || MaxDatagramBytes <= 0 || MaxDatagramBytes > 60000 ||
            QueueCapacity <= 0 || ConnectTimeout <= TimeSpan.Zero || ConnectTimeout.TotalMilliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(NetworkOptions));
    }
}

public interface INetworkTransport : IDisposable
{
    bool IsServer { get; }
    int LocalPeerId { get; }
    IPEndPoint? LocalEndPoint { get; }
    Task StartServerAsync(IPEndPoint endpoint, CancellationToken cancellation = default);
    Task ConnectAsync(IPEndPoint endpoint, CancellationToken cancellation = default);
    bool Send(int peerId, ReadOnlyMemory<byte> data, Delivery delivery = Delivery.Reliable);
    bool TryReceive(out NetworkEvent message);
    void Disconnect(int peerId);
}
