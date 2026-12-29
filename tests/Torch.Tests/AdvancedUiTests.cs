using System.Numerics;
using Torch.Animation;
using Torch.UI;

namespace Torch.Tests;

public sealed class AdvancedUiTests
{
    [Fact]
    public void VirtualListReusesVisibleRowsWhenScrolling()
    {
        using var scene = new Scene(viewportWidth: 200, viewportHeight: 100);
        var bound = new List<int>();
        var list = scene.UI.Root.Add(new UiVirtualList(() => new UiLabel(), (element, index) =>
        {
            ((UiLabel)element).Text = index.ToString();
            bound.Add(index);
        }) { Width = 100, Height = 60, ItemCount = 10000, ItemHeight = 20 });
        scene.UI.Layout(new(200, 100));
        Assert.Equal(4, list.Content.Children.Count);
        var first = list.Content.Children[0];
        list.ScrollOffset = new(0, 200);
        scene.UI.Layout(new(200, 100));
        Assert.Same(first, list.Content.Children[0]);
        Assert.Equal("10", ((UiLabel)first).Text);
        Assert.Contains(13, bound);
        var count = bound.Count;
        scene.UI.Layout(new(200, 100));
        Assert.Equal(count, bound.Count);
    }

    [Fact]
    public void ScrollViewClipsPointerHitsAndHandlesWheel()
    {
        using var scene = new Scene(viewportWidth: 200, viewportHeight: 120);
        var scroll = scene.UI.Root.Add(new UiScrollView { Width = 100, Height = 50, ContentSize = new(100, 200), ScrollStep = 20 });
        var button = scroll.Content.Add(new UiButton { Position = new(0, 80), Width = 90, Height = 20 });
        var clicks = 0;
        button.Clicked += () => clicks++;
        scene.UI.ProcessInput(new(10, 85), true, false, null, false);
        scene.UI.ProcessInput(new(10, 85), false, true, null, false);
        Assert.Equal(0, clicks);
        scene.UI.ProcessInput(new(10, 10), false, false, null, false, wheel: -1);
        Assert.Equal(20, scroll.ScrollOffset.Y);
        scene.UI.ProcessInput(new(97, 45), true, false, null, false);
        scene.UI.ProcessInput(new(97, 49), false, true, null, false);
        Assert.True(scroll.ScrollOffset.Y > 100);
    }

    [Fact]
    public void NavigationUsesDeadZoneAndRepeatsHeldInput()
    {
        var navigation = new UiNavigation();
        Assert.Null(navigation.ReadStick(new(0.3f, 0), 0.01f));
        Assert.Equal(Key.Right, navigation.ReadStick(new(0.8f, 0), 0.01f));
        Assert.Null(navigation.ReadStick(new(0.5f, 0), 0.1f));
        Assert.Equal(Key.Right, navigation.ReadStick(new(0.5f, 0), 0.3f));
        Assert.Null(navigation.ReadStick(Vector2.Zero, 0.01f));
        Assert.True(navigation.RepeatKey(Key.Backspace, true, true, 0));
        Assert.False(navigation.RepeatKey(Key.Backspace, true, false, 0.1f));
        Assert.True(navigation.RepeatKey(Key.Backspace, true, false, 0.4f));
    }

    [Fact]
    public void TextFieldEditsSelectionAndTwoWayBinding()
    {
        using var scene = new Scene(viewportWidth: 200, viewportHeight: 100);
        var model = "Ada";
        var field = scene.UI.Root.Add(new UiTextField { Width = 120, Height = 32 });
        using var binding = field.BindText(() => model, value => model = value);
        scene.UI.SetFocus(field);
        scene.UI.ProcessInput(Vector2.Zero, false, false, null, false, keys: [Key.A], control: true);
        scene.UI.ProcessInput(Vector2.Zero, false, false, null, false, text: "Grace");
        Assert.Equal("Grace", model);
        scene.UI.ProcessInput(Vector2.Zero, false, false, Key.Left, false, reverse: true);
        scene.UI.ProcessInput(Vector2.Zero, false, false, null, false, keys: [Key.Backspace]);
        Assert.Equal("Grac", model);
        model = "Lin";
        scene.UI.UpdateElements(0.1f);
        Assert.Equal("Lin", field.Text);
    }

