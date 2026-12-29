using System.Numerics;

namespace Torch.UI;

public class UiPanel : UiElement
{
    private readonly List<UiElement> children = [];

    public IReadOnlyList<UiElement> Children => children;
    public UiLayoutMode LayoutMode { get; set; } = UiLayoutMode.Absolute;
    public UiThickness Padding { get; set; }
    public float Spacing { get; set; }
    public int Columns { get; set; } = 1;
    public Color? Background { get; set; }
    public bool UseThemeBackground { get; set; }
    public bool ClipToBounds { get; set; }
    public event Action<UiPointerEvent>? PointerPressed;
    public event Action<UiPointerEvent>? PointerReleased;

    protected override void OnPointerDown(UiPointerEvent pointerEvent) => PointerPressed?.Invoke(pointerEvent);
    protected override void OnPointerUp(UiPointerEvent pointerEvent) => PointerReleased?.Invoke(pointerEvent);

    public T Add<T>(T child) where T : UiElement
    {
        ArgumentNullException.ThrowIfNull(child);
        if (ReferenceEquals(child, this))
            throw new InvalidOperationException("A UI element cannot contain itself.");
        if (child.Parent is not null)
            throw new InvalidOperationException("A UI element can belong to only one parent at a time.");
        for (UiElement? ancestor = this; ancestor is not null; ancestor = ancestor.Parent)
            if (ReferenceEquals(ancestor, child))
                throw new InvalidOperationException("A UI element cannot be added to one of its descendants.");
        children.Add(child);
        child.SetParent(this);
        return child;
    }

    public bool Remove(UiElement child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (!children.Remove(child))
            return false;
        child.SetParent(null);
        Canvas?.ElementRemoved(child);
        return true;
    }

    protected override Vector2 MeasureContent(Vector2 availableSize)
    {
        var visible = children.Where(child => child.IsVisible).ToArray();
        if (visible.Length == 0)
            return new(Padding.Horizontal, Padding.Vertical);
        var desired = visible.Select(child => child.Measure(new(
            MathF.Max(0, availableSize.X - Padding.Horizontal),
            MathF.Max(0, availableSize.Y - Padding.Vertical)))).ToArray();
        if (LayoutMode == UiLayoutMode.Wrap)
        {
            var availableWidth = MathF.Max(0, availableSize.X - Padding.Horizontal);
            var rowWidth = 0f;
            var rowHeight = 0f;
            var totalWidth = 0f;
            var totalHeight = 0f;
            for (var index = 0; index < visible.Length; index++)
            {
                var itemWidth = desired[index].X + visible[index].Margin.Horizontal;
                var itemHeight = desired[index].Y + visible[index].Margin.Vertical;
                if (rowWidth > 0 && rowWidth + Spacing + itemWidth > availableWidth)
                {
                    totalWidth = MathF.Max(totalWidth, rowWidth);
                    totalHeight += rowHeight + Spacing;
                    rowWidth = rowHeight = 0;
                }
                rowWidth += (rowWidth > 0 ? Spacing : 0) + itemWidth;
                rowHeight = MathF.Max(rowHeight, itemHeight);
            }
            return new(MathF.Max(totalWidth, rowWidth) + Padding.Horizontal, totalHeight + rowHeight + Padding.Vertical);
        }
        var width = LayoutMode switch
        {
            UiLayoutMode.Horizontal => desired.Select((size, index) => size.X + visible[index].Margin.Horizontal).Sum() + Spacing * Math.Max(0, visible.Length - 1),
            UiLayoutMode.Grid => GridMeasure(desired, visible, true),
            _ => desired.Select((size, index) => size.X + visible[index].Margin.Horizontal).DefaultIfEmpty().Max()
        };
        var height = LayoutMode switch
        {
            UiLayoutMode.Vertical => desired.Select((size, index) => size.Y + visible[index].Margin.Vertical).Sum() + Spacing * Math.Max(0, visible.Length - 1),
            UiLayoutMode.Grid => GridMeasure(desired, visible, false),
            _ => desired.Select((size, index) => size.Y + visible[index].Margin.Vertical).DefaultIfEmpty().Max()
        };
        return new(width + Padding.Horizontal, height + Padding.Vertical);
    }

    protected override void OnArrange(UiRect bounds)
    {
        var content = bounds.Inset(Padding);
        var visible = children.Where(child => child.IsVisible).ToArray();
        switch (LayoutMode)
        {
            case UiLayoutMode.Horizontal:
                ArrangeHorizontal(content, visible);
                break;
            case UiLayoutMode.Vertical:
                ArrangeVertical(content, visible);
                break;
            case UiLayoutMode.Grid:
                ArrangeGrid(content, visible);
                break;
            case UiLayoutMode.Wrap:
                ArrangeWrap(content, visible);
                break;
            default:
                ArrangeAbsolute(content, visible);
                break;
        }
    }

    protected override void OnDraw(UiDrawingContext context)
    {
        if ((Background ?? (UseThemeBackground ? EffectiveTheme.PanelBackground : null)) is { } color)
            context.FillRectangle(Bounds, color);
    }

