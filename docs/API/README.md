# API reference

The public API is currently documented through XML generated from source and the examples in [Getting started](../GETTING_STARTED.md). Build the engine with documentation generation enabled before adding a published API site.

Core types:

- `Engine` starts the configured desktop game loop.
- `Game` provides startup and shutdown hooks.
- `Scene` owns game objects and a camera.
- `GameObject` provides update and draw lifecycle hooks.
- `Sprite`, `Text`, and `Texture` provide the initial rendering surface.
- `Input` polls the initial keyboard and mouse controls.
