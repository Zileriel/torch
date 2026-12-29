using System.Numerics;
using Torch;

namespace Courtyard;

public sealed class Explorer : GameObject
{
    [Torch.Tooling.EditorProperty(Minimum = 0)]
    public float Speed { get; set; } = 150;

    protected override void OnUpdate(float deltaTime)
    {
        // Read input and move the explorer here.
        _ = deltaTime;
    }
}
