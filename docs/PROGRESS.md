# Progress

## Completed milestone: Phase 1 runtime foundation

Implemented a .NET 10 solution with an engine library and a runnable Tiny Collector sample. The runtime has window configuration, a game loop, capped frame delta, fixed and variable updates, scene and object startup, a single 2D camera, texture load and generated solid textures, sprite and text drawing, keyboard and mouse polling, and cleanup.

The sample moves a player with WASD or arrow keys, follows it with the camera, and tracks collection of randomly placed gems.

## Completed milestone: Phase 2 core architecture

Added hierarchical transforms, subtree scene registration, object lookup and tags, removal and stop lifecycle, a scene-owned texture cache and scheduler, registered factories, versioned scene and prefab JSON, custom object serialization hooks, rebindable keyboard input maps, and instance-scoped structured logging. The sample now moves using named input actions.

## Completed milestone: Phase 3 UI foundation

Added `Scene.UI`, a retained screen-space element tree with absolute anchors, horizontal/vertical/grid layouts, automatic sizing, min/max dimensions, padding, margins, alignment, theme colors, labels, buttons, and progress bars. Pointer events bubble through parents; focus supports keyboard and gamepad D-pad navigation and activation. The sample now has a start/pause menu and collection HUD.

### Verification

`dotnet build Torch.slnx` succeeded with zero warnings and errors. The test project passed all 29 tests, covering scene ownership and lifecycle, hierarchy, persistence, prefab state, scheduling, input mapping, logging, asset path resolution, UI layout, button activation, keyboard focus, pointer routing, and configuration. The native sample window was visually checked: the centered menu opens, Start and Pause transition between menu and HUD, and the sample renders its world objects. A full collection play session was not observed.

### Known limitations

- Scene transitions and object sorting are not available.
- Camera and world-space text are minimal.
- Texture importing and asynchronous loading are not available.
- Input maps bind keyboard keys only.
- Prefabs describe one object at a time.
- UI has no clipping, scrolling, text input, data binding, analog-stick navigation, or screen DPI scaling yet.
- Packaging, editor, physics, audio, and navigation are not present.

## Completed milestone: Phase 4 physics and tilemaps

Added Aether.Physics2D 2.2.0 behind the `Torch.Physics` API. `Scene.Physics` advances after object fixed updates, synchronizes dynamic bodies with transforms, removes bodies with their owners, queues contact notifications until after the backend step, and exposes AABB, raycast, and point queries. Bodies support static, kinematic, and dynamic types with circle and box colliders.

Added `Torch.Tilemaps` with tile sets, color rendering, versioned JSON save/load, and merged horizontal static collision runs. Replaced the collector with Torch Explorer, a top-down gem hunt using a loaded map, walls, sensor contacts, and the retained menu/HUD.

### Verification

The engine and sample built with zero warnings and errors. The test suite passed all 32 tests, including physics contacts and queries and tilemap persistence/collision. The sample opened in a native window and showed the Explorer menu, map, player, gems, and HUD. The sample's Start button was exercised. The default sample output was locked by the already running Phase 3 sample, so the Phase 4 sample was built to an isolated output directory for this verification.

## Completed milestone: Phase 5 isometric support

Added `IsometricProjection` for tile/world conversion and `IsometricTileMap` with versioned JSON, per-cell elevation, projected-depth diamond rendering, pointer picking, and static polygon colliders for solid cells. Added `PhysicsBody.AddPolygon`, walkability and step-limited neighbor access, and a separate `IsometricSample` with keyboard movement and click-to-pick feedback.

### Verification

The solution builds with zero warnings and errors. All 34 tests pass, including projection round trips, elevation persistence, picking, navigable neighbors, and polygon collision. The native sample was visually inspected after the elevation-side rendering adjustment. Clicking the raised center tile updated the HUD to tile `(7, 4)` at elevation 2. The assistant closed the sample window after verification.

