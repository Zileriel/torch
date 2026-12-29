# Platform and tooling

## Targets

Torch packages the Raylib native libraries available from Raylib-cs 8.1.0. The supported publish RIDs are `win-x64`, `win-x86`, `linux-x64`, `osx-x64`, and `osx-arm64`. Other RIDs require a compatible native backend package. A supported RID indicates a native library is available for publishing. It does not imply the game has been run on that operating system.

Windows x64 has been built, published, and run locally with the .NET 11 SDK targeting .NET 10. Linux x64 and macOS x64/arm64 framework-dependent outputs have been cross-published from Windows with the matching native libraries. Those platforms still need native window, audio, input, and graphics testing. The CI matrix builds, tests, and smoke-publishes on Windows, Linux, and macOS when run on GitHub Actions. Its results depend on the runner environment.

## Local packages and projects

From the repository root, build local packages into an ignored directory.

~~~powershell
dotnet pack src/Torch/Torch.csproj -c Release -o artifacts/packages
dotnet pack tools/Torch.Tool/Torch.Tool.csproj -c Release -o artifacts/packages
dotnet pack templates/Torch.Templates.csproj -c Release -o artifacts/packages
dotnet tool install Torch.Tool --version 0.1.0 --tool-path artifacts/tools --add-source artifacts/packages
dotnet new install artifacts/packages/Torch.Templates.0.1.0.nupkg
dotnet new torch-game -n MyGame -o artifacts/MyGame
dotnet restore artifacts/MyGame/MyGame.csproj --source ./artifacts/packages --source https://api.nuget.org/v3/index.json
~~~

The engine, tool, and template packages use version 0.1.0. The template references `Torch.Engine` and copies files under `assets/` to build and publish outputs. Keep the local package source available when restoring the game. Install the template in your normal .NET template hive only if you want it available for future projects.

## Publish and validate

The CLI can also run directly from source with `dotnet run --project tools/Torch.Tool --` followed by a command.

~~~powershell
./artifacts/tools/torch doctor
./artifacts/tools/torch publish artifacts/MyGame/MyGame.csproj win-x64 artifacts/MyGame-release
./artifacts/tools/torch doctor artifacts/MyGame-release win-x64
./artifacts/tools/torch assets verify artifacts/MyGame-release/assets
~~~

On Windows use `artifacts/tools/torch.exe` if your shell requires the extension. Publish expects a new or empty output directory. It invokes `dotnet publish` in Release mode, checks the target native library, and builds an asset manifest when the project has an `assets/` directory. Add `--self-contained` to include the .NET runtime. Runtime and host packs must be available to NuGet. Self-contained publishing was not verified locally because the offline package cache lacked the matching host pack. Failed publishes can leave partial output for inspection.

`torch assets build <source> <output>` copies changed files and writes `.torch-assets.json` with SHA-256 hashes. Source and output must be separate directories. Links inside the asset trees are rejected. The pipeline preserves unrelated and stale output files, so use a dedicated distribution directory. Verification checks the files listed in the manifest.

Run `pwsh ./scripts/verify-release.ps1` for the package, template, publish, and asset smoke test. It uses an isolated CLI home and package cache under `artifacts/release-check`. It needs access to NuGet dependencies. Pass `-DependencySource <path-or-feed>` to use a local dependency source.

## Plugins

Implement `Torch.Plugins.ITorchPlugin` and register instances in `GameConfig.Plugins`. Each plugin needs a unique ID. Plugins start in registration order after window and audio initialization and before the game starts. Successfully started plugins stop in reverse order before the scene is disposed, including when a later plugin fails to start. A plugin that fails partway through its own start must clean up its partial work. Registration is explicit and runs trusted game code.

~~~csharp
new Engine(new GameConfig { Plugins = [new MyPlugin()] }).Run(new MyGame());
~~~

## Profiling and editor metadata

Enable `Scene.Profiler.Enabled` to capture a bounded history of frame timings. Engine scopes include fixed update, variable update, and render. Use `using (Scene.Profiler.Measure("AI"))` around game work to add a named scope. Scope times and current-thread allocation counts are inclusive. Frame timings include presentation waits. `LatestFrame` provides the most recent capture and `WriteCsv` exports the retained history.

Annotate public writable properties with `[EditorProperty]` and optionally classes with `[EditorType]` from `Torch.Tooling`. `EditorMetadata.Describe` returns cached descriptors with names, categories, numeric bounds, and typed accessors. Camera and common game-object properties are annotated. These APIs provide metadata for editor tooling. A standalone visual editor remains future work.
