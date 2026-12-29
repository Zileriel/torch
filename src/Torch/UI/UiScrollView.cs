using System.Numerics;

namespace Torch.UI;

public class UiScrollView : UiPanel
{
    private Vector2 offset;
    private Vector2 contentSize;

    public UiScrollView()
    {
        ClipToBounds = true;
        Content = Add(new UiPanel());
    }

    public UiPanel Content { get; }
    public Vector2 ContentSize
    {
        get => contentSize;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || value.X < 0 || value.Y < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            contentSize = value;
        }
    }
    public float ScrollStep { get; set; } = 32;
    public Vector2 ScrollOffset
    {
        get => offset;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
                throw new ArgumentOutOfRangeException(nameof(value));
            offset = Vector2.Max(Vector2.Zero, value);
        }
    }

    protected override void OnArrange(UiRect bounds)
    {
        var viewport = bounds.Inset(Padding);
        var size = Vector2.Max(viewport.Size, ContentSize);
        offset = Vector2.Clamp(offset, Vector2.Zero, size - viewport.Size);
        Content.Arrange(new(viewport.X - offset.X, viewport.Y - offset.Y, size.X, size.Y));
    }

    protected override void OnScroll(UiScrollEvent scrollEvent)
    {
        var previous = offset;
        ScrollOffset = offset - new Vector2(0, scrollEvent.Delta * ScrollStep);
        var viewport = Bounds.Inset(Padding);
        offset = Vector2.Clamp(offset, Vector2.Zero, Vector2.Max(Vector2.Zero, ContentSize - viewport.Size));
        scrollEvent.Handled = offset != previous;
    }

    protected override bool HitTestPriority(Vector2 point) => HasVerticalBar && point.X >= Bounds.X + Bounds.Width - 8;

    protected override void OnAfterDraw(UiDrawingContext context)
    {
        if (!HasVerticalBar)
            return;
        var viewport = Bounds.Inset(Padding);
        var thumb = Thumb(viewport);
        context.FillRectangle(new(viewport.X + viewport.Width - 6, viewport.Y, 6, viewport.Height), EffectiveTheme.ProgressTrack);
        context.FillRectangle(thumb, IsPressed ? EffectiveTheme.Accent : EffectiveTheme.ButtonFocused);
    }

    protected override void OnPointerDown(UiPointerEvent pointerEvent)
    {
        if (!HitTestPriority(pointerEvent.Position))
        {
            base.OnPointerDown(pointerEvent);
            return;
        }
        SetPressed(true);
        SetScrollFromPointer(pointerEvent.Position);
        pointerEvent.Handled = true;
    }

    protected override void OnPointerMove(UiPointerEvent pointerEvent)
    {
        if (IsPressed)
        {
            SetScrollFromPointer(pointerEvent.Position);
            pointerEvent.Handled = true;
        }
    }

    protected override void OnPointerUp(UiPointerEvent pointerEvent)
    {
        SetPressed(false);
        base.OnPointerUp(pointerEvent);
    }

    private bool HasVerticalBar => Bounds.Height > 0 && ContentSize.Y > Bounds.Inset(Padding).Height;

    private UiRect Thumb(UiRect viewport)
    {
        var height = MathF.Min(viewport.Height, MathF.Max(16, viewport.Height * viewport.Height / ContentSize.Y));
        var fraction = Math.Clamp(offset.Y / (ContentSize.Y - viewport.Height), 0, 1);
        return new(viewport.X + viewport.Width - 6, viewport.Y + fraction * (viewport.Height - height), 6, height);
    }

    private void SetScrollFromPointer(Vector2 point)
    {
        var viewport = Bounds.Inset(Padding);
        var thumb = Thumb(viewport);
        var travel = viewport.Height - thumb.Height;
        if (travel > 0)
            offset.Y = Math.Clamp((point.Y - viewport.Y - thumb.Height / 2) / travel, 0, 1) * (ContentSize.Y - viewport.Height);
    }

    public void Reveal(UiElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var viewport = Bounds.Inset(Padding);
        var bounds = element.Bounds;
        var delta = new Vector2(bounds.X < viewport.X ? bounds.X - viewport.X : MathF.Max(0, bounds.X + bounds.Width - viewport.X - viewport.Width),
            bounds.Y < viewport.Y ? bounds.Y - viewport.Y : MathF.Max(0, bounds.Y + bounds.Height - viewport.Y - viewport.Height));
        ScrollOffset += delta;
    }
}

public sealed class UiVirtualList : UiScrollView
{
    private readonly List<UiElement> pool = [];
    private readonly List<int> indices = [];
    private readonly Func<UiElement> create;
    private readonly Action<UiElement, int> bind;
    private float itemHeight = 32;
    private int itemCount;

    public UiVirtualList(Func<UiElement> create, Action<UiElement, int> bind)
    {
        this.create = create ?? throw new ArgumentNullException(nameof(create));
        this.bind = bind ?? throw new ArgumentNullException(nameof(bind));
    }

    public int ItemCount
    {
        get => itemCount;
        set => itemCount = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    public float ItemHeight
    {
        get => itemHeight;
        set => itemHeight = float.IsFinite(value) && value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    public void Refresh() => indices.Clear();

    protected override void OnArrange(UiRect bounds)
    {
        var viewport = bounds.Inset(Padding);
        ContentSize = new(viewport.Width, ItemCount * ItemHeight);
        base.OnArrange(bounds);
        var first = Math.Min(ItemCount, (int)(ScrollOffset.Y / ItemHeight));
        var needed = Math.Min(ItemCount - first, (int)MathF.Ceiling(viewport.Height / ItemHeight) + 1);
        while (pool.Count < needed)
            pool.Add(Content.Add(create()));
        while (indices.Count < pool.Count)
            indices.Add(-1);
        for (var index = 0; index < pool.Count; index++)
        {
            var element = pool[index];
            element.IsVisible = index < needed;
            if (!element.IsVisible)
                continue;
            var item = first + index;
            element.Position = new(0, item * ItemHeight);
            element.Width = viewport.Width;
            element.Height = ItemHeight;
            if (indices[index] != item)
            {
                bind(element, item);
                indices[index] = item;
            }
        }
        Content.Arrange(Content.Bounds);
    }
}
