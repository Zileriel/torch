using System.Diagnostics;
using System.Text.Json;

namespace Torch.Tooling;

/// <summary>Opt-in line protocol for local editor processes. Enable with TORCH_INSPECT=1.</summary>
internal sealed class RuntimeInspection
{
    private readonly object gate = new();
    private volatile bool paused;
    private int steps;
    private long last;
    private long frame;

    public RuntimeInspection()
    {
        _ = Task.Run(async () =>
        {
            string? line;
            while ((line = await Console.In.ReadLineAsync()) is not null)
                lock (gate)
                {
                    if (line == "pause") paused = true;
                    if (line == "resume") { paused = false; steps = 0; }
                    if (line == "step") { paused = true; steps++; }
                }
        });
    }

    public bool Advance()
    {
        lock (gate)
        {
            if (!paused) return true;
            if (steps == 0) return false;
            steps--; return true;
        }
    }

    public void Publish(Scene scene)
    {
        var now = Stopwatch.GetTimestamp();
        if (last != 0 && Stopwatch.GetElapsedTime(last, now).TotalMilliseconds < 100) return;
        last = now;
        Write(new
        {
            kind = "frame", number = ++frame, paused, fps = Raylib_cs.Raylib.GetFPS(),
            milliseconds = scene.Profiler.LatestFrame?.Milliseconds ?? 0,
            scopes = scene.Profiler.LatestFrame?.Samples.Select(s => new { s.Name, s.Milliseconds, s.AllocatedBytes, s.Calls }),
            render = scene.Renderer.Statistics,
            camera = new { x = scene.Camera.Position.X, y = scene.Camera.Position.Y, scene.Camera.Zoom },
            input = new { left = Input.IsDown(Key.A) || Input.IsDown(Key.Left), right = Input.IsDown(Key.D) || Input.IsDown(Key.Right),
                up = Input.IsDown(Key.W) || Input.IsDown(Key.Up), down = Input.IsDown(Key.S) || Input.IsDown(Key.Down) },
            objects = scene.Objects.Select(o => new { o.Name, type = o.GetType().Name, o.Enabled,
                x = o.Transform.Position.X, y = o.Transform.Position.Y, o.Transform.LocalRotation })
        });
    }
    public void Log(LogEntry entry) => Write(new { kind = "log", level = entry.Level.ToString(), entry.Message });
    private void Write(object value)
    {
        lock (gate)
        {
            Console.Out.WriteLine("TORCH_INSPECT " + JsonSerializer.Serialize(value));
            Console.Out.Flush();
        }
    }
}
