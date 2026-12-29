# Architecture

## Source layout

- `Core/` contains the engine loop, scene, objects, configuration, and transforms.
- `Assets/` contains textures and the scene-owned asset cache.
- `Rendering/` contains cameras, render targets, materials, lighting, particles, and the frame renderer.
- `Input/` contains direct input polling and action maps.
- `Serialization/` contains object registration, scene persistence, and prefabs.
- `Timing/` contains scheduled callbacks.
- `Diagnostics/` contains structured logging.
- `Physics/` provides fixed-step bodies, colliders, events, and scene queries through the managed Aether.Physics2D backend.
- `Tilemaps/` provides color tile definitions and versioned tilemap data with static collision generation.
- `Audio/` provides scene-owned sound/music resources, playback, and volume buses.
- `Animation/` provides sprite frame states, float keyframe tracks, and easing.
- `Navigation/` provides graph search, grids, isometric adapters, convex meshes, and route visualization.
- `AI/` provides steering, state machines, behavior trees, and a typed blackboard.
- `Networking/` provides optional transports, versioned message serialization, game-thread session dispatch, and snapshot buffering.
- `Cinematics/` provides timeline tracks, asset bindings, cutscene playback, camera transitions, and screen fades.

Core runtime types use the `Torch` namespace. Subsystems also expose focused namespaces such as `Torch.Networking`.

## Runtime shape

`Engine` owns the native window and frame loop. It creates one `Scene` for a run, invokes the game's start hook, advances fixed updates from an accumulator, runs variable updates, and draws the scene. The native window is closed in a `finally` path.

`Game` is the entry point for game-specific startup and shutdown. It receives the active scene during `OnStart`. A scene owns its game-object membership and camera. Objects can be added during startup or later; additions to a started scene start immediately. Scene update passes use snapshots so objects can be added while updating.

`GameObject` exposes start, stop, fixed update, variable update, draw, and disposal hooks. It owns a `Transform`, name, enabled state, and tags. `Scene` owns a flat update list plus a parent-child transform tree. Adding any node adds its unattached ancestors and descendants to the scene. Removing a node detaches its children and disposes it; direct object disposal removes it from its scene.

`Sprite` and `Text` are built-in objects. Sprites use the composed world transform; text uses world position and remains upright. A sprite references a separately owned `Texture`. `Scene.Assets` caches disk textures by resolved path and disposes them with the scene. Generated textures remain caller-owned.

`ObjectRegistry` maps stable type IDs to factories. `SceneSerializer` saves object type IDs, base object state, transform hierarchy, tags, and camera state as versioned JSON. `ISceneSerializable` lets game objects save their own JSON state. Factories supply dependencies during loading. `Prefab` is a reusable single-object definition that can be saved as JSON and instantiated through the same registry.

`SceneSerializer.LoadInto` merges saved objects into an existing scene and starts them immediately if that scene has started. It does not remove existing objects.

`Scene.Physics` runs after game-object fixed updates using the engine's fixed delta. Dynamic bodies write position and rotation back to their owner transform; static and kinematic bodies read the transform before stepping. Contact notifications are queued while Aether is locked and dispatched after the step. Bodies are removed when their owners leave the scene. The public API uses `System.Numerics.Vector2` and Torch-owned body, collider, contact, and hit types.

`TileMap` renders its cells in the world pass, loads and saves version 1 JSON, and creates a static physics body when started. Adjacent solid tiles in each row merge into one rectangle collider. Tile maps currently use their position only; rotation, scale, texture atlases, and vertical collider merging are not implemented.

`IsometricProjection` maps grid coordinates to diamond-shaped world positions and reverses the mapping. `IsometricTileMap` stores elevation per cell, draws tiles in projected-depth painter order, supports world-point picking, and creates convex diamond fixtures for solid cells. It shares the regular scene, physics, input, and UI APIs. `GetNavigableNeighbors` exposes cardinal passable cells with an elevation-step limit for navigation systems. Isometric rendering currently uses flat color tiles; atlas regions, animated tiles, actor sorting relative to tile layers, and pathfinding are future work.

`InputMap` maps action names to one or more keyboard keys. The UI focus manager also accepts gamepad D-pad navigation and confirm. `Scene.Scheduler` schedules one-shot and repeating callbacks on variable updates. A repeating callback fires at most once per frame after an overrun. `Logger` emits structured entries through an instance event, so applications can connect their own diagnostics sink.

`Engine` initializes Raylib's audio device with the window and closes it after scene resources are released. `Scene.Audio` caches sound effects and music streams under the scene asset root and owns their lifetime. `AudioBus` values nest under Master; active playback tracks update effective volume as bus settings change. Music streams advance on scene updates. `AudioSource` provides a game-object wrapper for sound effects.

