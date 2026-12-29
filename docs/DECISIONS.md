# Decisions

## 2026-12-28 — Treat pixel art as a first-class rendering target

Torch's rendering roadmap must support crisp pixel-art games through nearest-neighbor sampling, integer scaling and letterboxing, configurable virtual resolutions, and pixel snapping for camera and sprite placement. These should be exposed as Torch-level options and verified in a sample so projects can choose a stable pixel grid without writing backend-specific rendering code. See the cross-cutting goal in the roadmap.

## 2026-12-28 — Use Raylib-cs for the initial desktop backend

Raylib-cs provides a small C# surface for window creation, drawing, textures, and input, allowing Torch to focus on its game-facing API. Version 8.1.0 targets .NET 10 and bundles native desktop runtimes. Raylib types are confined to the engine implementation. The backend can be replaced if later requirements show a need for a different rendering architecture.

## 2026-12-28 — Start with a simple object model

The initial scene uses a flat list of `GameObject` instances with focused lifecycle hooks. This makes the first playable game straightforward and leaves hierarchy, component composition, and serialization for Phase 2 when sample needs can guide them.

## 2026-12-28 — Use System.Numerics for vectors

`Vector2` is already available in .NET and provides the operations needed by the first camera and movement examples without a Torch-specific duplicate type.

## 2026-12-28 — Use registered factories for scene and prefab loading

JSON stores stable object type IDs and base object state. `ObjectRegistry` invokes game-provided factories during load so dependencies such as textures and services remain under application control. `ISceneSerializable` handles custom state without requiring a global type registry or reflection-based construction.

## 2026-12-28 — Keep diagnostics and scheduling instance-scoped

Each scene owns its scheduler and asset cache. The engine exposes an instance logger with structured events. These APIs avoid hidden process-wide state and make scene cleanup predictable.

## 2026-12-28 — Keep the UI as a screen-space scene service

The initial UI canvas is owned by `Scene` and rendered after the world camera ends. This keeps menu and HUD coordinates independent from world transforms while preserving the existing game-object loop. Clipping, scrolling, world-space UI, and advanced styling remain later extensions.
