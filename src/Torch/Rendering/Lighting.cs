using System.Numerics;
using Raylib_cs;

namespace Torch;

public sealed class Lighting : IDisposable
{
    private RenderTarget? map;
    private RenderTarget? light;

    public bool Enabled { get; set; }
    public Color Ambient { get; set; } = new(70, 70, 85);

    internal int Apply(RenderTarget destination, Camera camera, Viewport viewport, bool snap, IReadOnlyList<GameObject> objects)
    {
        if (!Enabled)
            return 0;
        EnsureTargets(viewport.Width, viewport.Height);
        var localView = new Viewport(0, 0, viewport.Width, viewport.Height);
        map!.Begin();
        Raylib.ClearBackground(new Raylib_cs.Color(Ambient.R, Ambient.G, Ambient.B, (byte)255));
        RenderTarget.End();
        var count = 0;
        foreach (var source in objects.OfType<Light2D>().Where(item => item.Enabled && item.Intensity > 0 &&
                     (camera.LayerMask & (1u << item.RenderLayer)) != 0))
        {
            var center = camera.WorldToScreen(source.Transform.Position, localView, snap);
            var radius = source.Radius * camera.Zoom;
            light!.Begin();
            Raylib.ClearBackground(new(0, 0, 0, 255));
            var color = source.Color;
            Raylib.DrawCircleGradient(center, radius, new Raylib_cs.Color((byte)(color.R * source.Intensity),
                (byte)(color.G * source.Intensity), (byte)(color.B * source.Intensity), (byte)255), new(0, 0, 0, 255));
            if (source.CastShadows)
                foreach (var caster in objects.OfType<ShadowCaster>().Where(item => item.Enabled &&
                             (camera.LayerMask & (1u << item.RenderLayer)) != 0))
                    DrawShadows(caster, center, radius, camera, localView, snap);
            RenderTarget.End();
            map.Begin();
            Raylib.BeginBlendMode(BlendMode.Additive);
            light.Draw(Vector2.Zero, new Vector2(viewport.Width, viewport.Height));
            Raylib.EndBlendMode();
            RenderTarget.End();
            count++;
        }
        destination.Begin();
        Raylib.BeginBlendMode(BlendMode.Multiplied);
        map.Draw(new Vector2(viewport.X, viewport.Y), new Vector2(viewport.Width, viewport.Height));
        Raylib.EndBlendMode();
        RenderTarget.End();
        return count;
    }

    private static void DrawShadows(ShadowCaster caster, Vector2 center, float radius, Camera camera, Viewport view, bool snap)
    {
        var points = caster.Vertices.Select(point => camera.WorldToScreen(Vector2.Transform(point, caster.Transform.WorldMatrix), view, snap)).ToArray();
        for (var i = 0; i < points.Length; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Length];
            var da = a - center;
            var db = b - center;
            if (da.LengthSquared() < 0.001f || db.LengthSquared() < 0.001f)
                continue;
            var farA = a + Vector2.Normalize(da) * (radius * 2);
            var farB = b + Vector2.Normalize(db) * (radius * 2);
            var black = new Raylib_cs.Color(0, 0, 0, 255);
            Raylib.DrawTriangle(a, b, farB, black);
            Raylib.DrawTriangle(a, farB, farA, black);
            Raylib.DrawTriangle(b, a, farB, black);
            Raylib.DrawTriangle(farB, farA, a, black);
        }
    }

    private void EnsureTargets(int width, int height)
    {
        if (map?.Width == width && map.Height == height)
            return;
        Dispose();
        map = new(width, height);
        try
        {
            light = new(width, height);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        map?.Dispose();
        light?.Dispose();
        map = null;
        light = null;
    }
}