`AnimatedSprite` extends `Sprite` with validated texture regions, named clips, frame timing, loop controls, and state-change events. `FloatKeyframeTrack` samples sorted scalar keyframes using the easing function configured on each segment. Animation frame tints can colorize texture regions without extra textures.

`Pathfinding` searches any `INavigationGraph<T>` with A* or Dijkstra's algorithm. Grids store cell costs and walkability. Isometric navigation reads the map directly. Convex meshes connect polygons through shared edges and return portal waypoints. Steering produces desired velocities and leaves collision resolution to the caller. State machines and behavior trees are independent of scene objects and accept a game-defined context.

## UI

`Scene.UI` is a retained, screen-space canvas drawn after world rendering and outside the scene camera. Its `UiElement` tree owns layout, visibility, enabled state, focus, and pointer routing. Panels support absolute, stack, grid, wrap, and dock layouts. Scroll views clip their content and virtual lists recycle visible rows. Controls use inherited themes and support bindings and transitions.

The canvas lays out against the current scene viewport with an optional UI scale. Focus supports keyboard, D-pad, and left stick navigation. `WorldCanvas` draws a separate canvas in the world pass and routes pointer input through the primary camera. Screen-space UI takes pointer priority. Custom controls can derive from `UiElement` or `UiPanel` and draw through `UiDrawingContext`. See [UI](API/UI.md) for the controls and binding API.

## Rendering and platform boundary

Raylib-cs supplies the native window, input polling, 2D drawing, texture upload, and native texture cleanup. Its types stay inside the engine assembly. `Scene.Renderer` draws each enabled camera into a logical view target in camera order. Each camera clips to its viewport and selects object layers. Objects draw in layer and draw order using optional materials. The renderer applies a light map per camera, runs world post effects through alternating targets, and draws screen-space UI afterward. It presents the result with the configured scale and maps pointer input back to the logical view.

Point lights and polygon shadow casters are scene objects. Lighting builds a map in screen coordinates for each camera. The renderer owns its temporary targets. Applications own shaders and any render targets they create. Texture sampling defaults to nearest. See [Rendering](API/RENDERING.md) for view settings and API examples. Drawing still uses immediate object hooks; a dedicated sprite batch API and an alternate graphics backend remain future work.

## Networking

`NetworkSession` owns an `INetworkTransport` and dispatches polled events on the calling thread. `SocketTransport` runs asynchronous TCP and UDP I/O behind bounded queues. TCP carries framed reliable messages and supplies the token used to associate UDP endpoints. `MessageRegistry` maps explicit IDs and versions to JSON types. Games control simulation, validation, and synchronization policy. See [Networking](API/NETWORKING.md).

## Cinematics

`Scene.Cinematics` advances before variable object updates. The director owns a timeline player and carries remaining time across shots. Typed property bindings apply values to game objects and cameras. The renderer applies named post-processing passes before UI and draws the cinematic overlay afterward. See [Cinematics](API/CINEMATICS.md).

## Platform and tooling

`Torch.Plugins` hosts explicitly registered extensions. `Torch.Tooling` provides game-thread profiling, editor property metadata, platform identifiers, and a hash-based asset pipeline. The standalone Torch.Tool CLI publishes projects using the .NET SDK. See [Platform and tooling](API/TOOLING.md).

## Timing

Frame delta is capped at 0.25 seconds to avoid a long catch-up after a stall. Fixed updates consume accumulated time at `GameConfig.FixedStep`; variable updates run once per rendered frame. The target frame rate is a presentation setting, not a simulation guarantee.

## Current boundaries

- One active scene per engine run supports multiple ordered cameras.
- Scene membership is flat for update order even though transforms are hierarchical. Rendering sorts by layer and draw order.
- Text uses the backend default font and is drawn in world space without rotation or scale.
- World canvas transform rotation and scale are ignored. Operating system accessibility bridges remain future work.
- Texture loading is synchronous and textures are explicitly owned by game code.
- Prefabs describe one object at a time; nested prefab graphs and hot reload are not implemented.
- Scene persistence is versioned JSON, but persistence compatibility across future schema changes is not established yet.
- Input maps currently bind keyboard keys only; mouse and gamepad action bindings are future work.
- Timers advance on rendered frames and do not provide deterministic fixed-step scheduling.
- Physics has box, circle, and polygon fixtures, AABB/raycast/point queries, and collision groups. Joints and editor tooling are not exposed yet.
- Hierarchical non-uniform scale combined with rotation can introduce shear; sprite rendering approximates the resulting matrix because the backend draw API takes position, rotation, and scale.
- Raylib is a replaceable implementation detail in the assembly boundary, but only that backend is implemented today.
