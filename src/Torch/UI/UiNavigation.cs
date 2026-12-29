using System.Numerics;

namespace Torch.UI;

internal sealed class UiNavigation
{
    private Key? stickDirection;
    private float repeatTime;
    private readonly Dictionary<Key, float> keyRepeats = [];

    public Key? ReadStick(Vector2 stick, float deltaTime)
    {
        var strength = MathF.Max(MathF.Abs(stick.X), MathF.Abs(stick.Y));
        if (strength < (stickDirection is null ? 0.6f : 0.4f))
        {
            stickDirection = null;
            return null;
        }
        var direction = MathF.Abs(stick.X) > MathF.Abs(stick.Y)
            ? stick.X < 0 ? Key.Left : Key.Right
            : stick.Y < 0 ? Key.Up : Key.Down;
        if (direction != stickDirection)
        {
            stickDirection = direction;
            repeatTime = 0.35f;
            return direction;
        }
        repeatTime -= deltaTime;
        if (repeatTime > 0)
            return null;
        repeatTime = 0.12f;
        return direction;
    }

    public bool RepeatKey(Key key, bool down, bool pressed, float deltaTime)
    {
        if (!down)
        {
            keyRepeats.Remove(key);
            return false;
        }
        if (pressed || !keyRepeats.TryGetValue(key, out var remaining))
        {
            keyRepeats[key] = 0.4f;
            return true;
        }
        remaining -= deltaTime;
        keyRepeats[key] = remaining <= 0 ? 0.06f : remaining;
        return remaining <= 0;
    }
}
