# Context for the next contributor

Torch started from a repository containing only a short README and license. The solution now has `src/Torch` and `samples/Sample`; the implementation is at Phase 1. Read the README, roadmap, architecture, progress, and decisions before changing the runtime.

The target is .NET 10. The window/render/input implementation uses Raylib-cs 8.1.0. The sample is a small keyboard-controlled collector. Public API types live in the `Torch` namespace and should not expose raylib types. Phase 1 is complete.

The solution builds with zero warnings and errors, and all six tests pass. The native sample window opened and initialized graphics; a full play session was not observed. Add automated tests for timing and lifecycle as part of Phase 2 work.

Texture instances are explicitly disposed by the game. Keep them alive until the scene stops drawing. Scene is flat and has no removal API yet; do not assume hierarchy, UI, physics, or asset caching exists.
