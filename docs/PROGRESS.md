# Progress

## Completed milestone: Phase 1 runtime foundation

Implemented a .NET 10 solution with an engine library and a runnable Tiny Collector sample. The runtime has window configuration, a game loop, capped frame delta, fixed and variable updates, scene and object startup, a single 2D camera, texture load and generated solid textures, sprite and text drawing, keyboard and mouse polling, and cleanup.

The sample moves a player with WASD or arrow keys, follows it with the camera, and tracks collection of randomly placed gems.

## Completed milestone: Phase 2 core architecture

Added hierarchical transforms, subtree scene registration, object lookup and tags, removal and stop lifecycle, a scene-owned texture cache and scheduler, registered factories, versioned scene and prefab JSON, custom object serialization hooks, rebindable keyboard input maps, and instance-scoped structured logging. The sample now moves using named input actions.

### Verification

`dotnet build Torch.slnx` succeeded with zero warnings and errors. The test project passed all 21 tests, covering scene ownership and lifecycle, hierarchy, persistence, prefab state, scheduling, input mapping, logging, asset path resolution, and configuration. The sample opened a native desktop window and initialized raylib's graphics backend; it was stopped after startup, so a full interactive play session was not observed.

### Known limitations

- Scene transitions and object sorting are not available.
- Camera and world-space text are minimal.
- Texture importing and asynchronous loading are not available.
- Input maps bind keyboard keys only.
- Prefabs describe one object at a time.
- Packaging, editor, physics, audio, and navigation are not present.

## Next

Start Phase 3 with retained-mode UI, layout, focus, input routing, and a sample menu/HUD.
