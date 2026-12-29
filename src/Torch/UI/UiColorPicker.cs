namespace Torch.UI;

public sealed class UiColorPicker : UiPanel
{
    private readonly UiSlider red;
    private readonly UiSlider green;
    private readonly UiSlider blue;
    private bool updating;
    private Color value = Color.White;

    public UiColorPicker()
    {
        LayoutMode = UiLayoutMode.Vertical;
        Spacing = 4;
        red = AddChannel("Red");
        green = AddChannel("Green");
        blue = AddChannel("Blue");
        Value = Color.White;
    }

    public Color Value
    {
        get => value;
        set
        {
            if (this.value == value && red.Value == value.R && green.Value == value.G && blue.Value == value.B)
                return;
            var changed = this.value != value;
            this.value = value;
            updating = true;
            red.Value = value.R;
            green.Value = value.G;
            blue.Value = value.B;
            updating = false;
            if (changed)
                ValueChanged?.Invoke(value);
        }
    }

    public event Action<Color>? ValueChanged;

    private UiSlider AddChannel(string name)
    {
        Add(new UiLabel { Text = name, Height = 18, FontSize = 14 });
        var slider = Add(new UiSlider { Maximum = 255, Step = 1, Height = 20, HorizontalAlignment = UiAlignment.Stretch });
        slider.ValueChanged += _ =>
        {
            if (!updating)
                Value = new((byte)red.Value, (byte)green.Value, (byte)blue.Value, value.A);
        };
        return slider;
    }
}
