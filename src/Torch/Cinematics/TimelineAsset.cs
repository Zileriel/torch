using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Torch.Animation;

namespace Torch.Cinematics;

public enum TimelineValueKind { Float, Vector2 }

public sealed record TimelineKeyData(float Time, float X, float Y = 0, Easing Easing = Easing.Linear);
public sealed record TimelineTrackData(string Binding, TimelineValueKind Kind, TimelineKeyData[] Keys);
public sealed record TimelineEventData(float Time, string Name);

/// <summary>Portable timeline data. Bindings are supplied by the game when compiled.</summary>
public sealed class TimelineAsset
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public int Version { get; init; } = 1;
    public float Duration { get; init; }
    public TimelineTrackData[] Tracks { get; init; } = [];
    public TimelineEventData[] Events { get; init; } = [];

    public static TimelineAsset Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var asset = JsonSerializer.Deserialize<TimelineAsset>(stream, Json) ?? throw new InvalidDataException("Empty timeline.");
        asset.Validate();
        return asset;
    }

    public void Save(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Validate();
        JsonSerializer.Serialize(stream, this, Json);
    }

    public Timeline Compile(TimelineBindings bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        Validate();
        var result = new Timeline(Duration);
        foreach (var track in Tracks)
        {
            switch (track.Kind)
            {
                case TimelineValueKind.Float:
                    result.Add(new PropertyTrack<float>(track.Keys.Select(k => new TimelineKey<float>(k.Time, k.X, k.Easing)),
                        (a, b, t) => a + (b - a) * t, bindings.Float(track.Binding)));
                    break;
                case TimelineValueKind.Vector2:
                    result.Add(new PropertyTrack<Vector2>(track.Keys.Select(k => new TimelineKey<Vector2>(k.Time, new(k.X, k.Y), k.Easing)),
                        Vector2.Lerp, bindings.Vector(track.Binding)));
                    break;
            }
        }
        foreach (var cue in Events) result.Cue(cue.Time, bindings.Event(cue.Name));
        return result;
    }

    private void Validate()
    {
        if (Version != 1 || !float.IsFinite(Duration) || Duration <= 0 || Tracks is null || Events is null)
            throw new InvalidDataException("Invalid timeline version or duration.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var track in Tracks)
        {
            if (track is null || string.IsNullOrWhiteSpace(track.Binding) || !names.Add(track.Binding) ||
                !Enum.IsDefined(track.Kind) || track.Keys is null || track.Keys.Length == 0)
                throw new InvalidDataException("Invalid or duplicate timeline track.");
            var times = new HashSet<float>();
            foreach (var key in track.Keys)
                if (key is null || !float.IsFinite(key.Time) || key.Time < 0 || key.Time > Duration ||
                    !float.IsFinite(key.X) || !float.IsFinite(key.Y) || !Enum.IsDefined(key.Easing) || !times.Add(key.Time))
                    throw new InvalidDataException("Invalid timeline key.");
        }
        foreach (var cue in Events)
            if (cue is null || string.IsNullOrWhiteSpace(cue.Name) || !float.IsFinite(cue.Time) || cue.Time < 0 || cue.Time > Duration)
                throw new InvalidDataException("Invalid timeline event.");
    }
}

public sealed class TimelineBindings
{
    private readonly Dictionary<string, Action<float>> floats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Action<Vector2>> vectors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Action> events = new(StringComparer.Ordinal);

    public TimelineBindings BindFloat(string name, Action<float> setter) { Add(floats, name, setter); return this; }
    public TimelineBindings BindVector2(string name, Action<Vector2> setter) { Add(vectors, name, setter); return this; }
    public TimelineBindings BindEvent(string name, Action callback) { Add(events, name, callback); return this; }

    internal Action<float> Float(string name) => Get(floats, name);
    internal Action<Vector2> Vector(string name) => Get(vectors, name);
    internal Action Event(string name) => Get(events, name);

    private static void Add<T>(Dictionary<string, T> map, string name, T value) where T : Delegate
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(value);
        map.Add(name, value);
    }

    private static T Get<T>(Dictionary<string, T> map, string name) =>
        map.TryGetValue(name, out var value) ? value : throw new KeyNotFoundException($"Timeline binding '{name}' was not found.");
}
