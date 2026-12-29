using System.Diagnostics;
using System.Numerics;
using Raylib_cs;

namespace Torch;

public readonly record struct RenderStatistics(long Frame, int Cameras, int Objects, int Lights, int PostPasses, double RenderMilliseconds);

public sealed class Renderer : IDisposable
{
    private readonly Scene scene;
    private readonly List<Material> effects = [];
    private RenderTarget? first;
    private RenderTarget? second;
    private long frame;

    internal Renderer(Scene scene) => this.scene = scene;

    public Lighting Lighting { get; } = new();
    public IList<Material> PostEffects => effects;
    public PostProcessStack PostProcessing { get; } = new();
    public RenderStatistics Statistics { get; private set; }
    public bool ShowDiagnostics { get; set; }

    internal void Draw(int width, int height, PresentationArea area)
    {
        EnsureTargets(width, height);
        var start = Stopwatch.GetTimestamp();
        var cameras = 0;
        var objects = 0;
        var lights = 0;
        first!.Begin();
        Raylib.ClearBackground(new(18, 20, 28, 255));
        RenderTarget.End();
        foreach (var camera in scene.Cameras.Where(item => item.Enabled).OrderBy(item => item.Order))
        {
            first.Begin();
            try
            {
                objects += scene.DrawCamera(camera, width, height);
            }
            finally
            {
                RenderTarget.End();
            }
            cameras++;
            lights += Lighting.Apply(first, camera, camera.GetViewport(width, height), scene.SnapCamera, scene.Objects);
        }
        var current = first;
        var passes = effects.Concat(PostProcessing.Active).ToArray();
        foreach (var effect in passes)
        {
            var output = ReferenceEquals(current, first) ? second! : first;
            output.Begin();
            try
            {
                Raylib.ClearBackground(new(0, 0, 0, 0));
                effect.Begin();
                try
                {
                    current.Draw(Vector2.Zero, new(width, height));
                }
                finally
                {
                    effect.End();
                }
            }
            finally
            {
                RenderTarget.End();
            }
            current = output;
        }
        current.Begin();
        try
        {
            scene.DrawUI(width, height);
            scene.Cinematics.Transition.Draw(width, height);
            if (ShowDiagnostics)
            {
                var text = $"Cameras {Statistics.Cameras}  Objects {Statistics.Objects}  Lights {Statistics.Lights}  Passes {Statistics.PostPasses}\nRender {Statistics.RenderMilliseconds:F2} ms";
                Raylib.DrawText(text, 6, 20, 10, new(230, 235, 245, 255));
            }
        }
        finally
        {
            RenderTarget.End();
        }
        current.Draw(new Vector2(area.X, area.Y), new Vector2(area.Width, area.Height));
        Statistics = new(++frame, cameras, objects, lights, passes.Length, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    private void EnsureTargets(int width, int height)
    {
        if (first?.Width == width && first.Height == height)
            return;
        first?.Dispose();
        second?.Dispose();
        first = new(width, height);
        try
        {
            second = new(width, height);
        }
        catch
        {
            first.Dispose();
            first = null;
            throw;
        }
    }

    public void Dispose()
    {
        first?.Dispose();
        second?.Dispose();
        Lighting.Dispose();
        first = null;
        second = null;
    }
}
