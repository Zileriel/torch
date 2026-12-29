# Audio and animation

## Audio

The engine opens its audio device with the window. Each scene owns an `AudioMixer` at `Scene.Audio`; it loads and releases sound effects and music streams under the configured asset directory.

```csharp
using Torch.Audio;

var effect = Scene.Audio.LoadSound("Assets/select.wav");
Scene.Audio.Play(effect, Scene.Audio.Effects, volume: 0.6f, pitch: 1, pan: 0.5f);

var music = Scene.Audio.LoadMusic("Assets/theme.ogg");
Scene.Audio.PlayMusic(music, loop: true, bus: Scene.Audio.Music, volume: 0.7f);
Scene.Audio.PauseMusic(music);
Scene.Audio.ResumeMusic(music);
```

`Master`, `Effects`, and `Music` are nested `AudioBus` values. Each bus has `Volume` from zero to one and a `Muted` flag; parent volume and mute state affect child buses. `AudioSource` wraps effect playback in a `GameObject`. Audio resources belong to the scene and are released when the scene ends.

## Animated sprites

`Sprite.SourceRegion` draws a validated rectangle from a texture. `AnimatedSprite` uses texture regions and per-frame durations to play named looping or one-shot clips:

```csharp
var actor = new AnimatedSprite(texture);
actor.AddState("idle", new SpriteAnimation([
    new(new TextureRegion(0, 0, 32, 32), 0.2f, new Color(80, 190, 255)),
    new(new TextureRegion(32, 0, 32, 32), 0.2f, new Color(115, 215, 255))
]));
Scene.Add(actor);
actor.Play("idle");
```

Clips loop by default. Pass `loop: false` to `SpriteAnimation` for a one-shot clip. `Play`, `Pause`, and `Resume` control the current state; `PlaybackSpeed` scales frame timing. `StateChanged` reports state changes.

## Keyframes and easing

`FloatKeyframeTrack` interpolates scalar values between time-sorted keyframes. The easing setting on the starting keyframe shapes the segment:

```csharp
var track = new FloatKeyframeTrack([
    new FloatKeyframe(0, 0, Easing.QuadraticOut),
    new FloatKeyframe(0.5f, 1)
]);
var value = track.Sample(elapsedSeconds);
```

Available easing functions include linear, quadratic, cubic, and smooth-step curves. Sampling before or after the track returns the first or last keyframe value.
