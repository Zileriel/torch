<h1 align="center">
  <img src="docs/torch-logo.svg" width="96" height="96" alt="Torch logo">
  <br>
  Torch
</h1>

<p align="center">A 2D game engine written in C# with a desktop editor for Windows.</p>

<p align="center">
  <a href="https://github.com/Zileriel/torch/releases/latest/download/TorchStudio-win-x64.zip"><strong>Download Torch Studio for Windows x64</strong></a>
  · <a href="https://github.com/Zileriel/torch/releases">All releases</a>
  · <a href="docs/TORCH_STUDIO.md">Studio guide</a>
</p>

[![Garden open in Torch Studio with a pixel art scene, resource tree and camera inspector](docs/screenshots/scene.png)](docs/screenshots/scene.png)

| Sprite editor | Object editor | C# editor |
| :---: | :---: | :---: |
| [![Scout sprite with pixel tools, palette and layers](docs/screenshots/sprite.png)](docs/screenshots/sprite.png) | [![Scout object with a sprite reference, children, events and variables](docs/screenshots/object.png)](docs/screenshots/object.png) | [![Explorer script with completion, definition and diagnostics controls](docs/screenshots/code.png)](docs/screenshots/code.png) |

Torch is in early development. Its runtime provides a desktop window, variable and fixed updates, hierarchical game objects, scenes, textures, sprites, a 2D camera, input maps, scheduled timers, scene persistence, diagnostics, retained screen-space UI, 2D physics, and tilemaps.

## Requirements

- .NET 10 SDK
- Windows, Linux, or macOS desktop for the sample window

Torch uses [Raylib-cs](https://www.nuget.org/packages/Raylib-cs) for its window and rendering implementation and [Aether.Physics2D](https://www.nuget.org/packages/Aether.Physics2D) for managed 2D physics. Game code uses Torch types and does not call either backend directly.

## Build and run

### Torch Studio

The Windows desktop editor includes a scene viewport, inspector, dockable
workspace, asset browser, authoring tools, C# services and runtime inspection.
Run `dotnet run --project tools/Torch.Studio` or publish it with
`./scripts/publish-editor.ps1`. See [Torch Studio](docs/TORCH_STUDIO.md).

```powershell
dotnet build Torch.slnx
dotnet run --project samples/Sample
dotnet run --project samples/IsometricSample
dotnet run --project samples/RenderingSample
dotnet run --project samples/UiSample
dotnet run --project samples/AiSample
dotnet run --project samples/NetworkSample -- server 7777
dotnet run --project samples/CinematicSample
```

The first command runs Torch Explorer: click **Start exploring**, then use WASD or arrow keys to collect four gold gems. The isometric sample uses the same keys to move and the mouse to pick tiles. Close the window or press Escape to exit.

## Quick start

```csharp
using System.Numerics;
using Torch;

new Engine(new GameConfig { Title = "My Game" }).Run(new MyGame());

sealed class MyGame : Game
{
    private Texture image = null!;

    protected override void OnStart()
    {
        image = Texture.Solid(32, 32, Color.Gold);
        Scene.Add(new Sprite(image) { Position = new Vector2(100, 100) });
        Scene.Camera.Zoom = 1.5f;
    }

    protected override void OnStop() => image.Dispose();
}
```

The game owns textures it creates and should dispose them in `OnStop`. For files, `Scene.Assets.LoadTexture("player.png")` resolves under `GameConfig.AssetDirectory`, caches by full path, and releases cached textures when the scene ends.

## Structured objects

Register object factories to save and load scenes or create reusable prefabs:

```csharp
var types = new ObjectRegistry();
types.Register("actor", () => new Actor());

var prefab = new Prefab(types, "actor") { Name = "enemy" };
var enemy = prefab.Instantiate(Scene);
```

Implement `ISceneSerializable` on game objects that need to save custom state. The registered factory provides dependencies such as textures when loading.

## UI

Add controls to screen-space and world-space canvases. Torch includes layout panels, virtual lists, text fields, sliders, dialogs, bindings, and transitions. See [UI API](docs/API/UI.md).

## Documentation

- [Getting started](docs/GETTING_STARTED.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Roadmap](ROADMAP.md)
- [Progress and current limitations](docs/PROGRESS.md)
- [Decisions](docs/DECISIONS.md)
- [Continuation context](docs/CONTEXT.md)
- [Rendering and pixel art](docs/API/RENDERING.md)
- [AI and navigation](docs/API/AI_NAVIGATION.md)
- [Networking](docs/API/NETWORKING.md)
- [Cinematics](docs/API/CINEMATICS.md)
- [Platform and tooling](docs/API/TOOLING.md)

## Status

The engine and Windows Torch Studio are implemented. Windows x64 publishing
and execution are verified. Linux and macOS native execution remains to be
verified. See the roadmap and Studio documentation for current limitations.
