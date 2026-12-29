namespace Torch;

public sealed record GameConfig
{
    public string Title { get; init; } = "Torch Game";
    public int Width { get; init; } = 960;
    public int Height { get; init; } = 540;
    public int TargetFramesPerSecond { get; init; } = 60;
    public double FixedStep { get; init; } = 1.0 / 60.0;
    public string AssetDirectory { get; init; } = "assets";
    public ViewSettings? View { get; init; }
    public IReadOnlyList<Torch.Plugins.ITorchPlugin> Plugins { get; init; } = [];
    public bool Resizable { get; init; } = true;
    /// <summary>Enables the line-based editor inspection channel when requested by the editor.</summary>
    public bool EnableEditorInspection { get; init; }
}
