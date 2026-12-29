using System.Numerics;
using System.Text.Json;
using Torch.AI;
using Torch.Audio;
using Torch.UI;

namespace Torch.Tooling;

internal static class AuthoringJson
{
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, WriteIndented = true
    };
    internal static T Read<T>(Stream stream) where T : class =>
        JsonSerializer.Deserialize<T>(stream, Options) ?? throw new InvalidDataException("Empty authoring asset.");
    internal static void Write<T>(Stream stream, T value) => JsonSerializer.Serialize(stream, value, Options);
}

public sealed record StateTransitionAsset(string From, string To, string Condition);

/// <summary>Named states and ordered transitions authored in Torch Studio.</summary>
public sealed class StateGraphAsset
{
    public string Initial { get; set; } = "";
    public string[] States { get; set; } = [];
    public StateTransitionAsset[] Transitions { get; set; } = [];
    public static StateGraphAsset Load(Stream stream) { var asset = AuthoringJson.Read<StateGraphAsset>(stream); asset.Validate(); return asset; }
    public void Save(Stream stream) { Validate(); AuthoringJson.Write(stream, this); }
    private void Validate()
    {
        if (States is null || Transitions is null || States.Length == 0 || States.Any(string.IsNullOrWhiteSpace) ||
            States.Distinct(StringComparer.Ordinal).Count() != States.Length || !States.Contains(Initial, StringComparer.Ordinal) ||
            Transitions.Any(t => t is null || !States.Contains(t.From, StringComparer.Ordinal) ||
                !States.Contains(t.To, StringComparer.Ordinal) || string.IsNullOrWhiteSpace(t.Condition)))
            throw new InvalidDataException("State graph contains an invalid initial state or transition.");
    }
    public StateGraphPlayer<T> Compile<T>(T context, IReadOnlyDictionary<string, IState<T>> states,
        IReadOnlyDictionary<string, Func<T, bool>> conditions)
    {
        Validate();
        foreach (var state in States)
            if (!states.ContainsKey(state)) throw new KeyNotFoundException("Missing state binding: " + state);
        foreach (var transition in Transitions)
            if (!conditions.ContainsKey(transition.Condition)) throw new KeyNotFoundException("Missing condition binding: " + transition.Condition);
        return new(context, this, states, conditions);
    }
}

public sealed class StateGraphPlayer<T>
{
    private readonly T context;
    private readonly StateGraphAsset asset;
    private readonly IReadOnlyDictionary<string, IState<T>> states;
    private readonly IReadOnlyDictionary<string, Func<T, bool>> conditions;
    private readonly StateMachine<T> machine;
    internal StateGraphPlayer(T context, StateGraphAsset asset, IReadOnlyDictionary<string, IState<T>> states,
        IReadOnlyDictionary<string, Func<T, bool>> conditions)
    {
        this.context = context; this.asset = asset; this.states = states; this.conditions = conditions;
        machine = new(context); Change(asset.Initial);
    }
    public string Current { get; private set; } = "";
    private void Change(string name) { machine.Change(states[name]); Current = name; }
    public void Update(float deltaTime)
    {
        foreach (var transition in asset.Transitions)
            if (transition.From == Current && conditions[transition.Condition](context))
            { Change(transition.To); break; }
        machine.Update(deltaTime);
    }
    public void Stop() => machine.Stop();
}

