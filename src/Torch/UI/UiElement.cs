using System.Numerics;

namespace Torch.UI;

public abstract class UiElement
{
    private UiPanel? parent;
    private UiCanvas? canvas;

    public string AccessibleName { get; set; } = string.Empty;
    public Vector2 Position { get; set; }
    public float? Width { get; set; }
    public float? Height { get; set; }
    public Vector2 MinimumSize { get; set; }
    public Vector2 MaximumSize { get; set; } = new(float.PositiveInfinity);
    public UiThickness Margin { get; set; }
    public UiAnchor Anchor { get; set; } = UiAnchor.TopLeft;
    public UiAlignment HorizontalAlignment { get; set; } = UiAlignment.Start;
    public UiAlignment VerticalAlignment { get; set; } = UiAlignment.Start;
    public bool IsVisible { get; set; } = true;
    public bool IsEnabled { get; set; } = true;
    public UiPanel? Parent => parent;
    public UiRect Bounds { get; private set; }
    public bool HasFocus => canvas?.FocusedElement == this;
    public bool IsHovered => canvas?.HoveredElement == this;
    public bool IsPressed { get; private set; }
    public bool IsFocusable { get; protected set; }
    public UiCanvas? Canvas => canvas;
    internal bool IsEnabledInTree => IsEnabled && IsVisible && (parent?.IsEnabledInTree ?? true);

    public void Remove()
    {
        parent?.Remove(this);
    }

    protected virtual Vector2 MeasureContent(Vector2 availableSize) => Vector2.Zero;
    protected virtual void OnArrange(UiRect bounds) { }
    protected virtual void OnUpdate(float deltaTime) { }
    protected virtual void OnDraw(UiDrawingContext context) { }
    protected virtual void OnPointerDown(UiPointerEvent pointerEvent) { }
    protected virtual void OnPointerUp(UiPointerEvent pointerEvent) { }
    protected virtual void OnPointerClick(UiPointerEvent pointerEvent) { }
    protected virtual void OnFocusChanged(bool focused) { }

    internal Vector2 Measure(Vector2 availableSize)
    {
        var content = MeasureContent(availableSize);
        var size = new Vector2(Width ?? content.X, Height ?? content.Y);
        return Vector2.Clamp(size, MinimumSize, MaximumSize);
    }

    internal void Arrange(UiRect bounds)
    {
        Bounds = bounds;
        OnArrange(bounds);
    }

    internal void Update(float deltaTime)
    {
        if (!IsVisible)
            return;
        OnUpdate(deltaTime);
        if (this is UiPanel panel)
            foreach (var child in panel.Children.ToArray())
                child.Update(deltaTime);
    }

    internal void Draw(UiDrawingContext context)
    {
        if (!IsVisible)
            return;
        OnDraw(context);
        if (this is UiPanel panel)
            foreach (var child in panel.Children)
                child.Draw(context);
    }

    internal void SetParent(UiPanel? value)
    {
        parent = value;
        SetCanvas(value?.Canvas);
    }

    internal void SetCanvas(UiCanvas? value)
    {
        canvas = value;
        if (this is UiPanel panel)
            foreach (var child in panel.Children)
                child.SetCanvas(value);
    }

    internal void SetPressed(bool value) => IsPressed = value;
    internal void PointerDown(UiPointerEvent pointerEvent) => OnPointerDown(pointerEvent);
    internal void PointerUp(UiPointerEvent pointerEvent) => OnPointerUp(pointerEvent);
    internal void PointerClick(UiPointerEvent pointerEvent) => OnPointerClick(pointerEvent);

    internal void SetFocused(bool value)
    {
        OnFocusChanged(value);
    }

    internal void ArrangeInSlot(UiRect slot)
    {
        var inner = slot.Inset(Margin);
        var size = Measure(inner.Size);
        var width = HorizontalAlignment == UiAlignment.Stretch
            ? Math.Clamp(inner.Width, MinimumSize.X, MaximumSize.X)
            : size.X;
        var height = VerticalAlignment == UiAlignment.Stretch
            ? Math.Clamp(inner.Height, MinimumSize.Y, MaximumSize.Y)
            : size.Y;
        var x = HorizontalAlignment switch
        {
            UiAlignment.Center => inner.X + (inner.Width - width) / 2,
            UiAlignment.End => inner.X + inner.Width - width,
            _ => inner.X
        };
        var y = VerticalAlignment switch
        {
            UiAlignment.Center => inner.Y + (inner.Height - height) / 2,
            UiAlignment.End => inner.Y + inner.Height - height,
            _ => inner.Y
        };
        Arrange(new(x, y, width, height));
    }
}
