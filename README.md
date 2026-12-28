# Torch

Torch is an early stage, C# only 2D game engine. The initial runtime provides a desktop window, variable and fixed updates, game objects, scenes, textures, sprites, a 2D camera, and keyboard and mouse input.

## Requirements

- .NET 10 SDK
- Windows, Linux, or macOS desktop for the sample window

Torch uses [Raylib-cs](https://www.nuget.org/packages/Raylib-cs) as its window and rendering implementation. Game code uses Torch types and does not call raylib directly.

## Build and run

```powershell
dotnet build Torch.slnx
dotnet run --project samples/Sample
```

Use WASD or the arrow keys to move the blue player and collect gold squares. Close the window or press Escape to exit.

## Quick start

```csharp
using System.Numerics;
using Torch;

new Engine(new GameConfig { Title = "My Game" }).Run(new MyGame());

sealed class MyGame : Game
{
    protected override void OnStart()
    {
        var image = Texture.Solid(32, 32, Color.Gold);
        var sprite = Scene.Add(new Sprite(image) { Position = new Vector2(100, 100) });
        Scene.Camera.Zoom = 1.5f;
    }
}
```

The game owns textures it creates and should dispose them in `OnStop`. The sample demonstrates this lifetime.

## Documentation

- [Getting started](docs/GETTING_STARTED.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Roadmap](ROADMAP.md)
- [Progress and current limitations](docs/PROGRESS.md)
- [Decisions](docs/DECISIONS.md)
- [Continuation context](docs/CONTEXT.md)

## Status

Phase 1 is implemented as an early desktop prototype. The sample and source build are the verification target. Cross-platform execution, a standalone test suite, asset importing, and the broader roadmap remain future work.
