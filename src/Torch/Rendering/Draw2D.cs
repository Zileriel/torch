using System.Numerics;
using Raylib_cs;

namespace Torch;

public static class Draw2D
{
    public static void Rectangle(Vector2 position, Vector2 size, Color color) =>
        Raylib.DrawRectangleV(position, size, Native(color));

    public static void Circle(Vector2 center, float radius, Color color) =>
        Raylib.DrawCircleV(center, radius, Native(color));

    public static void Line(Vector2 start, Vector2 end, float thickness, Color color) =>
        Raylib.DrawLineEx(start, end, thickness, Native(color));

    public static void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color) =>
        Raylib.DrawTriangle(a, b, c, Native(color));

    private static Raylib_cs.Color Native(Color color) => new(color.R, color.G, color.B, color.A);
}
