using System.Numerics;
using Torch;
using Torch.Animation;
using Torch.Cinematics;
using Xunit;

namespace Torch.Tests;

public sealed class CinematicTests
{
    [Fact]
    public void PlaybackSamplesEasingAndFiresCuesAtBoundaries()
    {
        float value = -1;
        var cues = new List<string>();
        var timeline = new Timeline(2)
            .Add(new PropertyTrack<float>([new(0, 0, Easing.QuadraticIn), new(2, 8)],
                (a, b, t) => a + (b - a) * t, v => value = v))
            .Cue(0, () => cues.Add("start"))
            .Cue(1, () => cues.Add($"middle:{value}"))
            .Cue(2, () => cues.Add("end"));
        var player = new TimelinePlayer();
        player.Play(timeline);
        Assert.Equal(0, value);
        player.Advance(1);
        Assert.Equal(2, value);
        Assert.Equal(new[] { "start", "middle:2" }, cues);
        player.Pause();
        Assert.Equal(1, player.Advance(1));
        Assert.Equal(1, player.Time);
        player.Resume();
        Assert.Equal(0.5f, player.Advance(1.5f));
        Assert.Equal(8, value);
        Assert.Equal(PlaybackState.Completed, player.State);
        Assert.Equal("end", cues[^1]);
        Assert.Throws<InvalidOperationException>(() => timeline.Cue(1, () => { }));
    }

    [Fact]
    public void LoopSeekAndReentrantStopRespectCues()
    {
        var calls = new List<int>();
        var timeline = new Timeline(1).Cue(0, () => calls.Add(0)).Cue(0.5f, () => calls.Add(1)).Cue(1, () => calls.Add(2));
        var player = new TimelinePlayer();
        player.Play(timeline, true);
        player.Advance(2.5f);
        Assert.Equal(new[] { 0, 1, 2, 0, 1, 2, 0, 1 }, calls);
        player.Seek(0.75f);
        player.Seek(0, true);
        Assert.Equal(new[] { 1, 0 }, calls.TakeLast(2));
        player.Seek(0.9f);
        Assert.Equal(10, calls.Count);
        player.Play(new Timeline(1).Cue(0.5f, player.Stop).Cue(0.8f, () => throw new Exception("Unexpected cue")));
        player.Advance(1);
        Assert.Equal(PlaybackState.Stopped, player.State);
        Assert.Throws<ArgumentOutOfRangeException>(() => player.Advance(float.NaN));
    }

    [Fact]
    public void DirectorCarriesRemainingTimeAcrossShots()
    {
        var director = new CinematicDirector();
        var events = new List<string>();
        director.Completed += () => events.Add("complete");
        director.PlaySequence([new Timeline(1).Cue(1, () => events.Add("first")),
            new Timeline(2).Cue(0, () => events.Add("second")).Cue(2, () => events.Add("end"))]);
        director.Advance(1.5f);
        Assert.Equal(1, director.SequenceIndex);
        Assert.Equal(0.5f, director.Time);
        director.Advance(2);
        Assert.Equal(new[] { "first", "second", "end", "complete" }, events);
        director.Advance(1);
        Assert.Equal(4, events.Count);
    }

    [Fact]
    public void SkipAppliesFinalStateWithoutFiringSkippedCues()
    {
        float value = 0;
        var cues = 0;
        var completed = 0;
        var director = new CinematicDirector();
        director.Completed += () => completed++;
        director.PlaySequence([new Timeline(1).Cue(0.5f, () => cues++),
            new Timeline(2).Add(new PropertyTrack<float>([new(0, 0), new(2, 10)],
                (a, b, t) => a + (b - a) * t, v => value = v)).Cue(0, () => cues++)]);
        director.Pause();
        director.Skip();
        Assert.Equal(10, value);
        Assert.Equal(0, cues);
        Assert.Equal(1, completed);
        Assert.Equal(PlaybackState.Completed, director.State);
        director.Skip();
        Assert.Equal(1, completed);
    }

    [Fact]
    public void AssetRoundTripsAndBindsTypedProperties()
    {
        var asset = new TimelineAsset
        {
            Duration = 2,
            Tracks = [new("position", TimelineValueKind.Vector2, [new(0, 0, 2), new(2, 4, 6)]),
                new("opacity", TimelineValueKind.Float, [new(0, 0), new(2, 1)])],
            Events = [new(1, "mark")]
        };
        using var stream = new MemoryStream();
        asset.Save(stream);
        stream.Position = 0;
        var loaded = TimelineAsset.Load(stream);
        Vector2 position = default;
        float opacity = 0;
        var marked = false;
        var bindings = new TimelineBindings().BindVector2("position", p => position = p)
            .BindFloat("opacity", a => opacity = a).BindEvent("mark", () => marked = true);
        var player = new TimelinePlayer();
        player.Play(loaded.Compile(bindings));
        player.Advance(1);
        Assert.Equal(new Vector2(2, 4), position);
        Assert.Equal(0.5f, opacity);
        Assert.True(marked);
        Assert.Throws<KeyNotFoundException>(() => loaded.Compile(new TimelineBindings()));
        Assert.Throws<InvalidDataException>(() => new TimelineAsset { Duration = -1 }.Save(new MemoryStream()));
    }

    [Fact]
    public void CameraFadeAndPostStackAreReusable()
    {
        var camera = new Camera { Position = new(0, 0), Zoom = 1 };
        var player = new TimelinePlayer();
        player.Play(CameraTransitions.MoveTo(camera, new(10, 20), 3, 2, Easing.Linear));
        player.Advance(1);
        Assert.Equal(new Vector2(5, 10), camera.Position);
        Assert.Equal(2, camera.Zoom);
        var overlay = new ScreenTransition { Opacity = 0.2f };
        player.Play(overlay.FadeTo(1, 2, Easing.Linear));
        player.Advance(1);
        Assert.Equal(0.6f, overlay.Opacity, 4);
        var stack = new PostProcessStack();
        var first = stack.Add("first", new Material());
        stack.Add("second", new Material());
        stack.Move("second", 0);
        first.Enabled = false;
        Assert.Equal("second", stack.Entries[0].Name);
        Assert.True(stack.Remove("first"));
        Assert.Throws<InvalidOperationException>(() => stack.Add("second", new Material()));
    }

    [Fact]
    public void InvalidTimelineDataIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Timeline(0));
        Assert.Throws<ArgumentException>(() => new Timeline(1).Add(new PropertyTrack<float>(
            [new(0, 0), new(2, 1)], (a, b, t) => a + (b - a) * t, _ => { })));
        Assert.Throws<ArgumentException>(() => new PropertyTrack<float>(
            [new(0, 0), new(0, 1)], (a, b, t) => a + (b - a) * t, _ => { }));
        Assert.Throws<InvalidDataException>(() => new TimelineAsset
        {
            Duration = 1, Tracks = [new("x", TimelineValueKind.Float, [new(2, 1)])]
        }.Save(new MemoryStream()));
    }
}
