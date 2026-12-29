namespace Torch.UI;

public sealed class UiDialog : UiPanel
{
    public UiDialog()
    {
        Anchor = UiAnchor.Center;
        LayoutMode = UiLayoutMode.Vertical;
        Padding = new(16);
        Spacing = 8;
        Background = new(25, 30, 42);
    }

    public event Action? Closed;
    public void Show(UiCanvas canvas) => canvas.ShowDialog(this);
    public void Close() => (Canvas ?? throw new InvalidOperationException("The dialog is not shown.")).CloseDialog(this);
    internal void NotifyClosed() => Closed?.Invoke();
}
