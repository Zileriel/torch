using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;

namespace Torch.Networking;

public sealed class SocketTransport : INetworkTransport
{
    private const int Magic = 0x544F5243;
    private const int Version = 1;
    private const int HeaderSize = 21;
    private const int HandshakeSize = 28;
    private const byte Hello = 1;
    private const byte Welcome = 2;
    private const byte Payload = 3;
    private readonly NetworkOptions options;
    private readonly CancellationTokenSource lifetime = new();
    private readonly ConcurrentDictionary<int, Peer> peers = new();
    private readonly ConcurrentDictionary<Guid, Peer> tokens = new();
    private readonly Channel<NetworkEvent> events;
    private readonly Channel<Datagram> datagrams;
    private TcpListener? listener;
    private Socket? udp;
    private IPEndPoint? serverEndpoint;
    private TaskCompletionSource? udpReady;
    private int started;
    private int disposed;
    private int nextPeer;

    public SocketTransport(NetworkOptions? options = null)
    {
        this.options = options ?? new();
        this.options.Validate();
        events = Channel.CreateBounded<NetworkEvent>(new BoundedChannelOptions(this.options.QueueCapacity)
        {
            SingleReader = true, FullMode = BoundedChannelFullMode.Wait
        });
        datagrams = Channel.CreateBounded<Datagram>(new BoundedChannelOptions(this.options.QueueCapacity)
        {
            SingleReader = true, FullMode = BoundedChannelFullMode.Wait
        });
    }

    public bool IsServer { get; private set; }
    public int LocalPeerId { get; private set; }
    public IPEndPoint? LocalEndPoint { get; private set; }

    public Task StartServerAsync(IPEndPoint endpoint, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        cancellation.ThrowIfCancellationRequested();
        Start();
        IsServer = true;
        try
        {
            listener = new(endpoint);
            listener.Start();
            LocalEndPoint = (IPEndPoint)listener.LocalEndpoint;
            udp = new(endpoint.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
            udp.Bind(LocalEndPoint);
            _ = AcceptLoop();
            _ = ReceiveDatagrams();
            _ = SendDatagrams();
            return Task.CompletedTask;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public async Task ConnectAsync(IPEndPoint endpoint, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        Start();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation, lifetime.Token);
        timeout.CancelAfter(options.ConnectTimeout);
        var client = new TcpClient(endpoint.AddressFamily) { NoDelay = true };
        try
        {
            await client.ConnectAsync(endpoint, timeout.Token).ConfigureAwait(false);
            var stream = client.GetStream();
            var handshake = new byte[HandshakeSize];
            await stream.ReadExactlyAsync(handshake, timeout.Token).ConfigureAwait(false);
            if (BinaryPrimitives.ReadInt32BigEndian(handshake) != Magic || BinaryPrimitives.ReadInt32BigEndian(handshake.AsSpan(4)) != Version)
                throw new InvalidDataException("Unsupported Torch network protocol.");
            LocalPeerId = BinaryPrimitives.ReadInt32BigEndian(handshake.AsSpan(8));
            if (LocalPeerId <= 0)
                throw new InvalidDataException("Invalid peer ID.");
            var peer = new Peer(0, new Guid(handshake.AsSpan(12, 16)), client, options.QueueCapacity) { UdpEndpoint = endpoint };
            peers[0] = peer;
            serverEndpoint = endpoint;
            udp = new(endpoint.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
            udp.Bind(new IPEndPoint(endpoint.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0));
            LocalEndPoint = (IPEndPoint?)udp.LocalEndPoint;
            udpReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _ = ReceiveDatagrams();
            _ = SendDatagrams();
            var hello = Packet(Hello, peer.Token, ReadOnlySpan<byte>.Empty);
            while (!udpReady.Task.IsCompleted)
            {
                await udp.SendToAsync(hello, SocketFlags.None, endpoint, timeout.Token).ConfigureAwait(false);
                await Task.WhenAny(udpReady.Task, Task.Delay(200, timeout.Token)).ConfigureAwait(false);
                timeout.Token.ThrowIfCancellationRequested();
            }
            await udpReady.Task.ConfigureAwait(false);
            await events.Writer.WriteAsync(new(NetworkEventKind.Connected, 0), lifetime.Token).ConfigureAwait(false);
            StartPeer(peer);
        }
        catch
        {
            client.Dispose();
            Dispose();
            throw;
        }
    }

    public bool Send(int peerId, ReadOnlyMemory<byte> data, Delivery delivery = Delivery.Reliable)
    {
        if (Volatile.Read(ref disposed) != 0 || !peers.TryGetValue(peerId, out var peer) || data.Length == 0)
            return false;
        if (delivery == Delivery.Reliable)
            return data.Length <= options.MaxReliableBytes && peer.Outbound.Writer.TryWrite(data.ToArray());
        if (delivery != Delivery.Unreliable)
            throw new ArgumentOutOfRangeException(nameof(delivery));
        var endpoint = Volatile.Read(ref peer.UdpEndpoint);
        return data.Length <= options.MaxDatagramBytes && endpoint is not null &&
            datagrams.Writer.TryWrite(new(endpoint, Packet(Payload, peer.Token, data.Span)));
    }

    public bool TryReceive(out NetworkEvent message) => events.Reader.TryRead(out message);

    public void Disconnect(int peerId)
    {
        if (peers.TryGetValue(peerId, out var peer))
            _ = RemovePeer(peer, null);
    }

    private void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (Interlocked.Exchange(ref started, 1) != 0)
            throw new InvalidOperationException("A transport can be started only once.");
    }

    private async Task AcceptLoop()
    {
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                var client = await listener!.AcceptTcpClientAsync(lifetime.Token).ConfigureAwait(false);
                if (peers.Count >= options.MaxConnections)
                {
                    client.Dispose();
                    continue;
                }
                client.NoDelay = true;
                var peer = new Peer(Interlocked.Increment(ref nextPeer), Guid.NewGuid(), client, options.QueueCapacity);
                peers[peer.Id] = peer;
                tokens[peer.Token] = peer;
                try
                {
                    await events.Writer.WriteAsync(new(NetworkEventKind.Connected, peer.Id), lifetime.Token).ConfigureAwait(false);
                    var handshake = new byte[HandshakeSize];
                    BinaryPrimitives.WriteInt32BigEndian(handshake, Magic);
                    BinaryPrimitives.WriteInt32BigEndian(handshake.AsSpan(4), Version);
                    BinaryPrimitives.WriteInt32BigEndian(handshake.AsSpan(8), peer.Id);
                    peer.Token.TryWriteBytes(handshake.AsSpan(12));
                    await peer.Stream.WriteAsync(handshake, lifetime.Token).ConfigureAwait(false);
                    StartPeer(peer);
                    _ = ExpireUnpairedPeer(peer);
                }
                catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
                {
                    await RemovePeer(peer, exception.Message).ConfigureAwait(false);
                }
            }
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException or ObjectDisposedException)
        {
            if (!lifetime.IsCancellationRequested)
                events.Writer.TryWrite(new(NetworkEventKind.Error, 0, Error: exception.Message));
        }
    }