    [Fact]
    public void SliderRespondsToDragAndKeyboard()
    {
        using var scene = new Scene(viewportWidth: 200, viewportHeight: 100);
        var slider = scene.UI.Root.Add(new UiSlider { Width = 100, Height = 24, Step = 0.1f });
        scene.UI.ProcessInput(new(25, 10), true, false, null, false);
        scene.UI.ProcessInput(new(80, 10), false, false, null, false);
        scene.UI.ProcessInput(new(80, 10), false, true, Key.Right, false);
        Assert.Equal(0.9f, slider.Value, 3);
    }

    [Fact]
    public void DialogTrapsFocusAndRestoresItWhenClosed()
    {
        using var scene = new Scene(viewportWidth: 300, viewportHeight: 200);
        var button = scene.UI.Root.Add(new UiButton { Width = 80, Height = 30 });
        var clicks = 0;
        button.Clicked += () => clicks++;
        scene.UI.SetFocus(button);
        var dialog = new UiDialog { Width = 120, Height = 80 };
        var close = dialog.Add(new UiButton { Text = "Close", Height = 24 });
        dialog.Show(scene.UI);
        Assert.Same(close, scene.UI.FocusedElement);
        scene.UI.ProcessInput(new(5, 5), true, false, null, false);
        scene.UI.ProcessInput(new(5, 5), false, true, null, false);
        Assert.Equal(0, clicks);
        dialog.Close();
        Assert.Same(button, scene.UI.FocusedElement);
    }

    [Fact]
    public void ScaleTabsAndDockLayoutUseLogicalCoordinates()
    {
        using var scene = new Scene(viewportWidth: 400, viewportHeight: 240);
        scene.UI.Scale = 2;
        var dock = scene.UI.Root.Add(new UiDockPanel { HorizontalAlignment = UiAlignment.Stretch, VerticalAlignment = UiAlignment.Stretch });
        var top = dock.Add(new UiPanel { Dock = UiDock.Top, Height = 20 });
        var tabs = dock.Add(new UiTabs { Dock = UiDock.Fill });
        var first = tabs.AddTab("First");
        var second = tabs.AddTab("Second");
        scene.UI.Layout(new(400, 240));
        Assert.Equal(new UiRect(0, 0, 200, 20), top.Bounds);
        Assert.Equal(new UiRect(0, 20, 200, 100), tabs.Bounds);
        Assert.True(first.IsVisible);
        tabs.SelectedIndex = 1;
        Assert.False(first.IsVisible);
        Assert.True(second.IsVisible);
    }

    [Fact]
    public void HiddenElementCanBindVisibilityAndAnimateOpacity()
    {
        using var scene = new Scene();
        var visible = false;
        var label = scene.UI.Root.Add(new UiLabel());
        label.Bind(() => visible, value => label.IsVisible = value);
        visible = true;
        scene.UI.UpdateElements(0.1f);
        Assert.True(label.IsVisible);
        label.AnimateOpacity(0, 1, Easing.Linear);
        scene.UI.UpdateElements(0.5f);
        Assert.Equal(0.5f, label.Opacity, 3);
    }

    [Fact]
    public void WorldCanvasOwnsItsUiAndValidatesSize()
    {
        using var scene = new Scene();
        var world = scene.Add(new WorldCanvas(new(100, 50)));
        world.Canvas.Root.Add(new UiButton { Width = 50, Height = 20 });
        Assert.Equal(new Vector2(100, 50), world.Canvas.ViewportSize);
        Assert.Throws<ArgumentOutOfRangeException>(() => world.Size = new(0, 50));
    }
}
