using System.Numerics;

namespace Torch.UI;

public class UiButton : UiElement
{
    public UiButton()
    {
        IsFocusable = true;
        AccessibleName = "Button";
    }

    public string Text { get; set; } = string.Empty;
    public bool IsSelected { get; set; }
    public int FontSize { get; set; } = 20;
    public UiThickness ContentPadding { get; set; } = new(12, 8, 12, 8);
    public event Action? Clicked;

    protected override Vector2 MeasureContent(Vector2 availableSize) => new(
        MathF.Min(availableSize.X, Text.Length * FontSize * 0.62f + ContentPadding.Horizontal),
        FontSize + ContentPadding.Vertical + 4);

    protected override void OnDraw(UiDrawingContext context)
    {
        var theme = EffectiveTheme;
        var background = !IsEnabledInTree ? theme.ButtonDisabled
            : IsPressed ? theme.ButtonPressed
            : IsSelected ? theme.Accent
            : IsHovered ? theme.ButtonHover
            : theme.ButtonBackground;
        context.FillRectangle(Bounds, background);
        if (HasFocus && IsEnabledInTree)
            context.FillRectangle(new(Bounds.X, Bounds.Y, Bounds.Width, 2), theme.ButtonFocused);
        if (FontSize <= 0)
            return;
        var textWidth = Text.Length * FontSize * 0.62f;
        var x = Bounds.X + MathF.Max(ContentPadding.Left, (Bounds.Width - textWidth) / 2);
        context.DrawText(Text, (int)x, (int)(Bounds.Y + (Bounds.Height - FontSize) / 2), FontSize,
            theme.Text);
    }

    protected override void OnPointerDown(UiPointerEvent pointerEvent)
    {
        if (!IsEnabledInTree)
            return;
        SetPressed(true);
        pointerEvent.Handled = true;
    }

    protected override void OnPointerUp(UiPointerEvent pointerEvent)
    {
        var activate = IsPressed && IsEnabledInTree && Bounds.Contains(pointerEvent.Position);
        SetPressed(false);
        if (activate)
            Activate();
        pointerEvent.Handled = true;
    }

    public void Activate()
    {
        if (IsEnabledInTree)
            Clicked?.Invoke();
    }

    protected override void OnActivate() => Activate();

    protected override void OnFocusChanged(bool focused)
    {
        if (!focused)
            SetPressed(false);
    }
}
