using System.Numerics;

namespace Torch.UI;

public sealed class UiProgressBar : UiElement
{
    public float Value { get; set; }
    public float Maximum { get; set; } = 1;
    public Color? TrackColor { get; set; }
    public Color? FillColor { get; set; }

    protected override Vector2 MeasureContent(Vector2 availableSize) => new(availableSize.X, 12);

    protected override void OnDraw(UiDrawingContext context)
    {
        var theme = Canvas?.Theme ?? UiCanvas.DefaultTheme;
        context.FillRectangle(Bounds, TrackColor ?? theme.ProgressTrack);
        if (!float.IsFinite(Value) || !float.IsFinite(Maximum) || Maximum <= 0)
            return;
        var ratio = Math.Clamp(Value / Maximum, 0, 1);
        context.FillRectangle(new(Bounds.X, Bounds.Y, Bounds.Width * ratio, Bounds.Height),
            FillColor ?? theme.ProgressFill);
    }
}
