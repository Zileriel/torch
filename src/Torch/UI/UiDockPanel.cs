using System.Numerics;

namespace Torch.UI;

public sealed class UiDockPanel : UiPanel
{
    protected override void OnArrange(UiRect bounds)
    {
        var remaining = bounds.Inset(Padding);
        foreach (var child in Children.Where(item => item.IsVisible))
        {
            var size = child.Measure(remaining.Size) + new Vector2(child.Margin.Horizontal, child.Margin.Vertical);
            var width = Math.Clamp(size.X, 0, remaining.Width);
            var height = Math.Clamp(size.Y, 0, remaining.Height);
            var slot = child.Dock switch
            {
                UiDock.Left => new UiRect(remaining.X, remaining.Y, width, remaining.Height),
                UiDock.Right => new(remaining.X + remaining.Width - width, remaining.Y, width, remaining.Height),
                UiDock.Top => new(remaining.X, remaining.Y, remaining.Width, height),
                UiDock.Bottom => new(remaining.X, remaining.Y + remaining.Height - height, remaining.Width, height),
                _ => remaining
            };
            var inner = slot.Inset(child.Margin);
            child.Arrange(inner);
            remaining = child.Dock switch
            {
                UiDock.Left => new(remaining.X + width, remaining.Y, remaining.Width - width, remaining.Height),
                UiDock.Right => new(remaining.X, remaining.Y, remaining.Width - width, remaining.Height),
                UiDock.Top => new(remaining.X, remaining.Y + height, remaining.Width, remaining.Height - height),
                UiDock.Bottom => new(remaining.X, remaining.Y, remaining.Width, remaining.Height - height),
                _ => new(remaining.X, remaining.Y, 0, 0)
            };
        }
    }
}
