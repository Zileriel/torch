using System.Net;
using System.Text;
using Torch.Networking;
using Xunit;

namespace Torch.Tests;

public sealed class NetworkingTests
{
    private sealed record Ping(int Value);

    [Fact]
    public void RegistryValidatesIdsVersionsAndPayloads()
    {
        var registry = new MessageRegistry(64).Register<Ping>(12, 2);
        var bytes = registry.Encode(new Ping(42));
        Assert.True(registry.TryDecode(bytes, out var decoded, out _));
        Assert.Equal(new Ping(42), Assert.IsType<Ping>(decoded));
        Assert.Throws<InvalidOperationException>(() => registry.Register<string>(12));
        Assert.Throws<InvalidOperationException>(() => registry.Register<Ping>(13));
        Assert.False(registry.TryDecode(bytes.AsMemory(0, 3), out _, out _));
        bytes[3] = 3;
        Assert.False(registry.TryDecode(bytes, out _, out _));
        bytes[3] = 2;
        bytes[4] = (byte)'!';
        Assert.False(registry.TryDecode(bytes, out _, out _));
        Assert.False(registry.TryDecode(new byte[65], out _, out _));
    }

    [Fact]
    public void SnapshotsInterpolateInTickOrderAndBoundMemory()
    {
        var buffer = new SnapshotBuffer<float>((a, b, t) => a + (b - a) * t, 3);
        Assert.False(buffer.TrySample(0, out _));
        buffer.Add(20, 20);
        buffer.Add(10, 10);
        buffer.Add(30, 30);
        buffer.Add(20, 22);
        Assert.True(buffer.TrySample(15, out var value));
        Assert.Equal(16, value);
        buffer.Add(40, 40);
        Assert.Equal(3, buffer.Count);
        Assert.True(buffer.TrySample(0, out value));
        Assert.Equal(22, value);
        Assert.False(buffer.TrySample(double.NaN, out _));
        buffer.Clear();
        Assert.Equal(0, buffer.Count);
        Assert.True(NetworkSequence.IsNewer(0, uint.MaxValue));
        Assert.False(NetworkSequence.IsNewer(uint.MaxValue, 0));
        Assert.False(NetworkSequence.IsNewer(2, 2));
    }

    [Fact]
    public async Task SocketTransportExchangesOrderedReliableAndDatagramData()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var server = new SocketTransport();
        using var client = new SocketTransport();
        await server.StartServerAsync(new IPEndPoint(IPAddress.Loopback, 0), timeout.Token);
        await client.ConnectAsync(server.LocalEndPoint!, timeout.Token);
        var joined = await Next(server, timeout.Token);
        Assert.Equal(NetworkEventKind.Connected, joined.Kind);
        Assert.Equal(client.LocalPeerId, joined.PeerId);
        Assert.Equal(NetworkEventKind.Connected, (await Next(client, timeout.Token)).Kind);
        for (var i = 0; i < 10; i++)
            Assert.True(client.Send(0, new byte[] { (byte)i }));
        for (var i = 0; i < 10; i++)
        {
            var received = await Next(server, timeout.Token);
            Assert.Equal(NetworkEventKind.Data, received.Kind);
            Assert.Equal(Delivery.Reliable, received.Delivery);
            Assert.Equal((byte)i, received.Data.Span[0]);
        }
        Assert.True(server.Send(joined.PeerId, Encoding.UTF8.GetBytes("tcp")));
        var reply = await Next(client, timeout.Token);
        Assert.Equal(Delivery.Reliable, reply.Delivery);
        Assert.Equal("tcp", Encoding.UTF8.GetString(reply.Data.Span));
        Assert.True(server.Send(joined.PeerId, Encoding.UTF8.GetBytes("udp"), Delivery.Unreliable));
        var datagram = await Next(client, timeout.Token);
        Assert.Equal(Delivery.Unreliable, datagram.Delivery);
        Assert.Equal("udp", Encoding.UTF8.GetString(datagram.Data.Span));
        Assert.True(client.Send(0, new byte[] { 42 }, Delivery.Unreliable));
        Assert.Equal((byte)42, (await Next(server, timeout.Token)).Data.Span[0]);
        Assert.False(client.Send(0, new byte[1201], Delivery.Unreliable));
        Assert.False(client.Send(0, new byte[65537]));
        client.Disconnect(0);
        Assert.Equal(NetworkEventKind.Disconnected, (await Next(server, timeout.Token)).Kind);
    }

    [Fact]
    public async Task SessionsDispatchTypedMessagesOnPump()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var server = new NetworkSession(new SocketTransport(), new MessageRegistry().Register<Ping>(1));
        using var client = new NetworkSession(new SocketTransport(), new MessageRegistry().Register<Ping>(1));
        var received = new List<int>();
        server.On<Ping>((_, ping, _) => received.Add(ping.Value));
        await server.StartServerAsync(new IPEndPoint(IPAddress.Loopback, 0), timeout.Token);
        await client.ConnectAsync(server.LocalEndPoint!, timeout.Token);
        while (server.Peers.Count == 0 || client.Peers.Count == 0)
        {
            server.Pump();
            client.Pump();
            await Task.Delay(5, timeout.Token);
        }
        Assert.True(client.Send(0, new Ping(7)));
        while (received.Count == 0)
        {
            server.Pump();
            await Task.Delay(5, timeout.Token);
        }
        Assert.Equal(7, received[0]);
    }

    private static async Task<NetworkEvent> Next(SocketTransport transport, CancellationToken token)
    {
        NetworkEvent e;
        while (!transport.TryReceive(out e)) await Task.Delay(5, token);
        return e;
    }
}