    private async Task ExpireUnpairedPeer(Peer peer)
    {
        try { await Task.Delay(options.ConnectTimeout, lifetime.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { return; }
        if (Volatile.Read(ref peer.UdpEndpoint) is null)
            await RemovePeer(peer, "UDP handshake timed out.").ConfigureAwait(false);
    }

    private void StartPeer(Peer peer)
    {
        _ = ReadPeer(peer);
        _ = WritePeer(peer);
    }

    private async Task ReadPeer(Peer peer)
    {
        string? error = null;
        try
        {
            var prefix = new byte[4];
            while (!lifetime.IsCancellationRequested)
            {
                var first = await peer.Stream.ReadAsync(prefix.AsMemory(0, 1), lifetime.Token).ConfigureAwait(false);
                if (first == 0)
                    break;
                await peer.Stream.ReadExactlyAsync(prefix.AsMemory(1), lifetime.Token).ConfigureAwait(false);
                var size = BinaryPrimitives.ReadInt32BigEndian(prefix);
                if (size <= 0 || size > options.MaxReliableBytes)
                    throw new InvalidDataException("Invalid reliable packet size.");
                var data = new byte[size];
                await peer.Stream.ReadExactlyAsync(data, lifetime.Token).ConfigureAwait(false);
                await events.Writer.WriteAsync(new(NetworkEventKind.Data, peer.Id, data), lifetime.Token).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
        {
            error = exception.Message;
        }
        finally
        {
            await RemovePeer(peer, error).ConfigureAwait(false);
        }
    }

    private async Task WritePeer(Peer peer)
    {
        try
        {
            var prefix = new byte[4];
            await foreach (var data in peer.Outbound.Reader.ReadAllAsync(lifetime.Token).ConfigureAwait(false))
            {
                BinaryPrimitives.WriteInt32BigEndian(prefix, data.Length);
                await peer.Stream.WriteAsync(prefix, lifetime.Token).ConfigureAwait(false);
                await peer.Stream.WriteAsync(data, lifetime.Token).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
        {
            await RemovePeer(peer, exception.Message).ConfigureAwait(false);
        }
    }

    private async Task ReceiveDatagrams()
    {
        var buffer = new byte[options.MaxDatagramBytes + HeaderSize + 1];
        var socket = udp!;
        EndPoint any = socket.AddressFamily == AddressFamily.InterNetworkV6 ? new IPEndPoint(IPAddress.IPv6Any, 0) : new IPEndPoint(IPAddress.Any, 0);
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                SocketReceiveFromResult received;
                try
                {
                    received = await socket.ReceiveFromAsync(buffer, SocketFlags.None, any, lifetime.Token).ConfigureAwait(false);
                }
                catch (SocketException exception) when (exception.SocketErrorCode is SocketError.MessageSize or SocketError.ConnectionReset or SocketError.ConnectionRefused)
                {
                    continue;
                }
                if (received.ReceivedBytes < HeaderSize || received.ReceivedBytes > options.MaxDatagramBytes + HeaderSize ||
                    BinaryPrimitives.ReadInt32BigEndian(buffer) != Magic || received.RemoteEndPoint is not IPEndPoint remote)
                    continue;
                var kind = buffer[4];
                var token = new Guid(buffer.AsSpan(5, 16));
                if (IsServer)
                {
                    if (!tokens.TryGetValue(token, out var peer) || peer.RemoteAddress is not { } address || !address.Equals(remote.Address))
                        continue;
                    if (kind == Hello && received.ReceivedBytes == HeaderSize)
                    {
                        if (peer.UdpEndpoint is null || peer.UdpEndpoint.Equals(remote))
                        {
                            Volatile.Write(ref peer.UdpEndpoint, remote);
                            try { await socket.SendToAsync(Packet(Welcome, token, ReadOnlySpan<byte>.Empty), SocketFlags.None, remote, lifetime.Token).ConfigureAwait(false); }
                            catch (SocketException) { }
                        }
                    }
                    else if (kind == Payload && received.ReceivedBytes > HeaderSize && peer.UdpEndpoint?.Equals(remote) == true)
                        events.Writer.TryWrite(new(NetworkEventKind.Data, peer.Id, buffer.AsMemory(HeaderSize, received.ReceivedBytes - HeaderSize).ToArray(), Delivery.Unreliable));
                }
                else if (serverEndpoint?.Equals(remote) == true && peers.TryGetValue(0, out var server) && server.Token == token)
                {
                    if (kind == Welcome && received.ReceivedBytes == HeaderSize)
                        udpReady?.TrySetResult();
                    else if (kind == Payload && received.ReceivedBytes > HeaderSize)
                        events.Writer.TryWrite(new(NetworkEventKind.Data, 0, buffer.AsMemory(HeaderSize, received.ReceivedBytes - HeaderSize).ToArray(), Delivery.Unreliable));
                }
            }
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException or ObjectDisposedException)
        {
            if (!lifetime.IsCancellationRequested)
                events.Writer.TryWrite(new(NetworkEventKind.Error, 0, Error: exception.Message));
        }
    }

    private async Task SendDatagrams()
    {
        try
        {
            await foreach (var item in datagrams.Reader.ReadAllAsync(lifetime.Token).ConfigureAwait(false))
            {
                try { await udp!.SendToAsync(item.Data, SocketFlags.None, item.Endpoint, lifetime.Token).ConfigureAwait(false); }
                catch (SocketException) { }
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
        {
        }
    }

    private async Task RemovePeer(Peer peer, string? error)
    {
        if (!peers.TryRemove(peer.Id, out _))
            return;
        tokens.TryRemove(peer.Token, out _);
        peer.Outbound.Writer.TryComplete();
        peer.Client.Dispose();
        try
        {
            await events.Writer.WriteAsync(new(NetworkEventKind.Disconnected, peer.Id, Error: error), lifetime.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is OperationCanceledException or ChannelClosedException)
        {
        }
    }

    private static byte[] Packet(byte kind, Guid token, ReadOnlySpan<byte> payload)
    {
        var packet = new byte[HeaderSize + payload.Length];
        BinaryPrimitives.WriteInt32BigEndian(packet, Magic);
        packet[4] = kind;
        token.TryWriteBytes(packet.AsSpan(5, 16));
        payload.CopyTo(packet.AsSpan(HeaderSize));
        return packet;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        lifetime.Cancel();
        listener?.Stop();
        udp?.Dispose();
        foreach (var peer in peers.Values)
        {
            peer.Outbound.Writer.TryComplete();
            peer.Client.Dispose();
        }
        peers.Clear();
        tokens.Clear();
        datagrams.Writer.TryComplete();
        events.Writer.TryComplete();
    }

    private sealed class Peer(int id, Guid token, TcpClient client, int capacity)
    {
        public int Id { get; } = id;
        public Guid Token { get; } = token;
        public TcpClient Client { get; } = client;
        public NetworkStream Stream { get; } = client.GetStream();
        public IPAddress? RemoteAddress { get; } = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
        public IPEndPoint? UdpEndpoint;
        public Channel<byte[]> Outbound { get; } = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(capacity)
        {
            SingleReader = true, FullMode = BoundedChannelFullMode.Wait
        });
    }

    private readonly record struct Datagram(IPEndPoint Endpoint, byte[] Data);
}
