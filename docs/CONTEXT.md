# Context for the next contributor

Torch started from a repository containing only a short README and license. The solution now has `src/Torch` organized by subsystem, `samples/Sample`, `samples/IsometricSample`, and `tests/Torch.Tests`; Phases 1 through 5 are complete. Read the README, roadmap, architecture, progress, and decisions before changing the runtime.

The target is .NET 10. The window/render/input implementation uses Raylib-cs 8.1.0. The main sample is a keyboard-controlled top-down gem hunt; `IsometricSample` demonstrates elevated isometric rendering, physics, and picking. Public API types live in the `Torch` namespace and should not expose raylib types. Phase 5 is complete.

The solution builds with zero warnings and errors, and all 34 tests pass. Phase 4 is committed as `6826f7b`. Phase 5 is verified in a native window, including click selection of an elevated tile; the assistant closed the demo after checking it.

Caller-created textures are explicitly disposed by the game; cached file textures are owned by `Scene.Assets`. Keep textures alive until the scene stops drawing. Scene transforms are hierarchical while update order is flat. Serialization uses registered factories and optional `ISceneSerializable` custom state. `Scene.UI` is screen-space and supports panels, labels, buttons, progress bars, layout, themes, keyboard/gamepad D-pad focus, and pointer input. `Scene.Physics` wraps Aether.Physics2D; contact callbacks are queued until after stepping so game code can safely change bodies. `TileMap` loads versioned JSON and builds horizontal collision runs. `IsometricTileMap` adds elevation-aware rendering, picking, and diamond collision. UI clipping, scrolling, text input, and audio are not implemented.
