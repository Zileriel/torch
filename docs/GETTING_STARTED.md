# Getting started

## Run the sample

Install the .NET 10 SDK, then from the repository root:

```powershell
dotnet restore Torch.slnx
dotnet run --project samples/Sample
```

The sample opens a desktop window. Click Start exploring, then move the blue player with WASD or arrow keys and collect four gold gems. Escape or the window close button exits.

## Make a game

Create a console project targeting `net10.0` and reference `src/Torch/Torch.csproj`. Derive from `Game`, create objects in `OnStart`, and start the engine with a `GameConfig`:

```csharp
new Engine(new GameConfig { Title = "My Game", Width = 1280, Height = 720 })
    .Run(new MyGame());
```

Add game objects to `Scene`. Override `OnUpdate(float deltaTime)` for frame-based behavior or `OnFixedUpdate(float deltaTime)` for fixed-step simulation. Textures are disposable and must stay alive while sprites use them.

## Transforms and scene lifetime

Each object has a `Transform` with local position, rotation, scale, and an optional parent. `Transform.Position` reads and writes world position. Add an object tree with one call:

```csharp
var group = new Actor { Name = "group" };
var child = new Actor { Name = "child" };
child.Transform.SetParent(group.Transform);
Scene.Add(group);
```

Removing or disposing a scene object stops and disposes it. Removing a parent detaches its children and preserves their world transforms where possible. Scene disposal also releases textures in `Scene.Assets`.

## Assets, input, and timers

`Scene.Assets.LoadTexture("player.png")` resolves the path under `GameConfig.AssetDirectory`, caches it for the scene, and releases it on scene disposal. `InputMap` lets game code bind multiple keys to action names. `Scene.Scheduler.Schedule(seconds, callback, repeat: true)` schedules callbacks; keep its returned handle to cancel a timer.

## Save scenes and prefabs

Register each game object type with an `ObjectRegistry` factory. `SceneSerializer.Save` and `SceneSerializer.Load` persist scene structure as versioned JSON. Implement `ISceneSerializable` to persist custom object state. `Prefab` saves one registered object definition and creates configured instances in a scene.

Use `SceneSerializer.LoadInto(Scene, stream, registry)` to add saved objects to a live scene. It keeps existing objects and applies the saved camera state when the document contains one.

## Build a menu

The screen-space canvas is available as `Scene.UI`. A vertical panel can center and size its children automatically:

```csharp
var menu = Scene.UI.Root.Add(new UiPanel
{
    Width = 360,
    Height = 220,
    Anchor = UiAnchor.Center,
    LayoutMode = UiLayoutMode.Vertical,
    Padding = new(20),
    Spacing = 12
});

menu.Add(new UiLabel { Text = "New Game", HorizontalAlignment = UiAlignment.Stretch });
var start = menu.Add(new UiButton { Text = "Start", Height = 44, HorizontalAlignment = UiAlignment.Stretch });
start.Clicked += () => menu.IsVisible = false;
```

Buttons support pointer input, Tab/arrow focus navigation, and Enter/Space activation. See the full [UI API guide](API/UI.md) and the sample menu.

See `samples/Sample/Program.cs` for a complete minimal game.

For body setup, contacts, and world queries, see [Physics and tilemaps](API/PHYSICS_TILEMAPS.md). The same guide covers tile set definitions and loading map JSON.

For sound and music playback, animated sprites, keyframe tracks, and easing, see [Audio and animation](API/AUDIO_ANIMATION.md).

For virtual resolutions, pixel snapping, cameras, shaders, and lighting, see [Rendering](API/RENDERING.md).

For pathfinding, steering, state machines, and behavior trees, see [AI and navigation](API/AI_NAVIGATION.md).

For a local multiplayer example, see [Networking](API/NETWORKING.md).

For authored camera sequences and screen fades, see [Cinematics](API/CINEMATICS.md).

For project templates and publishing, see [Platform and tooling](API/TOOLING.md).
