using System.Numerics;

namespace Torch;

public sealed class Light2D : GameObject
{
    private float radius = 160;
    private float intensity = 1;

    public Color Color { get; set; } = Color.White;
    public float Radius
    {
        get => radius;
        set
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            radius = value;
        }
    }
    public float Intensity
    {
        get => intensity;
        set
        {
            if (!float.IsFinite(value) || value is < 0 or > 1)
                throw new ArgumentOutOfRangeException(nameof(value));
            intensity = value;
        }
    }
    public bool CastShadows { get; set; } = true;
}

public sealed class ShadowCaster : GameObject
{
    private readonly Vector2[] vertices;

    public ShadowCaster(IEnumerable<Vector2> vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        this.vertices = vertices.ToArray();
        if (this.vertices.Length < 3 || this.vertices.Any(point => !float.IsFinite(point.X) || !float.IsFinite(point.Y)))
            throw new ArgumentException("A shadow caster requires at least three finite local vertices.", nameof(vertices));
    }

    public IReadOnlyList<Vector2> Vertices => vertices;
}
