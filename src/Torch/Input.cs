using System.Numerics;
using Raylib_cs;

namespace Torch;

public static class Input
{
    public static bool IsDown(Key key) => Raylib.IsKeyDown(ToNative(key));
    public static bool WasPressed(Key key) => Raylib.IsKeyPressed(ToNative(key));
    public static bool IsMouseDown(MouseButton button) => Raylib.IsMouseButtonDown(ToNative(button));
    public static bool WasMousePressed(MouseButton button) => Raylib.IsMouseButtonPressed(ToNative(button));
    public static Vector2 MousePosition => Raylib.GetMousePosition();

    private static KeyboardKey ToNative(Key key) => key switch
    {
        Key.A => KeyboardKey.A, Key.D => KeyboardKey.D, Key.S => KeyboardKey.S, Key.W => KeyboardKey.W,
        Key.Left => KeyboardKey.Left, Key.Right => KeyboardKey.Right, Key.Up => KeyboardKey.Up,
        Key.Down => KeyboardKey.Down, Key.Space => KeyboardKey.Space, Key.Escape => KeyboardKey.Escape,
        _ => throw new ArgumentOutOfRangeException(nameof(key))
    };

    private static Raylib_cs.MouseButton ToNative(MouseButton button) => button switch
    {
        MouseButton.Left => Raylib_cs.MouseButton.Left,
        MouseButton.Right => Raylib_cs.MouseButton.Right,
        _ => throw new ArgumentOutOfRangeException(nameof(button))
    };
}

public enum Key { A, D, S, W, Left, Right, Up, Down, Space, Escape }
public enum MouseButton { Left, Right }