public sealed record UiLayoutElement(string Name, string Type, float X, float Y, float Width, float Height, string Text);
public sealed class UiLayoutAsset
{
    public int Version { get; set; } = 1;
    public float Width { get; set; } = 960;
    public float Height { get; set; } = 540;
    public UiLayoutElement[] Elements { get; set; } = [];
    public static UiLayoutAsset Load(Stream stream) { var asset = AuthoringJson.Read<UiLayoutAsset>(stream); asset.Validate(); return asset; }
    public void Save(Stream stream) { Validate(); AuthoringJson.Write(stream, this); }
    private void Validate()
    {
        if (Version != 1 || !float.IsFinite(Width) || !float.IsFinite(Height) || Width <= 0 || Height <= 0 || Elements is null ||
            Elements.Any(e => e is null || string.IsNullOrWhiteSpace(e.Name) || e.Type is not ("Label" or "Button" or "Panel") ||
                !float.IsFinite(e.X) || !float.IsFinite(e.Y) || !float.IsFinite(e.Width) || !float.IsFinite(e.Height) || e.Width <= 0 || e.Height <= 0) ||
            Elements.Select(e => e.Name).Distinct(StringComparer.Ordinal).Count() != Elements.Length)
            throw new InvalidDataException("Invalid UI layout dimensions, element type or name.");
    }
    public UiPanel Instantiate(UiCanvas canvas, IReadOnlyDictionary<string, Action>? actions = null)
    {
        Validate();
        var panel = canvas.Root.Add(new UiPanel { Width = Width, Height = Height });
        foreach (var item in Elements)
        {
            UiElement element = item.Type switch
            {
                "Label" => new UiLabel { Text = item.Text },
                "Button" => new UiButton { Text = item.Text },
                _ => new UiPanel()
            };
            element.AccessibleName = item.Name;
            element.Position = new Vector2(item.X, item.Y); element.Width = item.Width; element.Height = item.Height;
            if (element is UiButton button && actions?.TryGetValue(item.Name, out var action) == true) button.Clicked += action;
            panel.Add(element);
        }
        return panel;
    }
}

public sealed record AudioBusAsset(string Name, float Volume = 1, string? Parent = null, bool Muted = false);
public sealed class AudioMixAsset
{
    public int Version { get; set; } = 1;
    public AudioBusAsset[] Buses { get; set; } = [];
    public static AudioMixAsset Load(Stream stream) { var asset = AuthoringJson.Read<AudioMixAsset>(stream); asset.Validate(); return asset; }
    public void Save(Stream stream) { Validate(); AuthoringJson.Write(stream, this); }
    private void Validate()
    {
        if (Version != 1 || Buses is null || Buses.Any(b => b is null || string.IsNullOrWhiteSpace(b.Name) ||
                !float.IsFinite(b.Volume) || b.Volume is < 0 or > 1) ||
            Buses.Select(b => b.Name).Distinct(StringComparer.Ordinal).Count() != Buses.Length)
            throw new InvalidDataException("Invalid audio bus configuration.");
        var map = Buses.ToDictionary(b => b.Name, StringComparer.Ordinal);
        foreach (var bus in Buses)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { bus.Name };
            var parent = bus.Parent;
            while (parent is not null)
            {
                if (!seen.Add(parent)) throw new InvalidDataException("Audio bus hierarchy contains a cycle.");
                if (!map.TryGetValue(parent, out var p) && parent is not ("Master" or "Effects" or "Music"))
                    throw new InvalidDataException("Unknown audio bus: " + parent);
                parent = p?.Parent;
            }
        }
    }
    public IReadOnlyDictionary<string, AudioBus> Apply(AudioMixer mixer)
    {
        Validate();
        var result = new Dictionary<string, AudioBus>(StringComparer.Ordinal)
            { ["Master"] = mixer.Master, ["Effects"] = mixer.Effects, ["Music"] = mixer.Music };
        var pending = Buses.Where(b => !result.ContainsKey(b.Name)).ToList();
        while (pending.Count > 0)
        {
            var next = pending.FirstOrDefault(b => b.Parent is null || result.ContainsKey(b.Parent))
                ?? throw new InvalidDataException("Unresolved audio bus hierarchy.");
            result[next.Name] = new AudioBus(next.Name, next.Parent is null ? mixer.Master : result[next.Parent]);
            pending.Remove(next);
        }
        foreach (var bus in Buses) { result[bus.Name].Volume = bus.Volume; result[bus.Name].Muted = bus.Muted; }
        return result;
    }
}
