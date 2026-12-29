using System.Numerics;
using Torch.Animation;

namespace Torch.Cinematics;

public static class CameraTransitions
{
    public static Timeline MoveTo(Camera camera, Vector2 position, float zoom, float duration, Easing easing = Easing.SmoothStep)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(zoom) || zoom <= 0)
            throw new ArgumentOutOfRangeException(nameof(position));
        return new Timeline(duration)
            .Add(new PropertyTrack<Vector2>([new(0, camera.Position, easing), new(duration, position)],
                Vector2.Lerp, value => camera.Position = value))
            .Add(new PropertyTrack<float>([new(0, camera.Zoom, easing), new(duration, zoom)],
                (a, b, t) => a + (b - a) * t, value => camera.Zoom = value));
    }
}
