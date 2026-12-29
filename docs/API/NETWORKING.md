# Networking

Networking is optional. Create a `NetworkSession` with an `INetworkTransport` when a game needs it. The built-in `SocketTransport` uses TCP for reliable ordered messages and UDP for unreliable datagrams. Both use the same server port. The engine does not open sockets automatically.

## Start a session

Register the same message types, IDs, and versions on both endpoints. These IDs are part of the wire protocol and should remain stable across builds.

~~~csharp
using System.Net;
using Torch.Networking;

var messages = new MessageRegistry().Register<Chat>(1);
using var session = new NetworkSession(new SocketTransport(), messages);
session.On<Chat>((peer, chat, delivery) => Console.WriteLine(chat.Text));
session.PeerJoined += peer => Console.WriteLine($"Joined {peer}");
session.PeerLeft += (peer, reason) => Console.WriteLine($"Left {peer}: {reason}");

// Choose one endpoint role.
await session.StartServerAsync(new IPEndPoint(IPAddress.Loopback, 7777));
// Client alternative
// await session.ConnectAsync(new IPEndPoint(IPAddress.Loopback, 7777));

// In the game loop, on the game thread
session.Pump();
session.Broadcast(new Chat("Hello"));

record Chat(string Text);
~~~

Call `Pump` regularly on the game thread to dispatch connection, message, and error callbacks. Register handlers before pumping. A client sees the server as peer 0 and obtains its own positive ID from `LocalPeerId`. A server sees each client under its assigned ID. `Send` returns whether the outgoing queue accepted the message. `Broadcast` returns the number of peers whose queues accepted it. Neither provides delivery acknowledgments. A full queue or an oversized message can cause a send to fail. Dispose the session when the game stops. A transport instance can be started once.

## Delivery and limits

Use reliable delivery for infrequent commands and critical events. Use unreliable delivery for frequently refreshed input or snapshots that tolerate loss, duplication, and reordering. TCP preserves order per connection. UDP is bound to the TCP handshake with a random token and the remote IP address. This is a connection association mechanism, not user authentication.

`NetworkOptions` configures connection limits, queue capacity, payload sizes, and the connection timeout. Defaults allow 64 KiB reliable payloads and 1,200-byte datagram payloads, including the message registry header. Keep datagrams small to reduce IP fragmentation. The registry uses UTF-8 JSON with a four-byte type/version header and a configurable size limit. Unknown versions and invalid messages cause the session to disconnect the sender.

The built-in transport has no encryption, authenticated identity, NAT traversal, reconnect, or congestion control. Use it for trusted local development and LAN prototypes. Internet deployment needs a hardened transport and application-level authentication, authorization, rate limits, and input validation. The transport interface permits replacement implementations.

## Synchronization

`NetworkSequence.IsNewer` compares wrapping unsigned input sequence numbers. `SnapshotBuffer<T>` accepts out-of-order ticks, replaces duplicate ticks, bounds history, and interpolates with a caller-provided function. Sampling outside the buffered range clamps to the nearest snapshot. Choose a delayed render tick to smooth jitter. The game owns clock synchronization, authoritative simulation, validation, and any prediction or reconciliation.

## Run the arena

From the repository root, start the server and one or more clients in separate terminals.

~~~powershell
dotnet run --project samples/NetworkSample -- server 7777
dotnet run --project samples/NetworkSample -- client 7777
~~~

Move with WASD or arrow keys. The local player is gold. The server simulates movement, validates input, and broadcasts snapshots at 20 Hz with the default 60 Hz fixed step. Clients interpolate remote state. An optional third argument selects an IPv4 address. The default is loopback. To host on a LAN, bind the server to the appropriate local address and connect clients to that address. TCP and UDP must both be reachable on the selected port.
