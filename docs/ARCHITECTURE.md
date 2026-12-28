# Architecture

## Runtime shape

`Engine` owns the native window and frame loop. It creates one `Scene` for a run, invokes the game's start hook, advances fixed updates from an accumulator, runs variable updates, and draws the scene. The native window is closed in a `finally` path.

`Game` is the entry point for game-specific startup and shutdown. It receives the active scene during `OnStart`. A scene owns its game-object membership and camera. Objects can be added during startup or later; additions to a started scene start immediately. Scene update passes use snapshots so objects can be added while updating.

`GameObject` exposes start, fixed update, variable update, draw, and disposal hooks. `Sprite` and `Text` are initial built-in objects. `Sprite` references a separately owned `Texture`; games dispose textures they create after the scene has stopped using them.

## Rendering and platform boundary

Raylib-cs supplies the native window, input polling, 2D drawing, texture upload, and native texture cleanup. Its types stay inside the engine assembly. Torch exposes `Vector2`, `Color`, `Texture`, `Camera`, and its own input enums. Rendering is immediate inside each object draw hook; batching, materials, targets, and backend abstraction are future work.

The initial `Camera` is a single 2D view with position and zoom. It wraps the scene draw pass. Text is currently drawn in that world pass, so a HUD that should stay fixed on screen must offset itself as the camera moves.

## Timing

Frame delta is capped at 0.25 seconds to avoid a long catch-up after a stall. Fixed updates consume accumulated time at `GameConfig.FixedStep`; variable updates run once per rendered frame. The target frame rate is a presentation setting, not a simulation guarantee.

## Current boundaries

- One active scene and one camera per engine run.
- Scene membership is flat; hierarchical transforms and removal are not implemented yet.
- Text uses the backend default font and is drawn in world space.
- Texture loading is synchronous and textures are explicitly owned by game code.
- Raylib is a replaceable implementation detail in the assembly boundary, but only that backend is implemented today.
