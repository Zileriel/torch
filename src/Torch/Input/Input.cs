using System.Numerics;
using Raylib_cs;

namespace Torch;

public static class Input
{
    internal static PresentationArea? Presentation { get; set; }
    public static bool IsDown(Key key) => Raylib.IsKeyDown(ToNative(key));
    public static bool WasPressed(Key key) => Raylib.IsKeyPressed(ToNative(key));
    public static bool IsMouseDown(MouseButton button) => Raylib.IsMouseButtonDown(ToNative(button));
    public static bool WasMousePressed(MouseButton button) => Raylib.IsMouseButtonPressed(ToNative(button));
    public static bool WasMouseReleased(MouseButton button) => Raylib.IsMouseButtonReleased(ToNative(button));
    public static bool IsGamepadAvailable(int gamepad) => Raylib.IsGamepadAvailable(gamepad);
    public static bool WasGamepadPressed(int gamepad, GamepadButton button) =>
        Raylib.IsGamepadButtonPressed(gamepad, ToNative(button));
    public static float GetGamepadAxis(int gamepad, GamepadAxis axis) => Raylib.GetGamepadAxisMovement(gamepad, axis switch
    {
        GamepadAxis.LeftX => Raylib_cs.GamepadAxis.LeftX, GamepadAxis.LeftY => Raylib_cs.GamepadAxis.LeftY,
        GamepadAxis.RightX => Raylib_cs.GamepadAxis.RightX, GamepadAxis.RightY => Raylib_cs.GamepadAxis.RightY,
        GamepadAxis.LeftTrigger => Raylib_cs.GamepadAxis.LeftTrigger, GamepadAxis.RightTrigger => Raylib_cs.GamepadAxis.RightTrigger,
        _ => throw new ArgumentOutOfRangeException(nameof(axis))
    });
    public static Vector2 MousePosition => Presentation is { } area ? area.ToView(Raylib.GetMousePosition()) : Raylib.GetMousePosition();
    public static bool IsMouseInView => Presentation is not { } area || area.Contains(Raylib.GetMousePosition());
    public static float MouseWheel => Raylib.GetMouseWheelMove();
    public static int ReadCharacter() => Raylib.GetCharPressed();
    public static string ClipboardText
    {
        get => Raylib.GetClipboardText_() ?? string.Empty;
        set => Raylib.SetClipboardText(value ?? string.Empty);
    }

    private static KeyboardKey ToNative(Key key) => key switch
    {
        Key.A => KeyboardKey.A, Key.D => KeyboardKey.D, Key.S => KeyboardKey.S, Key.W => KeyboardKey.W,
        Key.Left => KeyboardKey.Left, Key.Right => KeyboardKey.Right, Key.Up => KeyboardKey.Up,
        Key.Down => KeyboardKey.Down, Key.Space => KeyboardKey.Space, Key.Tab => KeyboardKey.Tab,
        Key.Enter => KeyboardKey.Enter, Key.Escape => KeyboardKey.Escape,
        Key.Backspace => KeyboardKey.Backspace, Key.Delete => KeyboardKey.Delete, Key.Home => KeyboardKey.Home,
        Key.End => KeyboardKey.End, Key.LeftControl => KeyboardKey.LeftControl, Key.RightControl => KeyboardKey.RightControl,
        Key.LeftShift => KeyboardKey.LeftShift, Key.RightShift => KeyboardKey.RightShift,
        Key.C => KeyboardKey.C, Key.X => KeyboardKey.X, Key.V => KeyboardKey.V,
        _ => throw new ArgumentOutOfRangeException(nameof(key))
    };

    private static Raylib_cs.MouseButton ToNative(MouseButton button) => button switch
    {
        MouseButton.Left => Raylib_cs.MouseButton.Left,
        MouseButton.Right => Raylib_cs.MouseButton.Right,
        _ => throw new ArgumentOutOfRangeException(nameof(button))
    };

    private static Raylib_cs.GamepadButton ToNative(GamepadButton button) => button switch
    {
        GamepadButton.Up => Raylib_cs.GamepadButton.LeftFaceUp,
        GamepadButton.Right => Raylib_cs.GamepadButton.LeftFaceRight,
        GamepadButton.Down => Raylib_cs.GamepadButton.LeftFaceDown,
        GamepadButton.Left => Raylib_cs.GamepadButton.LeftFaceLeft,
        GamepadButton.Confirm => Raylib_cs.GamepadButton.RightFaceDown,
        GamepadButton.Cancel => Raylib_cs.GamepadButton.RightFaceRight,
        _ => throw new ArgumentOutOfRangeException(nameof(button))
    };
}

public enum Key { A, D, S, W, Left, Right, Up, Down, Space, Tab, Enter, Escape, Backspace, Delete, Home, End, LeftControl, RightControl, LeftShift, RightShift, C, X, V }
public enum MouseButton { Left, Right }
public enum GamepadButton { Up, Right, Down, Left, Confirm, Cancel }
public enum GamepadAxis { LeftX, LeftY, RightX, RightY, LeftTrigger, RightTrigger }
