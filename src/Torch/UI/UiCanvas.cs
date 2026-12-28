using System.Numerics;

namespace Torch.UI;

public sealed class UiCanvas : IDisposable
{
    internal static UiTheme DefaultTheme { get; } = new();
    private static readonly Key[] FocusKeys = [Key.Tab, Key.Right, Key.Down, Key.Left, Key.Up];
    private readonly UiDrawingContext drawing = new();
    private UiElement? pressedTarget;
    private bool disposed;

    internal UiCanvas()
    {
        Root = new UiPanel
        {
            HorizontalAlignment = UiAlignment.Stretch,
            VerticalAlignment = UiAlignment.Stretch
        };
        Root.SetCanvas(this);
    }

    public UiPanel Root { get; }
    public UiTheme Theme { get; set; } = new();
    public Vector2 ViewportSize { get; private set; }
    public UiElement? FocusedElement { get; private set; }
    public UiElement? HoveredElement { get; private set; }

    public void Layout(Vector2 viewportSize)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!float.IsFinite(viewportSize.X) || !float.IsFinite(viewportSize.Y) || viewportSize.X <= 0 || viewportSize.Y <= 0)
            throw new ArgumentOutOfRangeException(nameof(viewportSize), "Viewport dimensions must be positive and finite.");
        ViewportSize = viewportSize;
        Root.Arrange(new(0, 0, viewportSize.X, viewportSize.Y));
    }

    internal void Update(float deltaTime)
    {
        if (disposed)
            return;
        Root.Update(deltaTime);
        Key? focusDirection = null;
        foreach (var key in FocusKeys)
            if (Input.WasPressed(key))
            {
                focusDirection = key;
                break;
            }
        if (focusDirection is null)
            focusDirection = ReadGamepadDirection();
        var gamepadActivate = Enumerable.Range(0, 4)
            .Any(gamepad => Input.IsGamepadAvailable(gamepad) && Input.WasGamepadPressed(gamepad, GamepadButton.Confirm));
        ProcessInput(Input.MousePosition, Input.WasMousePressed(MouseButton.Left),
            Input.WasMouseReleased(MouseButton.Left), focusDirection,
            Input.WasPressed(Key.Enter) || Input.WasPressed(Key.Space) || gamepadActivate);
    }

    internal void ProcessInput(Vector2 pointer, bool pointerPressed, bool pointerReleased, Key? focusDirection, bool activate)
    {
        if (disposed)
            return;
        if (ViewportSize.X > 0 && ViewportSize.Y > 0)
            Root.Arrange(new(0, 0, ViewportSize.X, ViewportSize.Y));
        var target = HitTest(Root, pointer);
        HoveredElement = FindFocusable(target) ?? target;

        if (pointerPressed)
        {
            pressedTarget = target;
            Focus(FindFocusable(target));
            Route(target, pointer, static (element, pointerEvent) => element.PointerDown(pointerEvent));
        }
        if (pointerReleased)
        {
            Route(pressedTarget, pointer, static (element, pointerEvent) => element.PointerUp(pointerEvent));
            pressedTarget = null;
        }

        if (focusDirection is { } direction)
            MoveFocus(direction is Key.Left or Key.Up);
        if (FocusedElement is UiButton button && activate)
            button.Activate();
        if (FocusedElement is not null && !FocusedElement.IsEnabledInTree)
            Focus(null);
    }

    internal void Draw()
    {
        if (!disposed && ViewportSize.X > 0 && ViewportSize.Y > 0)
            Root.Draw(drawing);
    }

    internal void ElementRemoved(UiElement element)
    {
        if (IsWithin(FocusedElement, element))
            Focus(null);
        if (IsWithin(HoveredElement, element))
            HoveredElement = null;
        if (IsWithin(pressedTarget, element))
        {
            pressedTarget?.SetPressed(false);
            pressedTarget = null;
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        FocusedElement = null;
        HoveredElement = null;
        pressedTarget = null;
        foreach (var child in Root.Children.ToArray())
            Root.Remove(child);
        Root.SetCanvas(null);
    }

    private void MoveFocus(bool backwards)
    {
        var focusable = Enumerate(Root).Where(element => element.IsFocusable && element.IsEnabledInTree).ToArray();
        if (focusable.Length == 0)
        {
            Focus(null);
            return;
        }
        var current = Array.IndexOf(focusable, FocusedElement);
        var next = current < 0
            ? (backwards ? focusable.Length - 1 : 0)
            : (current + (backwards ? -1 : 1) + focusable.Length) % focusable.Length;
        Focus(focusable[next]);
    }

    private static Key? ReadGamepadDirection()
    {
        for (var gamepad = 0; gamepad < 4; gamepad++)
        {
            if (!Input.IsGamepadAvailable(gamepad))
                continue;
            if (Input.WasGamepadPressed(gamepad, GamepadButton.Up)) return Key.Up;
            if (Input.WasGamepadPressed(gamepad, GamepadButton.Down)) return Key.Down;
            if (Input.WasGamepadPressed(gamepad, GamepadButton.Left)) return Key.Left;
            if (Input.WasGamepadPressed(gamepad, GamepadButton.Right)) return Key.Right;
        }
        return null;
    }

    private void Focus(UiElement? element)
    {
        if (element is not null && (!element.IsFocusable || !element.IsEnabledInTree))
            element = null;
        if (ReferenceEquals(FocusedElement, element))
            return;
        FocusedElement?.SetFocused(false);
        FocusedElement = element;
        FocusedElement?.SetFocused(true);
    }

    private static UiElement? FindFocusable(UiElement? element)
    {
        for (var current = element; current is not null; current = current.Parent)
            if (current.IsFocusable && current.IsEnabledInTree)
                return current;
        return null;
    }

    private static UiElement? HitTest(UiElement element, Vector2 pointer)
    {
        if (!element.IsVisible)
            return null;
        if (element is UiPanel panel)
            for (var index = panel.Children.Count - 1; index >= 0; index--)
                if (HitTest(panel.Children[index], pointer) is { } child)
                    return child;
        return element.Bounds.Contains(pointer) ? element : null;
    }

    private static void Route(UiElement? target, Vector2 position, Action<UiElement, UiPointerEvent> action)
    {
        if (target is null)
            return;
        var pointerEvent = new UiPointerEvent(position);
        for (var current = target; current is not null; current = current.Parent)
        {
            action(current, pointerEvent);
            if (pointerEvent.Handled)
                break;
        }
    }

    private static bool IsWithin(UiElement? element, UiElement root)
    {
        for (var current = element; current is not null; current = current.Parent)
            if (ReferenceEquals(current, root))
                return true;
        return false;
    }

    private static IEnumerable<UiElement> Enumerate(UiElement element)
    {
        yield return element;
        if (element is UiPanel panel)
            foreach (var child in panel.Children)
                foreach (var descendant in Enumerate(child))
                    yield return descendant;
    }
}
