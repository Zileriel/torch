namespace Torch;

public readonly record struct Color(byte R, byte G, byte B, byte A = 255)
{
    public static Color White => new(255, 255, 255);
    public static Color Black => new(0, 0, 0);
    public static Color Red => new(230, 72, 72);
    public static Color Gold => new(255, 204, 77);
}
