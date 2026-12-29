using System.Buffers.Binary;
using System.Text.Json;

namespace Torch.Networking;

/// <summary>Explicit, versioned message types shared by both endpoints.</summary>
public sealed class MessageRegistry
{
    private readonly Dictionary<Type, (ushort Id, ushort Version)> byType = new();
    private readonly Dictionary<ushort, (Type Type, ushort Version)> byId = new();
    private readonly JsonSerializerOptions json;
    public int MaxMessageBytes { get; }

    public MessageRegistry(int maxMessageBytes = 65536, JsonSerializerOptions? options = null)
    {
        if (maxMessageBytes < 5) throw new ArgumentOutOfRangeException(nameof(maxMessageBytes));
        MaxMessageBytes = maxMessageBytes;
        json = options is null ? new() : new(options);
        json.MaxDepth = json.MaxDepth == 0 ? 32 : json.MaxDepth;
    }

    public MessageRegistry Register<T>(ushort id, ushort version = 1)
    {
        if (id == 0 || version == 0) throw new ArgumentOutOfRangeException(nameof(id));
        if (byType.ContainsKey(typeof(T)) || byId.ContainsKey(id))
            throw new InvalidOperationException("Message type and ID must be unique.");
        byType.Add(typeof(T), (id, version));
        byId.Add(id, (typeof(T), version));
        return this;
    }

    public byte[] Encode<T>(T message)
    {
        if (message is null) throw new ArgumentNullException(nameof(message));
        if (!byType.TryGetValue(typeof(T), out var entry))
            throw new InvalidOperationException("Message type is not registered.");
        var body = JsonSerializer.SerializeToUtf8Bytes(message, json);
        if (body.Length > MaxMessageBytes - 4) throw new InvalidOperationException("Message exceeds the configured size limit.");
        var result = new byte[body.Length + 4];
        BinaryPrimitives.WriteUInt16BigEndian(result, entry.Id);
        BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(2), entry.Version);
        body.CopyTo(result, 4);
        return result;
    }

    public bool TryDecode(ReadOnlyMemory<byte> data, out object? message, out string? error)
    {
        message = null;
        error = null;
        if (data.Length < 5 || data.Length > MaxMessageBytes) { error = "Invalid message size."; return false; }
        var id = BinaryPrimitives.ReadUInt16BigEndian(data.Span);
        var version = BinaryPrimitives.ReadUInt16BigEndian(data.Span[2..]);
        if (!byId.TryGetValue(id, out var entry) || entry.Version != version)
        { error = "Unknown message ID or version."; return false; }
        try
        {
            message = JsonSerializer.Deserialize(data.Span[4..], entry.Type, json);
            if (message is not null) return true;
            error = "Null message.";
        }
        catch (JsonException) { error = "Invalid JSON message."; }
        catch (NotSupportedException) { error = "Unsupported message type."; }
        return false;
    }
}
