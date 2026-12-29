# Context for the next contributor

Torch started from a repository containing only a short README and license. The solution has `src/Torch` organized by subsystem, seven samples under `samples/`, and `tests/Torch.Tests`. Phases 1 through 12 are complete. Read the README, roadmap, architecture, progress, and decisions before changing the runtime.

The target is .NET 10. The window/render/input implementation uses Raylib-cs 8.1.0. The main sample is a keyboard-controlled top-down gem hunt. `IsometricSample` demonstrates elevated isometric rendering, physics, picking, animation, and audio. `RenderingSample` demonstrates pixel art presentation, cameras, lighting, shadows, particles, and shader effects. Public API types should not expose raylib types.

The solution builds with zero warnings and errors and all 80 tests pass. The network arena uses optional TCP/UDP sessions and snapshot interpolation. The navigation lab demonstrates patrol and chase logic. Its patrol route was visually inspected on Windows. Audible playback was not independently confirmed.

Caller-created textures are explicitly disposed by the game. Cached file textures are owned by `Scene.Assets`. Keep textures alive until the scene stops drawing. Scene transforms are hierarchical while update order is flat. Serialization uses registered factories and optional `ISceneSerializable` custom state. `Scene.UI` supports screen-space controls, layout, bindings, themes, focus, and pointer input. `WorldCanvas` provides world-space UI. `Scene.Physics` wraps Aether.Physics2D. Contact callbacks are queued until after stepping so game code can safely change bodies. `TileMap` loads versioned JSON and builds horizontal collision runs. `IsometricTileMap` adds elevation-aware rendering, picking, and diamond collision. `Scene.Audio` owns sound/music assets and master/effects/music buses.

Cinematics are available through Scene.Cinematics. The lab demonstrates JSON timeline bindings, camera movement, fades, and post-processing. See [Cinematics](API/CINEMATICS.md). The local release smoke test passed on Windows. Linux and macOS native execution remains unverified.


Platform tools live in tools/Torch.Tool, templates in templates, and release verification in scripts/verify-release.ps1. See [Platform and tooling](API/TOOLING.md).
