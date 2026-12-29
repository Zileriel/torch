# Cinematics and sequencing

`Scene.Cinematics` owns a game-thread `CinematicDirector`. It advances once per variable update before game objects. A timeline combines property tracks and timed cues. A sequence carries unused frame time into the next shot.

## Author a timeline

~~~csharp
using System.Numerics;
using Torch.Animation;
using Torch.Cinematics;

var shot = new Timeline(3)
    .Add(new PropertyTrack<Vector2>(
        [new(0, Scene.Camera.Position, Easing.SmoothStep), new(3, new Vector2(400, 180))],
        Vector2.Lerp, p => Scene.Camera.Position = p))
    .Cue(1.5f, () => Console.WriteLine("Reveal"));

Scene.Cinematics.PlaySequence([shot, Scene.Cinematics.Transition.FadeTo(1, 0.5f)]);
~~~

Tracks clamp to their first and last keys. Easing belongs to the outgoing key. Track setters run on the calling thread. Multiple tracks targeting the same property are applied in insertion order. A timeline becomes read-only on first playback. `CameraTransitions.MoveTo` creates a position and zoom timeline using the camera values at construction time.

The director supports `Play`, `PlaySequence`, `Pause`, `Resume`, `Stop`, `Seek`, `Skip`, and a positive playback `Speed`. `Play` can loop. Cues at time zero fire when playback starts and on each loop. Other cues fire when crossed, including the end. Seek suppresses cues by default and can fire crossed cues in either direction. Skip applies the last shot's end properties and fires the director's completion event, without firing skipped cues. Include final values for every property that must be restored in the last shot. Stop leaves properties at their current values. Games decide whether to suspend gameplay input while a cutscene plays.

## Load reusable assets

`TimelineAsset.Load` reads version 1 JSON. Bind named properties and events explicitly when compiling:

~~~csharp
using var stream = File.OpenRead("intro.json");
var bindings = new TimelineBindings()
    .BindVector2("camera.position", p => Scene.Camera.Position = p)
    .BindFloat("camera.zoom", z => Scene.Camera.Zoom = z)
    .BindEvent("reveal", () => ShowReveal());
var timeline = TimelineAsset.Load(stream).Compile(bindings);
Scene.Cinematics.Play(timeline);
~~~

Each track specifies a binding, a `Float` or `Vector2` kind, and keys with `time`, `x`, optional `y`, and optional `easing`. Events contain a time and binding name. Times are seconds. See [the sample asset](../../samples/CinematicSample/intro.json) for a complete example. Assets can be saved through `TimelineAsset.Save`. Invalid times, duplicate track bindings, unknown versions, and missing bindings are rejected.

## Transitions and post-processing

`Scene.Cinematics.Transition` draws a colored overlay after screen-space UI. Set `Color` and `Opacity` directly or create a fade with `FadeTo`. A fade captures its starting opacity when created.

`Scene.Renderer.PostProcessing.Add(name, material)` appends a named pass. Enable, disable, move, or remove entries through the stack. Passes run in order after the existing `PostEffects` list and before screen-space UI. Materials and shaders remain caller-owned. A shader can expose uniforms through `Material.Set`.

## Run the lab

~~~powershell
dotnet run --project samples/CinematicSample
~~~

The lab plays an authored camera tour and a reveal. Space pauses or resumes, Enter replays, C skips, Tab toggles a post-process pass, and Escape closes the window.
