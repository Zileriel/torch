# Torch Studio

Torch Studio is the Windows desktop editor for Torch. Run it from source with
`dotnet run --project tools/Torch.Editor` on Windows with the .NET 10 SDK.
For a distributable, run `./scripts/publish-editor.ps1`. The resulting
`artifacts/TorchStudio-desktop/win-x64/Torch.Editor.exe` uses the adjacent files in
that directory. The script also creates a portable ZIP.

## Workspace

The first launch copies the Courtyard example into the current user's local
application data folder under `TorchStudio/Examples/Courtyard`. Open a project
folder from Project to work on another game. Scene files use the engine's
version 1 scene format. Object edits preserve additional JSON fields. Save,
undo, redo, duplicate, delete, parenting, tags and transform fields are
available in the scene tree and inspector.

The default workspace places the scene tree and inspector on the left,
project assets on the right, and Console, Profiler and Runtime below the
viewport. Open files in the central editor tabs. Press Ctrl+K to search
commands and tools.

Scene trees initially organize root objects by type. Use the folder button
in the tree header to create a named group. The selected root object joins
the new group. Drag root objects onto named groups or use their context
menus to move them. Right-click a group to rename or remove it. Groups
are saved as editor metadata and leave transform parenting unchanged.

Click the scene name in the tree or the cube in the Inspector header to
show scene properties. Scene size uses world units centered on the origin.
Camera resolution uses pixels. For example, 1280 × 720 at zoom 2 shows
640 × 360 world units. The amber outline marks the scene, and the dashed
blue outline marks the camera. The two overlap at matching dimensions.
Scene size is available as `Scene.WorldSize` and does not constrain physics.
The bundled player sizes its render target to the camera viewport. Custom
games must configure a GameConfig.View large enough for their camera viewports.

Use the viewport toolbar for selection, move, rotate and scale. Q, W, E and R
select those tools. Drag with the middle or right mouse button to pan, use the
wheel to zoom, and press F to frame the scene or Shift+F to frame the selection. The View menu provides camera
presets. Grid and snapping can be toggled independently. Drag panel headers
onto another dock slot or right-click a header to move it. Layout is stored
locally and can be reset from View.

The asset browser indexes project files incrementally, searches names and
tags, previews images and scenes, and shows references found in text files.
Import copies files into the project's Assets folder. Tags are stored in
`.torch-editor/tags.json`. External changes are reloaded when the open file
has no local edits. Saving a conflicting file prompts before overwriting it.

## Authoring

Select an asset and press Enter or click its open icon to edit it. Double-click
its name or press F2 to rename, then press Enter to commit or Escape to
cancel. Close the asset's editor before renaming. Studio updates texture and
resource paths in scene, object and tileset JSON. Review paths in code manually.
Right-click a category to create a virtual folder, then drag resources of the
same type into it. These folders live in `.torch-editor/folders.json`.
Scenes open from Project. The asset tree excludes scenes and generic files.

The All view routes drops by resource type. Choose Instances for objects,
Assets for sprites, or Tiles for tilesets to restrict picking and placement.
The sample includes Oak, SupplyBox and a Ground atlas. Select a tileset,
click a tile in its inspector, then drag in the viewport. Right-drag erases.
Release to commit one stroke and press Escape to return to selection.
Dropping a tileset starts with its first tile. Placed objects copy prototype
properties at creation. Sprite textures remain linked to project files.
Custom games must handle the corresponding registered types and state.

- The sprite editor supports zoom, pencil, right-button erasing, Alt sampling,
  hex colors and per-stroke undo. PNG preserves transparency.
- Sound preview uses Windows media codecs. Standard 16-bit PCM WAV files
  also support waveform seeking and export between in and out points.
- Right-click a sprite to create an object or a square-grid tileset.
  Choose the sprite and edit the registered type or tile size in its editor.

- Tile maps use the engine's version 1 tile map JSON. Choose a tile ID and
  paint cells. The JSON tab supports exact edits.
- Timelines expose duration, tracks and keyframes. The JSON tab exposes
  bindings, easing and events.
- State graphs expose named states, initial state and ordered transitions.
  Bind the names and condition predicates with `StateGraphAsset.Compile`.
- UI layouts support labels, buttons and panels. Add elements, drag them,
  or right-click to edit their properties. Load with `UiLayoutAsset` and
  instantiate into a Torch UI canvas.
- Audio mixer files expose bus levels, mute and parent settings.
  `AudioMixAsset.Apply` returns the buses for playback.
- C# and shader files have syntax highlighting and an external IDE handoff.
  C# supports Ctrl+Space completion, F12 definition navigation, Ctrl+Shift+R
  symbol rename and diagnostics. Open buffers participate in the Roslyn
  workspace. External IDE edits are watched and reconciled on disk.

The editor's 2D preview renders its built-in shape and Courtyard artwork.
Set an object's `state.texture` to a project-relative image path and
`state.size` to its display dimensions to preview a sprite.
Custom game rendering requires a game-specific preview integration. Overlay
views show editor bounds and illustrative diagnostics for this preview.
The C# workspace combines project source files and available assemblies; it
does not yet evaluate every MSBuild configuration or source generator.
Use an external IDE for those project-specific features.

## Runtime inspection

Set `GameConfig.EnableEditorInspection = true` in a game to opt in. When
`TORCH_INSPECT=1`, the engine writes `TORCH_INSPECT ` JSON messages to
standard output and accepts `pause`, `resume` and `step` on standard input.
Studio launches a project with `dotnet run --project <project> -- --scene <scene>`.
The game must interpret the scene argument and load its registered object types.
The bundled Courtyard preview is runnable directly through Torch. Runtime
inspection displays objects, input, CPU frame timings and logs.

## Desktop builds

Choose Build, select a C# project and configure the target, self-contained
setting, stripping and shader variants. The profile is saved under
`.torch-editor/build-profile.json`. Packaging requires the .NET SDK.
The same workflow is available in CI through the Torch tool

```powershell
dotnet run --project tools/Torch.Tool -- package samples/Sample/Sample.csproj docs/examples/desktop.build.json artifacts/sample-package
```

The output directory must be empty. Assets under the project's `assets`
directory are copied into a hash-verified bundle. Files with `.editor.` in
their name and `.editor` directories are excluded when stripping is enabled.
Directories under `variants/<name>` are included only for selected names.
The profile is written alongside the published game as `torch-build.json`.
Supported target identifiers come from `TorchPlatforms`. Native execution
must be validated on each target operating system.

## Design

The project-local Impeccable skill is installed under
`.agents/skills/impeccable`. The desktop interface uses compact system
typography, charcoal surfaces, subtle dividers and ember accents for
selection and primary actions. The Torch logo comes from the supplied
[Figma node](https://www.figma.com/design/qKvStpmK4Zyo0l6GvAnsQa/Untitled?node-id=14-8).