## Completed milestone: Phase 6 audio and animation

Added scene-owned audio with effects/music buses, cached sound and music assets, playback controls, and an audio-device lifetime tied to the engine. Added texture regions, animated sprites with named states, float keyframe tracks, and easing functions. The isometric sample now animates its player and triggers a short selection effect through the effects bus. The solution builds cleanly and all 37 tests pass. Native sample startup and rendering were observed. Audible playback was not independently confirmed. The player now has fixed physics rotation to prevent collision-induced sprite spinning.

## Completed milestone: Phase 7 advanced rendering

Added ordered cameras and viewports, render layers, materials and shader uniforms, render targets, world post effects, point lighting with polygon shadows, particle emitters, and render statistics. The frame pipeline supports a logical view resolution, integer scaling, letterboxing, pointer conversion, camera and sprite snapping, and nearest texture sampling. Scene and prefab persistence include render order, and scenes preserve camera settings.

The rendering lab demonstrates the virtual view, inset camera, lights, shadows, shader, and particle bursts. Its native window was inspected on Windows. The solution builds cleanly and the automated suite passes. GPU performance and other desktop platforms have not been measured. Phase 8 is next.

## Completed milestone: Phase 8 advanced UI

Added scrolling and clipping, virtual lists, wrapping and dock layouts, tabs, dialogs, popups, windows, tree views, color pickers, text fields, sliders, dropdowns, checkboxes, and radio groups. UI supports inherited themes, scaling, tooltips, bindings, opacity and position animations, and world canvases. Input includes spatial focus navigation, gamepad stick and D-pad navigation, text selection and clipboard editing.

The interface lab demonstrates bindings, a virtual inventory, a tree, a modal dialog, and a world control. The native window was inspected on Windows. The solution builds without warnings and all 54 tests pass. Operating system accessibility bridges and world canvas rotation and scale remain future work.

## Completed milestone: Phase 9 AI and navigation

Added A* graph search, weighted grids, isometric navigation, convex navigation meshes, line of sight, steering, waypoint following, state machines, behavior trees, blackboards, and route visualization. The navigation lab uses these systems for a guard that patrols and chases the player.

The solution builds without warnings and all 64 tests pass. The native navigation lab opened and displayed a patrol route on Windows. The full chase interaction was not observed manually. Phase 10 is next.

## Completed milestone: Phase 10 networking

Added an optional transport interface, TCP/UDP socket transport, bounded queues, connection events, versioned JSON messages, game-thread session dispatch, wrapping sequence comparison, and snapshot interpolation. The network arena demonstrates an authoritative server and clients exchanging input and snapshots.

The solution builds without warnings and all 68 tests pass, including loopback TCP/UDP and typed session tests. Windows sample windows displayed a connected client and two players. The verification windows were closed afterward. Internet security, NAT traversal, clock synchronization, and prediction remain application or future transport work. Phase 11 is next.

## Completed milestone: Phase 11 cinematics and sequencing

Added typed property tracks, easing, timeline cues, playback controls, sequential cutscenes, skip behavior, JSON timeline assets and bindings, camera transitions, screen fades, and named post-processing passes.

The solution builds without warnings and all 75 tests pass. The Windows cinematic lab displayed the authored camera sequence and post-processing effect. The final skip control was covered by automated tests. Phase 12 is next.

## Completed milestone: Phase 12 platform and tooling

Added local NuGet packages, a game template, a publishing CLI, hash-based asset builds and verification, explicit plugins, frame profiling, editor metadata, and a desktop CI matrix.

The solution builds without warnings and all 80 tests pass on Windows. The release smoke script installed the packages, generated and published a game, verified its native library and asset manifest, and the published Windows game displayed its profiler HUD. Linux x64 and macOS x64/arm64 framework-dependent outputs were cross-published with matching native libraries and without app hosts. Native execution on those platforms and CI results remain unverified.
