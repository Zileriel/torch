# Context for the next contributor

Torch started from a repository containing only a short README and license. The solution now has `src/Torch` organized by subsystem, `samples/Sample`, and `tests/Torch.Tests`; Phases 1 through 3 are complete. Read the README, roadmap, architecture, progress, and decisions before changing the runtime.

The target is .NET 10. The window/render/input implementation uses Raylib-cs 8.1.0. The sample is a small keyboard-controlled collector. Public API types live in the `Torch` namespace and should not expose raylib types. Phase 1 is complete.

The solution builds with zero warnings and errors, and all 29 tests pass. The sample's menu and Start/Pause transitions were visually checked in a native window. A full collection session was not observed. Continue with Phase 4 physics and tilemaps.

Caller-created textures are explicitly disposed by the game; cached file textures are owned by `Scene.Assets`. Keep textures alive until the scene stops drawing. Scene transforms are hierarchical while update order is flat. Serialization uses registered factories and optional `ISceneSerializable` custom state. `Scene.UI` is screen-space and supports panels, labels, buttons, progress bars, layout, themes, keyboard/gamepad D-pad focus, and pointer input. Clipping, scrolling, and text input are not implemented. Physics and audio do not exist yet.
