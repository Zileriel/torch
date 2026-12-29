using System.Numerics;

namespace Torch.UI;

public sealed class UiCheckBox : UiButton
{
    private bool value;

    public UiCheckBox() => Clicked += () => Value = !Value;

    public bool Value
    {
        get => value;
        set
        {
            if (this.value == value)
                return;
            this.value = value;
            ValueChanged?.Invoke(value);
        }
    }

    public event Action<bool>? ValueChanged;
    public UiTwoWayBinding<bool> BindValue(Func<bool> read, Action<bool> write) =>
        BindTwoWay(read, value => Value = value, write, handler => ValueChanged += handler, handler => ValueChanged -= handler);

    protected override void OnDraw(UiDrawingContext context)
    {
        var theme = EffectiveTheme;
        var side = MathF.Min(Bounds.Height - 4, FontSize + 4);
        var box = new UiRect(Bounds.X + 2, Bounds.Y + (Bounds.Height - side) / 2, MathF.Max(0, side), MathF.Max(0, side));
        context.FillRectangle(box, HasFocus ? theme.Accent : theme.ButtonBackground);
        if (Value)
            context.FillRectangle(new(box.X + 4, box.Y + 4, MathF.Max(0, side - 8), MathF.Max(0, side - 8)), theme.ProgressFill);
        context.DrawText(Text, (int)(box.X + side + 8), (int)(Bounds.Y + (Bounds.Height - FontSize) / 2), FontSize, theme.Text);
    }
}

public sealed class UiSlider : UiElement
{
    private float value;
    private float minimum;
    private float maximum = 1;

    public UiSlider() => IsFocusable = true;
    public float Minimum
    {
        get => minimum;
        set
        {
            if (!float.IsFinite(value) || value >= maximum)
                throw new ArgumentOutOfRangeException(nameof(value));
            minimum = value;
            Value = this.value;
        }
    }
    public float Maximum
    {
        get => maximum;
        set
        {
            if (!float.IsFinite(value) || value <= minimum)
                throw new ArgumentOutOfRangeException(nameof(value));
            maximum = value;
            Value = this.value;
        }
    }
    public float Step { get; set; } = 0.05f;
    public float Value
    {
        get => value;
        set
        {
            if (!float.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            var next = Math.Clamp(value, minimum, maximum);
            if (this.value == next)
                return;
            this.value = next;
            ValueChanged?.Invoke(next);
        }
    }
    public event Action<float>? ValueChanged;
    public UiTwoWayBinding<float> BindValue(Func<float> read, Action<float> write) =>
        BindTwoWay(read, value => Value = value, write, handler => ValueChanged += handler, handler => ValueChanged -= handler);

    protected override Vector2 MeasureContent(Vector2 availableSize) => new(MathF.Min(180, availableSize.X), 24);

    protected override void OnDraw(UiDrawingContext context)
    {
        var theme = EffectiveTheme;
        var ratio = (value - minimum) / (maximum - minimum);
        var y = Bounds.Y + Bounds.Height / 2;
        context.FillRectangle(new(Bounds.X, y - 2, Bounds.Width, 4), theme.ProgressTrack);
        context.FillRectangle(new(Bounds.X, y - 2, Bounds.Width * ratio, 4), theme.ProgressFill);
        context.FillRectangle(new(Bounds.X + Bounds.Width * ratio - 4, y - 8, 8, 16), HasFocus ? theme.Accent : theme.Text);
    }

    protected override void OnPointerDown(UiPointerEvent pointerEvent)
    {
        SetPressed(true);
        SetFromPointer(pointerEvent.Position);
        pointerEvent.Handled = true;
    }
    protected override void OnPointerMove(UiPointerEvent pointerEvent)
    {
        if (IsPressed)
            SetFromPointer(pointerEvent.Position);
        pointerEvent.Handled = true;
    }
    protected override void OnPointerUp(UiPointerEvent pointerEvent) { SetPressed(false); pointerEvent.Handled = true; }
    protected override bool OnNavigate(Key key)
    {
        if (key is not (Key.Left or Key.Right))
            return false;
        Value += key == Key.Left ? -Step : Step;
        return true;
    }

    private void SetFromPointer(Vector2 point)
    {
        if (Bounds.Width > 0)
            Value = minimum + Math.Clamp((point.X - Bounds.X) / Bounds.Width, 0, 1) * (maximum - minimum);
    }
}
