# Roadmap

This is the authoritative plan. A phase is complete only when its completion criteria work in a sample, not when API types merely exist.

## Cross-cutting goal — Pixel art support

Torch should be optimized for pixel art games as well as general 2D games. Rendering work across the roadmap must preserve crisp pixel edges and provide predictable pixel placement. This includes nearest-neighbor texture sampling, integer pixel-perfect scaling with letterboxing, configurable virtual/view resolutions, pixel snapping for sprites and camera movement, and resize behavior that preserves the chosen presentation. These features should be available through Torch APIs and demonstrated in a sample; games should not need backend-specific code to get stable pixel-art rendering.

## Phase 1 — Minimal playable engine (complete)

Provide window creation, main loop, delta time, fixed updates, texture loading and creation, sprite rendering, basic transforms, camera, keyboard and mouse input, scene lifecycle, game objects, configuration, cleanup, and a small playable game.

Completion: a developer can build and run a game using Torch. The sample demonstrates a moving player, camera tracking, rendered textures, and collection gameplay. Build, automated tests, and native window startup have been verified.

## Phase 2 — Core engine architecture (complete)

Improve scene and object architecture, hierarchical transforms, asset management and caching, serialization, prefabs, input actions, timers, scheduling, diagnostics, and automated tests.

Completion: a small structured game works without major workarounds. The runtime now provides these foundations, and the sample uses named input actions. Scene and prefab persistence include object identity, transforms, tags, camera state, and optional custom object state.

## Phase 3 — UI foundation (complete)

Build retained-mode UI, layout and input routing, useful controls, and a sample menu and HUD.

Completion: a responsive interface does not require manual rendering and positioning of every element. `Scene.UI` provides nested elements, anchors, padding, margins, sizing constraints, horizontal/vertical/grid layouts, theme colors, pointer event routing, and keyboard focus. The sample includes a responsive start/pause menu and HUD.

## Phase 4 — Physics and tilemaps (complete)

Integrate 2D physics, collision events and queries, tilemap rendering, collision, loading, and a playable example.

Completion: `Scene.Physics` runs fixed-step 2D simulation with body and collider APIs, queued collision notifications, AABB/raycast/point queries, and transform synchronization. `TileMap` renders and loads versioned JSON data and creates merged static collision strips. The sample is a playable top-down gem hunt.

## Phase 5 — Isometric support (complete)

Add projection, isometric tilemaps, elevation and sorting, mouse picking, physics and navigation integration, and an example.

Completion: `IsometricProjection` converts grid and world coordinates; `IsometricTileMap` renders elevation-aware diamonds in projected-depth order, supports JSON persistence and mouse picking, and creates solid polygon fixtures. Walkability and step-limited neighbor queries expose the grid to navigation. A separate sample moves a physics-backed player and displays picked tile coordinates and elevation.

## Phase 6 — Audio and animation (complete)

Add audio playback and buses, sprite and keyframe animation, animation assets, state management, and easing.

Completion: games can combine animated characters, sound, music, and animated UI.

## Phase 7 — Advanced rendering (complete)

Add materials, shaders, render targets, particles, 2D lighting and shadows, post-processing, multiple cameras, and diagnostics.

Completion: visual effects do not require replacing the rendering architecture.

## Phase 8 — Advanced UI (complete)

Add themes, complex layouts, virtualized lists, advanced input, data binding, custom controls, world-space UI, and animations.

Completion: UI supports complex game interfaces and future editor tooling.

## Phase 9 — AI and navigation (complete)

Add pathfinding, navigation graphs, steering, state machines, behavior trees, debugging, and examples.

Completion: common NPC behaviors can use reusable engine systems.

## Phase 10 — Networking (complete)

Add optional transport, connections, serialization, client-server communication, sessions, synchronization, and examples.

Completion: optional TCP/UDP transport, typed sessions, versioned messages, snapshot interpolation, and the network arena sample support a basic multiplayer game.

## Phase 11 — Cinematics and sequencing (complete)

Add timelines, sequencers, camera and property animation, cutscenes, post-processing stacks, and timeline events.

Completion: reusable timeline assets, camera and property tracks, cues, cutscene playback, fades, and post-processing stacks support authored cinematic sequences.

## Phase 12 — Platform and tooling expansion (complete)

Validate supported platforms and add publishing tools, plugins, asset pipeline improvements, profiling, editor metadata, and templates.

Completion: local packages, project templates, publishing and asset tools, plugins, profiling, editor metadata, and a desktop CI matrix support game distribution. Native validation remains outstanding on Linux and macOS.

## Phase 13 — IDE foundation

Status: complete. The scene document, native workspace, viewport and inspector
support version 1 scene files and undoable edits.

Install Impeccable, establish the desktop design system, and ship a native editor shell with a project document model, scene hierarchy, inspector, viewport, undo and persistence.

## Phase 14 — Asset workflow

Status: complete. The browser indexes project files, tracks text references
and tags, previews assets, imports files and watches external changes.

Index project files, search and tag assets, show image previews and dependency references, watch for external changes, and support import.

## Phase 15 — Authoring tools

Status: complete for the documented formats. Tile, timeline, state graph,
UI layout, audio mix, shader and C# editors are integrated into Studio.

Provide tile painting, timeline and state editing, UI layout, shader and audio controls, a script editor and external IDE handoff. Preserve engine JSON and source files.

## Phase 16 — Runtime and delivery

Status: complete. Opt-in runtime inspection, process controls, profiling,
desktop profiles, asset filtering and CLI packaging are available.

Add process-based run and build workflows, runtime telemetry, logs, profiling, build presets and CLI integration. Persist workspace layout and expose schema guidance.

## Phase 17 — Verification and distribution

Status: Windows x64 release publishing and verification are documented in
[Torch Studio](docs/TORCH_STUDIO.md). Native editor support is currently Windows.

Test document operations and workflows, publish a Windows x64 executable, document limitations and verify startup.

## Studio authoring pass

1. Replace the file grid with a resource tree, folder management and contextual inspection. Repair common input controls.
2. Enforce typed scene placement, support tile brushes and integrate sprite and object resources.
3. Improve dedicated editors, verify Windows interaction and ship a portable build.

## Avalonia rebuild

1. Establish the standalone Avalonia project and tested editing rules for snapping, ordering, and scene UI.
2. Build the Dock.Avalonia workspace with resource navigation, inspector, layers, output and Skia scene editing.
3. Add sprite, object, code and supporting editors. Integrate the runtime, project files and recovery paths.
4. Verify interactions and publish the Windows executable. Keep the WPF edition available during migration.

### Avalonia verification

The Windows release workflow now targets Studio. The engine and core suite
passed 98 tests. The isolated Avalonia runner passed 15 checks covering
placement, snapping, UI, ordering, rename, editor navigation, layered
sprite persistence, reference assignment, children, tiles and save conflicts.

Follow-up work includes automatic runtime playback of authored sprite frames,
game-side event dispatch, richer shader previews and migration of legacy
refactoring and overlay tools. Windows x64 is the verified distribution target.
