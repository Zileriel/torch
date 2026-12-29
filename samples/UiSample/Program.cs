using System.Numerics;
using Torch;
using Torch.Animation;
using Torch.UI;

new Engine(new GameConfig { Title = "Torch - Interface Lab", Width = 960, Height = 540, View = new(480, 270) })
    .Run(new InterfaceGame());

sealed class InterfaceGame : Game
{
    private string playerName = "Explorer";
    private float volume = 0.65f;
    private bool music = true;

    protected override void OnStart()
    {
        Scene.Add(new Grid { DrawOrder = -10 });
        Scene.UI.Theme = new() { Accent = new(69, 130, 176), ButtonFocused = new(104, 183, 221) };
        Scene.UI.Root.Add(new UiLabel { Text = "Torch Interface Lab", Position = new(10, 4), Width = 280, Height = 26, FontSize = 20 });
        var tabs = Scene.UI.Root.Add(new UiTabs { Position = new(8, 34), Width = 300, Height = 228, HeaderHeight = 28,
            Background = new(25, 30, 42, 245) });
        var settings = tabs.AddTab("Settings");
        settings.LayoutMode = UiLayoutMode.Vertical;
        settings.Padding = new(8);
        settings.Spacing = 3;
        settings.Add(new UiLabel { Text = "Player name", FontSize = 14, Height = 18 });
        var name = settings.Add(new UiTextField { FontSize = 14, Height = 25, HorizontalAlignment = UiAlignment.Stretch });
        name.BindText(() => playerName, value => playerName = value);
        var volumeLabel = settings.Add(new UiLabel { FontSize = 14, Height = 18 });
        volumeLabel.Bind(() => $"Volume: {volume:P0}", value => volumeLabel.Text = value);
        var slider = settings.Add(new UiSlider { Height = 20, HorizontalAlignment = UiAlignment.Stretch, Tooltip = "Adjust music volume" });
        slider.BindValue(() => volume, value => volume = value);
        var toggle = settings.Add(new UiCheckBox { Text = "Music enabled", Height = 23, FontSize = 14 });
        toggle.BindValue(() => music, value => music = value);
        var quality = settings.Add(new UiDropdown { Height = 24, FontSize = 14, Width = 140 });
        quality.SetItems(["Low", "Medium", "High"]);
        quality.SelectedIndex = 1;
        var dialog = settings.Add(new UiButton { Text = "Open dialog", Height = 25, FontSize = 14 });
        dialog.Clicked += ShowDialog;

        var inventory = tabs.AddTab("Inventory");
        inventory.Add(new UiVirtualList(() => new UiLabel { FontSize = 14 },
            (element, index) => ((UiLabel)element).Text = $"Item {index + 1:N0}")
        { Position = new(8, 8), Width = 280, Height = 180, ItemCount = 100000, ItemHeight = 22 });

        var treePage = tabs.AddTab("Tree");
        var tree = treePage.Add(new UiTreeView { Position = new(8, 8), Width = 280, Height = 180, RowHeight = 24 });
        var root = new UiTreeNode("Scene") { Expanded = true };
        root.Children.Add(new("Camera"));
        root.Children.Add(new("Player"));
        var environment = new UiTreeNode("Environment");
        environment.Children.Add(new("Ground"));
        root.Children.Add(environment);
        tree.SetRoots([root]);

        var world = Scene.Add(new WorldCanvas(new(150, 70)) { Transform = { Position = new(80, -70) } });
        world.Canvas.Root.Add(new UiPanel { Width = 150, Height = 70, Background = new(25, 30, 42, 245), Padding = new(6),
            LayoutMode = UiLayoutMode.Vertical, Spacing = 3 });
        var panel = (UiPanel)world.Canvas.Root.Children[0];
        panel.Add(new UiLabel { Text = "World interface", Height = 18, FontSize = 14 });
        var button = panel.Add(new UiButton { Text = "Pulse", Height = 24, FontSize = 14, HorizontalAlignment = UiAlignment.Stretch });
        button.Clicked += () => panel.AnimateOpacity(0.35f, 0.15f, Easing.QuadraticOut);
        panel.Bind(() => panel.Opacity < 0.4f, done => { if (done) panel.AnimateOpacity(1, 0.3f); });
    }

    private void ShowDialog()
    {
        var dialog = new UiDialog { Width = 220, Height = 100, Opacity = 0 };
        dialog.Add(new UiLabel { Text = "Settings saved", FontSize = 16, Height = 24 });
        var close = dialog.Add(new UiButton { Text = "Close", FontSize = 14, Height = 26, HorizontalAlignment = UiAlignment.Stretch });
        close.Clicked += dialog.Close;
        dialog.Show(Scene.UI);
        dialog.AnimateOpacity(1, 0.2f, Easing.QuadraticOut);
    }

    private sealed class Grid : GameObject
    {
        protected override void OnDraw()
        {
            Draw2D.Rectangle(new(-240, -135), new(480, 270), new(39, 57, 68));
            for (var x = -240; x <= 240; x += 16)
                Draw2D.Line(new(x, -135), new(x, 135), 1, new(47, 68, 78));
            for (var y = -135; y <= 135; y += 16)
                Draw2D.Line(new(-240, y), new(240, y), 1, new(47, 68, 78));
        }
    }
}
