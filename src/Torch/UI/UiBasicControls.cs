using System.Numerics;

namespace Torch.UI;

public sealed class UiImage : UiElement
{
    public Texture? Texture { get; set; }
    public Color Tint { get; set; } = Color.White;

    protected override Vector2 MeasureContent(Vector2 availableSize) => Texture is { } texture
        ? Vector2.Min(new(texture.Width, texture.Height), availableSize) : Vector2.Zero;

    protected override void OnDraw(UiDrawingContext context)
    {
        if (Texture is { } texture)
            context.DrawTexture(texture, Bounds, Tint);
    }
}

public sealed class UiSeparator : UiElement
{
    public Color? Color { get; set; }
    protected override Vector2 MeasureContent(Vector2 availableSize) => new(availableSize.X, 2);
    protected override void OnDraw(UiDrawingContext context) => context.FillRectangle(Bounds, Color ?? EffectiveTheme.ProgressTrack);
}

public sealed class UiRadioGroup
{
    private readonly List<UiRadioButton> buttons = [];
    public UiRadioButton? Selected { get; private set; }
    public event Action<UiRadioButton>? SelectionChanged;

    public UiRadioButton Create(string text)
    {
        var button = new UiRadioButton(this) { Text = text };
        buttons.Add(button);
        return button;
    }

    public void Select(UiRadioButton button)
    {
        if (!buttons.Contains(button))
            throw new ArgumentException("The button belongs to another group.", nameof(button));
        if (Selected == button)
            return;
        Selected = button;
        SelectionChanged?.Invoke(button);
    }
}

public sealed class UiRadioButton : UiButton
{
    private readonly UiRadioGroup group;
    internal UiRadioButton(UiRadioGroup group)
    {
        this.group = group;
        Clicked += () => group.Select(this);
    }

    protected override void OnDraw(UiDrawingContext context)
    {
        var theme = EffectiveTheme;
        var side = MathF.Max(0, MathF.Min(FontSize + 4, Bounds.Height - 4));
        var box = new UiRect(Bounds.X + 2, Bounds.Y + (Bounds.Height - side) / 2, side, side);
        context.FillRectangle(box, HasFocus ? theme.Accent : theme.ButtonBackground);
        if (group.Selected == this)
            context.FillRectangle(new(box.X + 5, box.Y + 5, MathF.Max(0, side - 10), MathF.Max(0, side - 10)), theme.ProgressFill);
        context.DrawText(Text, (int)(box.X + side + 8), (int)(Bounds.Y + (Bounds.Height - FontSize) / 2), FontSize, theme.Text);
    }
}