    private void ArrangeAbsolute(UiRect content, UiElement[] visible)
    {
        foreach (var child in visible)
        {
            var size = child.Measure(content.Inset(child.Margin).Size);
            if (child.HorizontalAlignment == UiAlignment.Stretch)
                size.X = Math.Clamp(content.Width - child.Margin.Horizontal, child.MinimumSize.X, child.MaximumSize.X);
            if (child.VerticalAlignment == UiAlignment.Stretch)
                size.Y = Math.Clamp(content.Height - child.Margin.Vertical, child.MinimumSize.Y, child.MaximumSize.Y);
            var x = content.X + child.Anchor.Factor.X * content.Width + child.Position.X - child.Anchor.Factor.X * size.X;
            var y = content.Y + child.Anchor.Factor.Y * content.Height + child.Position.Y - child.Anchor.Factor.Y * size.Y;
            x += child.Margin.Left - child.Anchor.Factor.X * child.Margin.Horizontal;
            y += child.Margin.Top - child.Anchor.Factor.Y * child.Margin.Vertical;
            if (child.HorizontalAlignment == UiAlignment.Stretch)
                x = content.X + child.Margin.Left;
            if (child.VerticalAlignment == UiAlignment.Stretch)
                y = content.Y + child.Margin.Top;
            child.Arrange(new(x, y, size.X, size.Y));
        }
    }

    private void ArrangeHorizontal(UiRect content, UiElement[] visible)
    {
        if (visible.Length == 0)
            return;
        var gaps = Spacing * (visible.Length - 1);
        var fixedWidth = 0f;
        var stretchCount = 0;
        foreach (var child in visible)
        {
            fixedWidth += child.Margin.Horizontal;
            if (child.HorizontalAlignment == UiAlignment.Stretch)
                stretchCount++;
            else
                fixedWidth += child.Measure(content.Size).X;
        }
        var stretchWidth = stretchCount == 0 ? 0 : MathF.Max(0, (content.Width - gaps - fixedWidth) / stretchCount);
        var x = content.X;
        foreach (var child in visible)
        {
            var width = child.HorizontalAlignment == UiAlignment.Stretch ? stretchWidth : child.Measure(content.Size).X;
            child.ArrangeInSlot(new(x, content.Y, width + child.Margin.Horizontal, content.Height));
            x += width + child.Margin.Horizontal + Spacing;
        }
    }

    private void ArrangeVertical(UiRect content, UiElement[] visible)
    {
        if (visible.Length == 0)
            return;
        var gaps = Spacing * (visible.Length - 1);
        var fixedHeight = 0f;
        var stretchCount = 0;
        foreach (var child in visible)
        {
            fixedHeight += child.Margin.Vertical;
            if (child.VerticalAlignment == UiAlignment.Stretch)
                stretchCount++;
            else
                fixedHeight += child.Measure(content.Size).Y;
        }
        var stretchHeight = stretchCount == 0 ? 0 : MathF.Max(0, (content.Height - gaps - fixedHeight) / stretchCount);
        var y = content.Y;
        foreach (var child in visible)
        {
            var height = child.VerticalAlignment == UiAlignment.Stretch ? stretchHeight : child.Measure(content.Size).Y;
            child.ArrangeInSlot(new(content.X, y, content.Width, height + child.Margin.Vertical));
            y += height + child.Margin.Vertical + Spacing;
        }
    }

    private void ArrangeGrid(UiRect content, UiElement[] visible)
    {
        var columns = Math.Clamp(Columns, 1, Math.Max(1, visible.Length));
        var rows = (int)Math.Ceiling(visible.Length / (float)columns);
        if (rows == 0)
            return;
        var width = MathF.Max(0, (content.Width - Spacing * (columns - 1)) / columns);
        var height = MathF.Max(0, (content.Height - Spacing * (rows - 1)) / rows);
        for (var index = 0; index < visible.Length; index++)
        {
            var column = index % columns;
            var row = index / columns;
            visible[index].ArrangeInSlot(new(
                content.X + column * (width + Spacing),
                content.Y + row * (height + Spacing),
                width,
                height));
        }
    }

    private void ArrangeWrap(UiRect content, UiElement[] visible)
    {
        var x = content.X;
        var y = content.Y;
        var rowHeight = 0f;
        foreach (var child in visible)
        {
            var size = child.Measure(content.Size);
            var width = size.X + child.Margin.Horizontal;
            var height = size.Y + child.Margin.Vertical;
            if (x > content.X && x + width > content.X + content.Width)
            {
                x = content.X;
                y += rowHeight + Spacing;
                rowHeight = 0;
            }
            child.ArrangeInSlot(new(x, y, width, height));
            x += width + Spacing;
            rowHeight = MathF.Max(rowHeight, height);
        }
    }

    private float GridMeasure(Vector2[] desired, UiElement[] visible, bool horizontal)
    {
        var columns = Math.Clamp(Columns, 1, Math.Max(1, visible.Length));
        var rows = (int)Math.Ceiling(visible.Length / (float)columns);
        var groupCount = horizontal ? columns : rows;
        var max = 0f;
        for (var group = 0; group < groupCount; group++)
        {
            var groupMax = 0f;
            var itemsInGroup = horizontal ? rows : columns;
            for (var item = 0; item < itemsInGroup; item++)
            {
                var row = horizontal ? item : group;
                var column = horizontal ? group : item;
                var index = row * columns + column;
                if (index >= desired.Length)
                    break;
                groupMax = MathF.Max(groupMax, horizontal
                    ? desired[index].X + visible[index].Margin.Horizontal
                    : desired[index].Y + visible[index].Margin.Vertical);
            }
            max += groupMax;
        }
        return max + Spacing * Math.Max(0, groupCount - 1);
    }
}
