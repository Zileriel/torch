using Raylib_cs;

namespace Torch.UI;

public sealed class UiDrawingContext
{
    public void FillRectangle(UiRect bounds, Color color) =>
        Raylib.DrawRectangleRec(new(bounds.X, bounds.Y, bounds.Width, bounds.Height), ToNative(color));

    public void DrawText(string text, int x, int y, int fontSize, Color color) =>
        Raylib.DrawText(text, x, y, fontSize, ToNative(color));

    internal static Raylib_cs.Color ToNative(Color color) => new(color.R, color.G, color.B, color.A);
}
