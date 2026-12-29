using System.Numerics;

namespace Torch.UI;

public sealed class UiTextField : UiElement
{
    private string text = string.Empty;
    private int caret;
    private int? anchor;
    private int firstVisible;
    private int maximumLength = 256;

    public UiTextField() => IsFocusable = true;

    public string Text
    {
        get => text;
        set
        {
            value ??= string.Empty;
            if (text == value)
                return;
            text = value;
            caret = Math.Min(caret, text.Length);
            anchor = null;
            TextChanged?.Invoke(text);
        }
    }

    public string Placeholder { get; set; } = string.Empty;
    public int FontSize { get; set; } = 20;
    public int MaximumLength
    {
        get => maximumLength;
        set => maximumLength = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }
    public int Caret => caret;
    public event Action<string>? TextChanged;

    public UiTwoWayBinding<string> BindText(Func<string> read, Action<string> write) =>
        BindTwoWay(read, value => Text = value, write, handler => TextChanged += handler, handler => TextChanged -= handler);

    protected override Vector2 MeasureContent(Vector2 availableSize) => new(MathF.Min(240, availableSize.X), FontSize + 16);

    protected override void OnDraw(UiDrawingContext context)
    {
        var theme = EffectiveTheme;
        context.FillRectangle(Bounds, theme.FieldBackground);
        if (HasFocus)
            context.FillRectangle(new(Bounds.X, Bounds.Y + Bounds.Height - 2, Bounds.Width, 2), theme.Accent);
        var y = (int)(Bounds.Y + (Bounds.Height - FontSize) / 2);
        var characterWidth = MathF.Max(1, FontSize * 0.62f);
        var capacity = Math.Max(1, (int)((Bounds.Width - 16) / characterWidth));
        firstVisible = Math.Clamp(firstVisible, 0, text.Length);
        if (caret < firstVisible)
            firstVisible = caret;
        if (caret > firstVisible + capacity)
            firstVisible = caret - capacity;
        if (firstVisible > 0 && firstVisible < text.Length && char.IsLowSurrogate(text[firstVisible]))
            firstVisible--;
        context.PushClip(Bounds);
        try
        {
            if (HasFocus && HasSelection)
            {
                var (start, length) = Selection;
                var left = Bounds.X + 8 + (start - firstVisible) * characterWidth;
                context.FillRectangle(new(left, y, length * characterWidth, FontSize), theme.Accent);
            }
            var displayed = text.Length == 0 ? Placeholder : text[firstVisible..];
            context.DrawText(displayed, (int)Bounds.X + 8, y, FontSize, text.Length == 0 ? theme.MutedText : theme.Text);
            if (HasFocus)
                context.FillRectangle(new(Bounds.X + 8 + (caret - firstVisible) * characterWidth, y, 1, FontSize), theme.Text);
        }
        finally
        {
            context.PopClip();
        }
    }

    protected override void OnPointerDown(UiPointerEvent pointerEvent)
    {
        caret = PointerIndex(pointerEvent.Position);
        anchor = caret;
        SetPressed(true);
        pointerEvent.Handled = true;
    }

    protected override void OnPointerMove(UiPointerEvent pointerEvent)
    {
        if (IsPressed)
            caret = PointerIndex(pointerEvent.Position);
    }

    protected override void OnPointerUp(UiPointerEvent pointerEvent) => SetPressed(false);
    protected override void OnFocusChanged(bool focused)
    {
        if (!focused)
        {
            anchor = null;
            SetPressed(false);
        }
    }

    protected override bool OnNavigate(Key key) => NavigateCaret(key, false);

    internal bool NavigateCaret(Key key, bool extend)
    {
        if (key is not (Key.Left or Key.Right))
            return false;
        if (extend)
            anchor ??= caret;
        else if (HasSelection)
        {
            var (start, length) = Selection;
            caret = key == Key.Left ? start : start + length;
            anchor = null;
            return true;
        }
        else
            anchor = null;
        caret = key == Key.Left ? Previous(caret) : Next(caret);
        return true;
    }

    protected override void OnTextInput(string input, IReadOnlyList<Key> keys, bool control)
    {
        if (!IsEnabledInTree)
            return;
        if (control)
        {
            if (keys.Contains(Key.A)) { anchor = 0; caret = text.Length; }
            if (HasSelection && (keys.Contains(Key.C) || keys.Contains(Key.X)))
            {
                var (start, length) = Selection;
                Input.ClipboardText = text.Substring(start, length);
                if (keys.Contains(Key.X))
                    Replace(start, length, string.Empty);
            }
            if (keys.Contains(Key.V))
            {
                var value = Input.ClipboardText;
                if (!string.IsNullOrEmpty(value))
                    Insert(new string(value.Where(character => !char.IsControl(character)).ToArray()));
            }
            return;
        }
        foreach (var key in keys)
        {
            if (key == Key.Home) { caret = 0; anchor = null; }
            if (key == Key.End) { caret = text.Length; anchor = null; }
            if (key is Key.Backspace or Key.Delete)
            {
                if (HasSelection) { var (start, length) = Selection; Replace(start, length, string.Empty); }
                else if (key == Key.Backspace) { var start = Previous(caret); Replace(start, caret - start, string.Empty); }
                else Replace(caret, Next(caret) - caret, string.Empty);
            }
        }
        if (input.Length > 0)
            Insert(input);
    }

    private bool HasSelection => anchor is { } start && start != caret;
    private (int Start, int Length) Selection => (Math.Min(anchor ?? caret, caret), Math.Abs((anchor ?? caret) - caret));
    private int Previous(int index) => index <= 0 ? 0 : index >= 2 && char.IsLowSurrogate(text[index - 1]) ? index - 2 : index - 1;
    private int Next(int index) => index >= text.Length ? text.Length : char.IsHighSurrogate(text[index]) && index + 1 < text.Length ? index + 2 : index + 1;
    private int PointerIndex(Vector2 point)
    {
        var index = Math.Clamp(firstVisible + (int)MathF.Round((point.X - Bounds.X - 8) / MathF.Max(1, FontSize * 0.62f)), 0, text.Length);
        return index > 0 && index < text.Length && char.IsLowSurrogate(text[index]) ? index - 1 : index;
    }

    private void Insert(string value)
    {
        var (start, length) = Selection;
        var available = Math.Max(0, MaximumLength - (text.Length - length));
        var count = Math.Min(available, value.Length);
        if (count > 0 && count < value.Length && char.IsHighSurrogate(value[count - 1]))
            count--;
        if (count > 0)
            Replace(start, length, value[..count]);
    }

    private void Replace(int start, int length, string value)
    {
        Text = text.Remove(start, length).Insert(start, value);
        caret = start + value.Length;
        anchor = null;
    }
}
