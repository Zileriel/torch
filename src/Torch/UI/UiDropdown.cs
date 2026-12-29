namespace Torch.UI;

public sealed class UiDropdown : UiButton
{
    private string[] items = [];
    private int selected = -1;
    private UiScrollView? popup;
    private UiCanvas? owner;

    public UiDropdown() => Clicked += Toggle;

    public IReadOnlyList<string> Items => items;
    public int SelectedIndex
    {
        get => selected;
        set
        {
            if (value < -1 || value >= items.Length)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (selected == value)
                return;
            selected = value;
            Text = selected < 0 ? "Select" : items[selected];
            SelectionChanged?.Invoke(selected);
        }
    }
    public event Action<int>? SelectionChanged;

    public void SetItems(IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Close();
        items = values.ToArray();
        selected = -1;
        Text = "Select";
    }

    protected override void OnDetached() => Close();

    private void Toggle()
    {
        if (popup is not null)
        {
            Close();
            return;
        }
        if (Canvas is not { } canvas || items.Length == 0)
            return;
        owner = canvas;
        var rowHeight = MathF.Max(24, Bounds.Height);
        var height = MathF.Min(items.Length * rowHeight, MathF.Max(rowHeight, canvas.LayoutSize.Y / 2));
        var y = Math.Clamp(Bounds.Y + Bounds.Height, 0, MathF.Max(0, canvas.LayoutSize.Y - height));
        popup = canvas.PopupHost.Add(new UiScrollView { Position = new(Bounds.X, y), Width = Bounds.Width, Height = height,
            Background = canvas.Theme.FieldBackground, ContentSize = new(Bounds.Width, items.Length * rowHeight) });
        UiButton? focus = null;
        for (var index = 0; index < items.Length; index++)
        {
            var item = index;
            var button = popup.Content.Add(new UiButton { Text = items[index], Position = new(0, index * rowHeight),
                Width = Bounds.Width, Height = rowHeight, FontSize = FontSize });
            button.Clicked += () => { SelectedIndex = item; Close(); canvas.SetFocus(this); };
            if (index == selected)
                focus = button;
        }
        canvas.PointerPressed += OnPointerPressedOutside;
        canvas.CancelPressed += Close;
        if (focus is not null)
        {
            popup.ScrollOffset = new(0, Math.Max(0, selected * rowHeight - height + rowHeight));
            canvas.SetFocus(focus);
        }
    }

    private void OnPointerPressedOutside(System.Numerics.Vector2 point)
    {
        if (popup is not null && !popup.Bounds.Contains(point) && !Bounds.Contains(point))
            Close();
    }

    private void Close()
    {
        if (owner is { } canvas)
        {
            canvas.PointerPressed -= OnPointerPressedOutside;
            canvas.CancelPressed -= Close;
        }
        if (popup is { } panel)
        {
            popup = null;
            panel.Remove();
        }
        owner = null;
    }
}
