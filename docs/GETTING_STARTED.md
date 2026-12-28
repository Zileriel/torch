# Getting started

## Run the sample

Install the .NET 10 SDK, then from the repository root:

```powershell
dotnet restore Torch.slnx
dotnet run --project samples/Sample
```

The sample opens a desktop window. Move the blue square with WASD or arrow keys and collect the gold squares. Escape or the window close button exits.

## Make a game

Create a console project targeting `net10.0` and reference `src/Torch/Torch.csproj`. Derive from `Game`, create objects in `OnStart`, and start the engine with a `GameConfig`:

```csharp
new Engine(new GameConfig { Title = "My Game", Width = 1280, Height = 720 })
    .Run(new MyGame());
```

Add game objects to `Scene`. Override `OnUpdate(float deltaTime)` for frame-based behavior or `OnFixedUpdate(float deltaTime)` for fixed-step simulation. Textures are disposable and must stay alive while sprites use them.

See `samples/Sample/Program.cs` for a complete minimal game.
