# API reference

The public API is currently documented through XML generated from source and the examples in [Getting started](../GETTING_STARTED.md). Build the engine with documentation generation enabled before adding a published API site.

Core types:

- `Engine` starts the configured desktop game loop.
- `Game` provides startup and shutdown hooks.
- `Scene` owns game objects and a camera.
- `GameObject` provides update and draw lifecycle hooks.
- `Sprite`, `Text`, and `Texture` provide the initial rendering surface.
- `Input` polls the initial keyboard and mouse controls.
- `InputMap` maps action names to rebindable keyboard keys.
- `Transform` composes local and parent transforms.
- `AssetCache` owns scene-scoped texture cache entries.
- `Scheduler` manages cancellable one-shot and repeating timers.
- `ObjectRegistry`, `SceneSerializer`, and `Prefab` provide factory-based JSON persistence.
- `ISceneSerializable` adds custom object state to scene and prefab data.
- `Logger` emits structured diagnostic entries.
- See [UI API](UI.md) for layouts, controls, input, and themes.
- See [Physics and tilemaps](PHYSICS_TILEMAPS.md) for bodies, collision queries, tile sets, and JSON map data.
- See [Audio and animation](AUDIO_ANIMATION.md) for buses, playback, sprite states, keyframes, and easing.
- See [Rendering](RENDERING.md) for view resolution, cameras, materials, lighting, particles, and diagnostics.
- See [AI and navigation](AI_NAVIGATION.md) for pathfinding, steering, state machines, and behavior trees.
- See [Networking](NETWORKING.md) for transports, sessions, messages, and synchronization.
- See [Cinematics](CINEMATICS.md) for timelines, cutscenes, transitions, and post-processing.
- See [Platform and tooling](TOOLING.md) for publishing, plugins, profiling, and editor metadata.
