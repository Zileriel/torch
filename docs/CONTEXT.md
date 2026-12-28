# Context for the next contributor

Torch started from a repository containing only a short README and license. The solution now has `src/Torch` organized by subsystem, `samples/Sample`, and `tests/Torch.Tests`; Phases 1 through 4 are complete. Read the README, roadmap, architecture, progress, and decisions before changing the runtime.

The target is .NET 10. The window/render/input implementation uses Raylib-cs 8.1.0. The sample is a keyboard-controlled top-down gem hunt. Public API types live in the `Torch` namespace and should not expose raylib types. Phase 4 is complete.

The engine and sample build with zero warnings and errors, and all 32 tests pass. The Phase 4 sample has been launched in a native window; its menu, map, and HUD render. The Phase 3 sample process may still lock the default sample output, so an isolated output directory was used to build the Phase 4 sample.

Caller-created textures are explicitly disposed by the game; cached file textures are owned by `Scene.Assets`. Keep textures alive until the scene stops drawing. Scene transforms are hierarchical while update order is flat. Serialization uses registered factories and optional `ISceneSerializable` custom state. `Scene.UI` is screen-space and supports panels, labels, buttons, progress bars, layout, themes, keyboard/gamepad D-pad focus, and pointer input. `Scene.Physics` wraps Aether.Physics2D; contact callbacks are queued until after stepping so game code can safely change bodies. `TileMap` loads versioned JSON and builds horizontal collision runs. UI clipping, scrolling, text input, and audio are not implemented.
