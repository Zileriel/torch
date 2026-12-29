namespace Torch.UI;

public sealed class UiTabs : UiPanel
{
    private readonly UiPanel headers;
    private readonly UiPanel pages;
    private readonly List<UiPanel> tabs = [];
    private readonly List<UiButton> buttons = [];
    private int selected = -1;

    public UiTabs()
    {
        headers = Add(new UiPanel { LayoutMode = UiLayoutMode.Horizontal, Spacing = 4 });
        pages = Add(new UiPanel());
    }

    public float HeaderHeight { get; set; } = 36;
    public int SelectedIndex
    {
        get => selected;
        set
        {
            if (value < 0 || value >= tabs.Count)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (selected == value)
                return;
            selected = value;
            for (var index = 0; index < tabs.Count; index++)
            {
                tabs[index].IsVisible = index == selected;
                buttons[index].IsSelected = index == selected;
            }
            SelectionChanged?.Invoke(value);
        }
    }
    public event Action<int>? SelectionChanged;

    public UiPanel AddTab(string title)
    {
        var index = tabs.Count;
        var button = headers.Add(new UiButton { Text = title, Height = HeaderHeight,
            HorizontalAlignment = UiAlignment.Stretch, VerticalAlignment = UiAlignment.Stretch });
        buttons.Add(button);
        button.IsSelected = index == 0;
        button.Clicked += () => SelectedIndex = index;
        var page = pages.Add(new UiPanel { HorizontalAlignment = UiAlignment.Stretch, VerticalAlignment = UiAlignment.Stretch,
            IsVisible = index == 0 });
        tabs.Add(page);
        if (selected < 0)
            selected = 0;
        return page;
    }

    protected override void OnArrange(UiRect bounds)
    {
        var content = bounds.Inset(Padding);
        var height = Math.Clamp(HeaderHeight, 0, content.Height);
        headers.Arrange(new(content.X, content.Y, content.Width, height));
        var pageBounds = new UiRect(content.X, content.Y + height, content.Width, content.Height - height);
        pages.Arrange(pageBounds);
        foreach (var page in tabs)
            if (page.IsVisible)
                page.Arrange(pageBounds);
    }
}
