using System.Numerics;

namespace Torch.UI;

public class UiPopup : UiPanel
{
    private UiCanvas? owner;

    public bool IsOpen => owner is not null;
    public event Action? Closed;

    public void Show(UiCanvas canvas, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (owner is not null || Parent is not null)
            throw new InvalidOperationException("The popup is already attached.");
        Position = position;
        Anchor = UiAnchor.TopLeft;
        owner = canvas;
        canvas.PopupHost.Add(this);
        canvas.PointerPressed += OnOutsidePress;
        canvas.CancelPressed += Close;
    }

    public void Close()
    {
        if (owner is not { } canvas)
            return;
        owner = null;
        canvas.PointerPressed -= OnOutsidePress;
        canvas.CancelPressed -= Close;
        Remove();
        Closed?.Invoke();
    }

    protected override void OnDetached()
    {
        if (owner is not { } canvas)
            return;
        owner = null;
        canvas.PointerPressed -= OnOutsidePress;
        canvas.CancelPressed -= Close;
        Closed?.Invoke();
    }

    private void OnOutsidePress(Vector2 point)
    {
        if (!Bounds.Contains(point))
            Close();
    }
}

public sealed class UiContextMenu : UiPopup
{
    public UiContextMenu()
    {
        LayoutMode = UiLayoutMode.Vertical;
        Background = new(25, 30, 42);
        Padding = new(4);
        Spacing = 2;
    }

    public UiButton AddItem(string title, Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var button = Add(new UiButton { Text = title, HorizontalAlignment = UiAlignment.Stretch });
        button.Clicked += () => { Close(); action(); };
        return button;
    }
}

public sealed class UiWindow : UiPanel
{
    private Vector2 dragOffset;

    public UiWindow()
    {
        Padding = new(12, 36, 12, 12);
        Background = new(25, 30, 42);
    }

    public string Title { get; set; } = "Window";
    public bool Draggable { get; set; } = true;

    protected override void OnDraw(UiDrawingContext context)
    {
        base.OnDraw(context);
        context.FillRectangle(new(Bounds.X, Bounds.Y, Bounds.Width, 28), EffectiveTheme.ButtonBackground);
        context.DrawText(Title, (int)Bounds.X + 8, (int)Bounds.Y + 5, 18, EffectiveTheme.Text);
    }

    protected override void OnPointerDown(UiPointerEvent pointerEvent)
    {
        base.OnPointerDown(pointerEvent);
        if (!Draggable || pointerEvent.Position.Y > Bounds.Y + 28)
            return;
        dragOffset = pointerEvent.Position - Position;
        SetPressed(true);
        pointerEvent.Handled = true;
    }

    protected override void OnPointerMove(UiPointerEvent pointerEvent)
    {
        if (IsPressed)
            Position = pointerEvent.Position - dragOffset;
    }

    protected override void OnPointerUp(UiPointerEvent pointerEvent)
    {
        SetPressed(false);
        base.OnPointerUp(pointerEvent);
    }
}
