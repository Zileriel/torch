using System.Numerics;
using Torch.UI;

namespace Torch.Tests;

public sealed class UiLayoutTests
{
    [Fact]
    public void CenterAnchorAndVerticalLayoutRespondToViewportChanges()
    {
        using var scene = new Scene(viewportWidth: 800, viewportHeight: 600);
        var menu = scene.UI.Root.Add(new UiPanel
        {
            Width = 240,
            Height = 180,
            Anchor = UiAnchor.Center,
            LayoutMode = UiLayoutMode.Vertical,
            Padding = new(10),
            Spacing = 8
        });
        menu.Add(new UiLabel { Text = "Settings", Height = 24 });
        var start = menu.Add(new UiButton { Text = "Start", Height = 36, HorizontalAlignment = UiAlignment.Stretch });

        scene.UI.Layout(new(800, 600));
        Assert.Equal(new UiRect(280, 210, 240, 180), menu.Bounds);
        Assert.Equal(220, start.Bounds.Width);
        Assert.Equal(10, start.Bounds.X - menu.Bounds.X);

        scene.UI.Layout(new(400, 300));
        Assert.Equal(new UiRect(80, 60, 240, 180), menu.Bounds);
        Assert.Equal(220, start.Bounds.Width);
    }

    [Fact]
    public void GridLayoutPlacesChildrenInEqualCells()
    {
        using var scene = new Scene(viewportWidth: 500, viewportHeight: 300);
        var grid = scene.UI.Root.Add(new UiPanel
        {
            Width = 200,
            Height = 100,
            LayoutMode = UiLayoutMode.Grid,
            Columns = 2,
            Spacing = 4
        });
        var first = grid.Add(new UiButton { Text = "One", HorizontalAlignment = UiAlignment.Stretch, VerticalAlignment = UiAlignment.Stretch });
        var second = grid.Add(new UiButton { Text = "Two", HorizontalAlignment = UiAlignment.Stretch, VerticalAlignment = UiAlignment.Stretch });
        scene.UI.Layout(new(500, 300));

        Assert.Equal(new UiRect(0, 0, 98, 100), first.Bounds);
        Assert.Equal(new UiRect(102, 0, 98, 100), second.Bounds);
    }

    [Fact]
    public void HorizontalLayoutAndSizeConstraintsAllocateSpace()
    {
        using var scene = new Scene(viewportWidth: 300, viewportHeight: 100);
        var row = scene.UI.Root.Add(new UiPanel { Width = 200, Height = 50, LayoutMode = UiLayoutMode.Horizontal, Spacing = 10 });
        var fixedChild = row.Add(new UiButton { Text = "A", Width = 50, Height = 30 });
        var fillChild = row.Add(new UiButton
        {
            Text = "B",
            MinimumSize = new(80, 20),
            MaximumSize = new(120, 40),
            HorizontalAlignment = UiAlignment.Stretch,
            VerticalAlignment = UiAlignment.Stretch
        });

        scene.UI.Layout(new(300, 100));

        Assert.Equal(50, fixedChild.Bounds.Width);
        Assert.Equal(120, fillChild.Bounds.Width);
        Assert.Equal(40, fillChild.Bounds.Height);
    }

    [Fact]
    public void AutoSizedPanelClampsAndReflowsForNarrowerViewport()
    {
        using var scene = new Scene(viewportWidth: 800, viewportHeight: 400);
        var panel = scene.UI.Root.Add(new UiPanel
        {
            MinimumSize = new(200, 100),
            MaximumSize = new(500, 300),
            Anchor = UiAnchor.Center,
            Padding = new(10)
        });
        panel.Add(new UiLabel { Text = new string('x', 100), Height = 30 });

        scene.UI.Layout(new(800, 400));
        Assert.Equal(500, panel.Bounds.Width);
        scene.UI.Layout(new(300, 200));

        Assert.Equal(300, panel.Bounds.Width);
        Assert.Equal(0, panel.Bounds.X);
    }
}

public sealed class UiInputTests
{
    [Fact]
    public void PointerPressAndReleaseFocusesAndActivatesButton()
    {
        using var scene = new Scene(viewportWidth: 200, viewportHeight: 100);
        var button = scene.UI.Root.Add(new UiButton { Text = "Play", Width = 100, Height = 40 });
        var clicks = 0;
        button.Clicked += () => clicks++;

        scene.UI.ProcessInput(new(10, 10), pointerPressed: true, pointerReleased: false, focusDirection: null, activate: false);
        Assert.Same(button, scene.UI.FocusedElement);
        Assert.True(button.IsPressed);
        scene.UI.ProcessInput(new(10, 10), pointerPressed: false, pointerReleased: true, focusDirection: null, activate: false);

        Assert.False(button.IsPressed);
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void KeyboardNavigationSkipsDisabledButtonsAndActivatesFocusedButton()
    {
        using var scene = new Scene(viewportWidth: 200, viewportHeight: 100);
        var first = scene.UI.Root.Add(new UiButton { Text = "First", Width = 80, Height = 30 });
        var disabled = scene.UI.Root.Add(new UiButton { Text = "Disabled", Width = 80, Height = 30, IsEnabled = false });
        var last = scene.UI.Root.Add(new UiButton { Text = "Last", Width = 80, Height = 30 });
        var clicks = 0;
        last.Clicked += () => clicks++;

        scene.UI.ProcessInput(Vector2.Zero, false, false, Key.Tab, false);
        Assert.Same(first, scene.UI.FocusedElement);
        scene.UI.ProcessInput(Vector2.Zero, false, false, Key.Tab, false);
        Assert.Same(last, scene.UI.FocusedElement);
        scene.UI.ProcessInput(Vector2.Zero, false, false, null, true);

        Assert.Equal(1, clicks);
        Assert.NotSame(disabled, scene.UI.FocusedElement);
    }

    [Fact]
    public void RemovingFocusedControlClearsFocus()
    {
        using var scene = new Scene(viewportWidth: 200, viewportHeight: 100);
        var button = scene.UI.Root.Add(new UiButton { Text = "Play", Width = 100, Height = 40 });
        scene.UI.ProcessInput(Vector2.Zero, false, false, Key.Tab, false);

        Assert.True(scene.UI.Root.Remove(button));

        Assert.Null(scene.UI.FocusedElement);
    }

    [Fact]
    public void PointerEventsBubbleToParentPanels()
    {
        using var scene = new Scene(viewportWidth: 200, viewportHeight: 100);
        var panel = scene.UI.Root.Add(new UiPanel { Width = 120, Height = 60 });
        panel.Add(new UiLabel { Text = "Target", Width = 100, Height = 40 });
        var received = false;
        panel.PointerPressed += pointerEvent => received = pointerEvent.Position == new Vector2(10, 10);

        scene.UI.ProcessInput(new(10, 10), pointerPressed: true, pointerReleased: false, focusDirection: null, activate: false);

        Assert.True(received);
    }
}
