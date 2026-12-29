namespace Torch.Animation;

public enum Easing
{
    Linear,
    QuadraticIn,
    QuadraticOut,
    QuadraticInOut,
    CubicIn,
    CubicOut,
    CubicInOut,
    SmoothStep
}

public static class EasingFunctions
{
    public static float Evaluate(Easing easing, float amount)
    {
        var t = Math.Clamp(amount, 0, 1);
        return easing switch
        {
            Easing.Linear => t,
            Easing.QuadraticIn => t * t,
            Easing.QuadraticOut => 1 - (1 - t) * (1 - t),
            Easing.QuadraticInOut => t < 0.5f ? 2 * t * t : 1 - MathF.Pow(-2 * t + 2, 2) / 2,
            Easing.CubicIn => t * t * t,
            Easing.CubicOut => 1 - MathF.Pow(1 - t, 3),
            Easing.CubicInOut => t < 0.5f ? 4 * t * t * t : 1 - MathF.Pow(-2 * t + 2, 3) / 2,
            Easing.SmoothStep => t * t * (3 - 2 * t),
            _ => throw new ArgumentOutOfRangeException(nameof(easing))
        };
    }
}
