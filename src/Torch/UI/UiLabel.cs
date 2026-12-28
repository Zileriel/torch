using System.Numerics;

namespace Torch.UI;

public sealed class UiLabel : UiElement
{
    public string Text { get; set; } = string.Empty;
    public int FontSize { get; set; } = 20;
    public Color? Tint { get; set; }
    public UiTextAlignment Alignment { get; set; } = UiTextAlignment.Left;

    protected override Vector2 MeasureContent(Vector2 availableSize) =>
        new(MathF.Min(availableSize.X, Text.Length * FontSize * 0.62f), FontSize + 4);

    protected override void OnDraw(UiDrawingContext context)
    {
        if (FontSize <= 0)
            return;
        var textWidth = Text.Length * FontSize * 0.62f;
        var x = Alignment switch
        {
            UiTextAlignment.Center => Bounds.X + (Bounds.Width - textWidth) / 2,
            UiTextAlignment.Right => Bounds.X + Bounds.Width - textWidth,
            _ => Bounds.X
        };
        context.DrawText(Text, (int)x, (int)(Bounds.Y + (Bounds.Height - FontSize) / 2), FontSize,
            Tint ?? Canvas?.Theme.Text ?? UiCanvas.DefaultTheme.Text);
    }
}
