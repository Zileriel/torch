using System.Numerics;

namespace Torch.UI;

public sealed class UiCanvas : IDisposable
{
    internal static UiTheme DefaultTheme { get; } = new();
    private static readonly Key[] FocusKeys = [Key.Tab, Key.Right, Key.Down, Key.Left, Key.Up];
    private float scale = 1;
    private UiElement? pressedTarget;
    private bool disposed;
    private float hoverTime;
    private Vector2 pointerPosition;
    private readonly Stack<DialogEntry> dialogs = new();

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
    public Vector2 LayoutSize => ViewportSize / Scale;
    public float Scale
    {
        get => scale;
        set
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            scale = value;
        }
    }
    public UiElement? FocusedElement { get; private set; }
    public UiElement? HoveredElement { get; private set; }
    public event Action<Vector2>? PointerPressed;
    public event Action? CancelPressed;
    internal UiPanel PopupHost => dialogs.TryPeek(out var dialog) ? dialog.Overlay : Root;

    public void Layout(Vector2 viewportSize)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!float.IsFinite(viewportSize.X) || !float.IsFinite(viewportSize.Y) || viewportSize.X <= 0 || viewportSize.Y <= 0)
            throw new ArgumentOutOfRangeException(nameof(viewportSize), "Viewport dimensions must be positive and finite.");
        ViewportSize = viewportSize;
        Root.Arrange(new(0, 0, LayoutSize.X, LayoutSize.Y));
    }

    internal void UpdateElements(float deltaTime)
    {
        if (disposed)
            return;
        hoverTime += deltaTime;
        Root.Update(deltaTime);
    }

    internal static UiInputFrame ReadInput(UiNavigation navigation, float deltaTime)
    {
        Key? focusDirection = null;
        foreach (var key in FocusKeys)
            if (Input.WasPressed(key))
            {
                focusDirection = key;
                break;
            }
        if (focusDirection is null)
            focusDirection = ReadGamepadDirection();
        Vector2 stick = default;
        for (var gamepad = 0; gamepad < 4; gamepad++)
            if (Input.IsGamepadAvailable(gamepad))
            {
                stick = new(Input.GetGamepadAxis(gamepad, GamepadAxis.LeftX), Input.GetGamepadAxis(gamepad, GamepadAxis.LeftY));
                if (stick.LengthSquared() >= 0.16f)
                    break;
            }
        var stickDirection = navigation.ReadStick(stick, deltaTime);
        focusDirection ??= stickDirection;
        var gamepadActivate = Enumerable.Range(0, 4)
            .Any(gamepad => Input.IsGamepadAvailable(gamepad) && Input.WasGamepadPressed(gamepad, GamepadButton.Confirm));
        var keys = new List<Key>();
        foreach (var key in new[] { Key.Backspace, Key.Delete })
            if (navigation.RepeatKey(key, Input.IsDown(key), Input.WasPressed(key), deltaTime))
                keys.Add(key);
        foreach (var key in new[] { Key.Home, Key.End, Key.Escape, Key.A, Key.C, Key.X, Key.V })
            if (Input.WasPressed(key))
                keys.Add(key);
        if (Enumerable.Range(0, 4).Any(gamepad => Input.IsGamepadAvailable(gamepad) && Input.WasGamepadPressed(gamepad, GamepadButton.Cancel)))
            keys.Add(Key.Escape);
        var text = new System.Text.StringBuilder();
        int character;
        while ((character = Input.ReadCharacter()) > 0)
            if (System.Text.Rune.IsValid(character) && !char.IsControl((char)Math.Min(character, char.MaxValue)))
                text.Append(char.ConvertFromUtf32(character));
        return new(Input.MousePosition, Input.IsMouseInView && Input.WasMousePressed(MouseButton.Left),
            Input.WasMouseReleased(MouseButton.Left), focusDirection,
            Input.WasPressed(Key.Enter) || Input.WasPressed(Key.Space) || gamepadActivate, Input.IsMouseInView ? Input.MouseWheel : 0,
            text.ToString(), keys, Input.IsDown(Key.LeftControl) || Input.IsDown(Key.RightControl),
            Input.IsDown(Key.LeftShift) || Input.IsDown(Key.RightShift));
    }

    internal void ProcessInput(Vector2 pointer, bool pointerPressed, bool pointerReleased, Key? focusDirection, bool activate,
        float wheel = 0, string text = "", IReadOnlyList<Key>? keys = null, bool control = false, bool reverse = false)
    {
        if (disposed)
            return;
        pointer /= Scale;
        if (ViewportSize.X > 0 && ViewportSize.Y > 0)
            Root.Arrange(new(0, 0, LayoutSize.X, LayoutSize.Y));
        if (pointerPressed)
            PointerPressed?.Invoke(pointer);
        if (keys?.Contains(Key.Escape) == true)
        {
            if (CancelPressed is not null)
                CancelPressed.Invoke();
            else if (dialogs.TryPeek(out var dialog))
                CloseDialog(dialog.Dialog);
        }
        var target = HitTest(PopupHost, pointer);
        var hovered = FindFocusable(target) ?? target;
        if (hovered != HoveredElement)
            hoverTime = 0;
        HoveredElement = hovered;
        pointerPosition = pointer;

        if (pointerPressed)
        {
            pressedTarget = target?.IsEnabledInTree == true ? target : null;
            Focus(FindFocusable(target));
            Route(pressedTarget, pointer, static (element, pointerEvent) => element.PointerDown(pointerEvent));
        }
        if (pressedTarget is { IsEnabledInTree: false } disabled)
        {
            disabled.SetPressed(false);
            pressedTarget = null;
        }
        if (pointerReleased)
        {
            Route(pressedTarget, pointer, static (element, pointerEvent) => element.PointerUp(pointerEvent));
            pressedTarget = null;
        }
        else if (pressedTarget is not null)
            Route(pressedTarget, pointer, static (element, pointerEvent) => element.PointerMove(pointerEvent));

        if (wheel != 0)
        {
            var scroll = new UiScrollEvent(pointer, wheel);
            for (var current = target; current is not null && !scroll.Handled; current = current.Parent)
                current.Scroll(scroll);
        }

        if (focusDirection is { } direction)
        {
            var handled = FocusedElement is UiTextField field ? field.NavigateCaret(direction, reverse) : FocusedElement?.Navigate(direction) == true;
            if (direction == Key.Tab || !handled)
                MoveFocus(direction, reverse);
        }
        if (FocusedElement is { } focused)
        {
            focused.TextInput(text, keys ?? [], control);
            if (activate && focused is not UiTextField)
                focused.InvokeActivate();
        }
        if (FocusedElement is not null && !FocusedElement.IsEnabledInTree)
            Focus(null);
    }

    internal bool HasPointerCapture => pressedTarget is not null;
    public bool CapturesKeyboard => FocusedElement is not null || dialogs.Count > 0;
    internal void DismissPopups() => CancelPressed?.Invoke();
    internal bool HasTarget(Vector2 pointer) => dialogs.Count > 0 || HitTest(Root, pointer / Scale) is { } target && !ReferenceEquals(target, Root);
    internal void ClearFocus() => Focus(null);
    public void SetFocus(UiElement? element)
    {
        if (element is not null && element.Canvas != this)
            throw new InvalidOperationException("The element does not belong to this canvas.");
        Focus(element);
    }

    public void ShowDialog(UiDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (dialog.Parent is not null)
            throw new InvalidOperationException("The dialog already belongs to a panel.");
        var overlay = Root.Add(new UiPanel { HorizontalAlignment = UiAlignment.Stretch, VerticalAlignment = UiAlignment.Stretch,
            Background = new(0, 0, 0, 150), ClipToBounds = true });
        var previous = FocusedElement;
        overlay.Add(dialog);
        dialogs.Push(new(dialog, overlay, previous));
        Focus(Enumerate(dialog).FirstOrDefault(element => element.IsFocusable && element.IsEnabledInTree));
    }

    public void CloseDialog(UiDialog dialog)
    {
        if (!dialogs.TryPeek(out var entry) || entry.Dialog != dialog)
            throw new InvalidOperationException("Only the top dialog can be closed.");
        dialogs.Pop();
        entry.Overlay.Remove(dialog);
        Root.Remove(entry.Overlay);
        Focus(entry.PreviousFocus?.Canvas == this ? entry.PreviousFocus : null);
        dialog.NotifyClosed();
    }

    internal void Draw()
    {
        if (!disposed && ViewportSize.X > 0 && ViewportSize.Y > 0)
            Draw(new UiDrawingContext(Scale));
    }

    internal void Draw(UiDrawingContext context)
    {
        if (disposed)
            return;
        Root.Draw(context);
        if (hoverTime < 0.6f || HoveredElement?.Tooltip is not { Length: > 0 } tooltip)
            return;
        var width = MathF.Min(LayoutSize.X, tooltip.Length * 10 + 16);
        var x = Math.Clamp(pointerPosition.X + 12, 0, MathF.Max(0, LayoutSize.X - width));
        var y = Math.Clamp(pointerPosition.Y + 16, 0, MathF.Max(0, LayoutSize.Y - 26));
        context.FillRectangle(new(x, y, width, 26), Theme.FieldBackground);
        context.DrawText(tooltip, (int)x + 8, (int)y + 5, 16, Theme.Text);
    }

    internal void ElementRemoved(UiElement element)
    {
        element.Detached();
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
        dialogs.Clear();
        foreach (var child in Root.Children.ToArray())
            Root.Remove(child);
        Root.SetCanvas(null);
    }

    private void MoveFocus(Key direction, bool reverse)
    {
        var focusable = Enumerate(PopupHost).Where(element => element.IsFocusable && element.IsEnabledInTree).ToArray();
        if (focusable.Length == 0)
        {
            Focus(null);
            return;
        }
        var current = Array.IndexOf(focusable, FocusedElement);
        if (current >= 0 && direction != Key.Tab)
        {
            var origin = focusable[current].Bounds.Position + focusable[current].Bounds.Size / 2;
            var axis = direction switch { Key.Left => -Vector2.UnitX, Key.Right => Vector2.UnitX, Key.Up => -Vector2.UnitY, _ => Vector2.UnitY };
            var nearest = focusable.Where(element => element != FocusedElement)
                .Select(element => (Element: element, Delta: element.Bounds.Position + element.Bounds.Size / 2 - origin))
                .Where(item => Vector2.Dot(item.Delta, axis) > 0)
                .OrderBy(item => Vector2.Dot(item.Delta, axis) + 2 * MathF.Abs(Vector2.Dot(item.Delta, new(-axis.Y, axis.X))))
                .Select(item => item.Element).FirstOrDefault();
            if (nearest is not null)
                Focus(nearest);
            return;
        }
        var backwards = reverse || direction is Key.Left or Key.Up;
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
        if (element is not null && dialogs.TryPeek(out var dialog) && !IsWithin(element, dialog.Overlay))
            element = null;
        if (ReferenceEquals(FocusedElement, element))
            return;
        FocusedElement?.SetFocused(false);
        FocusedElement = element;
        FocusedElement?.SetFocused(true);
        for (var parent = element?.Parent; parent is not null; parent = parent.Parent)
            if (parent is UiScrollView scroll)
                scroll.Reveal(element!);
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
        if (element is UiPanel { ClipToBounds: true } && !element.Bounds.Contains(pointer))
            return null;
        if (element.Bounds.Contains(pointer) && element.HasHitPriority(pointer))
            return element;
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

    private sealed record DialogEntry(UiDialog Dialog, UiPanel Overlay, UiElement? PreviousFocus);
}

internal readonly record struct UiInputFrame(Vector2 Pointer, bool Pressed, bool Released, Key? Direction, bool Activate,
    float Wheel, string Text, IReadOnlyList<Key> Keys, bool Control, bool Reverse)
{
    public void Apply(UiCanvas canvas, Vector2 pointer, bool pointerInput, bool keyboardInput) =>
        canvas.ProcessInput(pointer, pointerInput && Pressed, pointerInput && Released, keyboardInput ? Direction : null,
            keyboardInput && Activate, pointerInput ? Wheel : 0, keyboardInput ? Text : string.Empty,
            keyboardInput ? Keys : [], keyboardInput && Control, keyboardInput && Reverse);
}
