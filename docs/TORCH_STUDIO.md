# Torch Studio

Run `dotnet run --project tools/Torch.Studio` with the .NET 10 SDK or open
`Torch.Studio.exe` from an extracted Windows x64 release. Keep all adjacent files.
The first launch creates Garden under Documents/Torch/Garden if that directory
has no files. The scene, sprites, object definitions, tile set and source files
live there. Use **Project → Show in Explorer** to see the active project.
Pass a project folder as the first argument to open it directly.

## Author a scene

- Open **Project → Scene properties** to edit world size, camera resolution,
  center, zoom and grid spacing independently. Use **F** to frame the scene,
  middle drag to pan and the wheel to zoom. The magnet switches snapping on
  and off independently of grid visibility. Movement snaps the object origin
  in parent coordinates. Tile brushes use their tile size.
- Drag sprites onto Assets, objects onto Instances and tile sets onto Tiles,
  or drop them into the viewport. To paint specific tiles, select a tile set
  and choose an atlas cell in Inspector. Escape exits painting and clears the
  layer filter. Drag rows above or below a sibling to change drawing order.
- In **Layers → UI**, drag Label, Button or Panel into the viewport.
  The scene stores widgets in screen coordinates. UI draws over the world.
  Legacy layout files remain on disk and are omitted from Resources.
- Single-click a resource to inspect it. Double-click to edit. Press **F2**
  and Enter to rename its file. Right-click a category to create a folder.
  Drag resources into folders of the same type. The library stores grouping
  and ordering in `.torch-editor/library.json` so game paths stay stable.
- Drag a sprite onto the Inspector's Sprite field. Drop objects and scripts
  into the object editor's children and events sections. New instances copy
  the definition and instantiate children. Existing instances keep their values.
- Use the sprite editor's frame strip and layer stack to add, duplicate and
  reorder frames or reorder layers. Save the adjacent `.torch-editor/*.frames.json`
  files in version control to retain editable layers, playback settings and
  frames. Use PNG for transparency. Replacing the image externally invalidates
  its previous layer data. Convert BMP to PNG before editing.
- **Ctrl+S** saves the active document. The project watcher refreshes resources
  and reloads a clean scene. Reopen other documents after an external edit.
  Use **File → Save scene as** to preserve conflicting scene edits.

## Code and playback

AvaloniaEdit provides the text view. Use **Ctrl+Space** or type a dot for
Roslyn completion, **F12** for source definitions and **Diagnostics** for
clickable issues. External editor uses the system file association.

**F5** saves and runs the scene. Garden uses the bundled player. It draws the
flattened first frame of sprites. Sprite animation previews run in Studio.
Event bindings are saved as data and require game code to execute them.
For a custom game, put a game project file at the project root and handle
`--scene`. Runtime inspection requires Torch telemetry. Desktop packaging
requires a game project, the .NET SDK and an empty output folder. Configure
the build through `.torch-editor/build-profile.json`.

## Verify and distribute

Run `dotnet test tests/Torch.Tests` and `dotnet run --project tests/Torch.Studio.Tests`.
The second command drives Avalonia in an isolated temporary Garden project.
Pass an existing folder after `--` to capture rendered editor views.

Run `./scripts/publish-editor.ps1` to produce the self-contained Windows x64
folder and ZIP in `artifacts/TorchStudio-desktop`. Use `-OutputRoot` to select
a fresh output location. The [older WPF workspace](STUDIO_WPF.md) remains
in `tools/Torch.Editor` during migration.
