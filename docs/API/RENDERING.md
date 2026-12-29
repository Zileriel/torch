# Rendering

## View resolution and pixel art

`GameConfig.Width` and `Height` set the initial window size. Set `View` to choose a separate logical resolution.

```csharp
new Engine(new GameConfig
{
    Width = 960,
    Height = 540,
    View = new(320, 180)
}).Run(new MyGame());
```

The world and UI render at the logical resolution. `ViewSettings` defaults to integer scaling, camera snapping, and sprite snapping. The image is centered with letterboxing when the window does not fit an exact multiple. A window smaller than the view crops the image at 1×. Set `IntegerScale`, `SnapCamera`, or `SnapSprites` to `false` for games that prefer fractional scaling or smooth motion. Textures use nearest sampling by default. Set `Texture.Sampling` to `TextureSampling.Linear` for a texture that needs smoothing.

`Input.MousePosition` is in logical view coordinates. Check `Input.IsMouseInView` before handling clicks in the letterbox. Use `Scene.ScreenToWorld` to convert a view point through a camera, including its zoom and snapping.

## Cameras and ordering

`Scene.Camera` is the primary camera. Add another with `Scene.AddCamera`. A camera can set a `Viewport` in logical pixels, `Order`, `LayerMask`, and `ClearColor`. A viewport must fit inside the view. Later cameras draw over earlier ones. A camera with no clear color preserves the pixels already drawn in its viewport.

`GameObject.RenderLayer` ranges from 0 to 31. Cameras select layers through a bit mask. Objects draw in layer order, then by `DrawOrder`, with scene insertion order breaking ties.

## Materials and effects

Create a `ShaderProgram` from desktop GLSL files or source after the engine window opens. Assign a `Material` to a game object to apply a shader and blend mode. Materials hold uniform values and do not own their shaders. Dispose caller-created shaders when finished.

```csharp
var shader = ShaderProgram.Load(null, "assets/tint.fs");
var material = new Material(shader);
material.Set("strength", 0.25f);
Scene.Renderer.PostEffects.Add(material);
```

Post effects run in list order over the world image. Screen-space UI and diagnostics draw afterward. Shader programs use Raylib's standard `texture0`, `fragTexCoord`, `fragColor`, and `colDiffuse` inputs for a full-screen pass. A shader can also use its own uniforms through `Material.Set`.

`RenderTarget` owns a texture that can be drawn with `Draw`. Call `RenderTarget.Render(scene, camera)` outside a draw callback to render the world into it. Dispose targets and shaders before the engine closes its window.

## Lighting and particles

Enable `Scene.Renderer.Lighting.Enabled` to multiply the world image by an ambient and point light map. Add `Light2D` objects to the scene and set their position, radius, color, and intensity. A `ShadowCaster` takes a polygon of local vertices. Its transform positions the shadow geometry. Lights can disable shadows with `CastShadows`.

`ParticleEmitter` uses a fixed capacity and seeded random generator. Configure its rate, lifetime, velocity, gravity, colors, and sizes through `ParticleSettings`. Set `Emitting` to `false` for bursts and call `Emit(count)` to spawn particles at the emitter's position.

## Diagnostics and sample

`Scene.Renderer.Statistics` reports camera, object, light, and post pass counts and CPU time spent preparing and submitting the last frame. Set `ShowDiagnostics` to display an overlay. This timing does not measure GPU execution.

Run `dotnet run --project samples/RenderingSample` to explore the rendering features. Move with WASD, click for a particle burst, use Tab to toggle the shader, Space to toggle lighting, and Enter to toggle statistics.
