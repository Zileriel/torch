using Raylib_cs;
using System.Numerics;

namespace Torch.UI;

public sealed class UiDrawingContext
{
    private readonly Vector2 offset;
    private readonly float scale = 1;
    private readonly Func<Vector2, Vector2>? clipTransform;
    private readonly UiRect? outerClip;
    private readonly Stack<UiRect> clips = new();
    private readonly Stack<float> opacities = new();
    private float opacity = 1;

    public UiDrawingContext() { }

    internal UiDrawingContext(float scale) => this.scale = scale;

    internal UiDrawingContext(Vector2 offset, float scale, Func<Vector2, Vector2> clipTransform, UiRect outerClip)
    {
        this.offset = offset;
        this.scale = scale;
        this.clipTransform = clipTransform;
        this.outerClip = outerClip;
    }

    public void FillRectangle(UiRect bounds, Color color) =>
        Raylib.DrawRectangleRec(new(bounds.X * scale + offset.X, bounds.Y * scale + offset.Y,
            bounds.Width * scale, bounds.Height * scale), Tint(color));

    public void DrawText(string text, int x, int y, int fontSize, Color color) =>
        Raylib.DrawText(text, (int)(x * scale + offset.X), (int)(y * scale + offset.Y), Math.Max(1, (int)(fontSize * scale)), Tint(color));

    public void DrawTexture(Texture texture, UiRect bounds, Color? tint = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        var destination = new Rectangle(bounds.X * scale + offset.X, bounds.Y * scale + offset.Y,
            bounds.Width * scale, bounds.Height * scale);
        Raylib.DrawTexturePro(texture.NativeTexture, new(0, 0, texture.Width, texture.Height), destination,
            Vector2.Zero, 0, Tint(tint ?? Color.White));
    }

    internal void PushOpacity(float value)
    {
        opacities.Push(opacity);
        opacity *= value;
    }

    internal void PopOpacity() => opacity = opacities.Pop();

    internal void PushClip(UiRect bounds)
    {
        var start = bounds.Position * scale + offset;
        var end = (bounds.Position + bounds.Size) * scale + offset;
        var a = clipTransform?.Invoke(start) ?? start;
        var b = clipTransform?.Invoke(end) ?? end;
        var clip = new UiRect(a.X, a.Y, MathF.Max(0, b.X - a.X), MathF.Max(0, b.Y - a.Y));
        if (clips.TryPeek(out var previous))
            clip = clip.Intersect(previous);
        else if (outerClip is { } outer)
            clip = clip.Intersect(outer);
        clips.Push(clip);
        ApplyClip(clip);
    }

    internal void PopClip()
    {
        clips.Pop();
        Raylib.EndScissorMode();
        if (clips.TryPeek(out var previous))
            ApplyClip(previous);
        else if (outerClip is { } outer)
            ApplyClip(outer);
    }

    private static void ApplyClip(UiRect clip) => Raylib.BeginScissorMode((int)MathF.Ceiling(clip.X), (int)MathF.Ceiling(clip.Y),
        Math.Max(0, (int)MathF.Floor(clip.Width)), Math.Max(0, (int)MathF.Floor(clip.Height)));

    private Raylib_cs.Color Tint(Color color) => new(color.R, color.G, color.B, (byte)(color.A * opacity));

    internal static Raylib_cs.Color ToNative(Color color) => new(color.R, color.G, color.B, color.A);
}
