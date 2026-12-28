# Decisions

## 2026-12-28 — Use Raylib-cs for the initial desktop backend

Raylib-cs provides a small C# surface for window creation, drawing, textures, and input, allowing Torch to focus on its game-facing API. Version 8.1.0 targets .NET 10 and bundles native desktop runtimes. Raylib types are confined to the engine implementation. The backend can be replaced if later requirements show a need for a different rendering architecture.

## 2026-12-28 — Start with a simple object model

The initial scene uses a flat list of `GameObject` instances with focused lifecycle hooks. This makes the first playable game straightforward and leaves hierarchy, component composition, and serialization for Phase 2 when sample needs can guide them.

## 2026-12-28 — Use System.Numerics for vectors

`Vector2` is already available in .NET and provides the operations needed by the first camera and movement examples without a Torch-specific duplicate type.
