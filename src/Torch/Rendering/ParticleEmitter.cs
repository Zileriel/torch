using System.Numerics;
using Raylib_cs;

namespace Torch;

public sealed record ParticleSettings
{
    public int Capacity { get; init; } = 256;
    public float Rate { get; init; } = 30;
    public float Lifetime { get; init; } = 1;
    public float Speed { get; init; } = 60;
    public float DirectionDegrees { get; init; } = -90;
    public float SpreadDegrees { get; init; } = 45;
    public Vector2 Gravity { get; init; }
    public float StartSize { get; init; } = 4;
    public float EndSize { get; init; } = 0;
    public Color StartColor { get; init; } = Color.Gold;
    public Color EndColor { get; init; } = new(230, 72, 72, 0);

    internal void Validate()
    {
        if (Capacity <= 0 || !float.IsFinite(Rate) || Rate < 0 || !float.IsFinite(Lifetime) || Lifetime <= 0 ||
            !float.IsFinite(Speed) || Speed < 0 || !float.IsFinite(DirectionDegrees) || !float.IsFinite(SpreadDegrees) ||
            SpreadDegrees is < 0 or > 360 || !float.IsFinite(Gravity.X) || !float.IsFinite(Gravity.Y) ||
            !float.IsFinite(StartSize) || StartSize < 0 || !float.IsFinite(EndSize) || EndSize < 0)
            throw new ArgumentOutOfRangeException(nameof(ParticleSettings));
    }
}

public sealed class ParticleEmitter : GameObject
{
    private readonly Particle[] particles;
    private readonly Random random;
    private float remainder;
    private int count;

    public ParticleEmitter(ParticleSettings? settings = null, int seed = 0)
    {
        Settings = settings ?? new();
        Settings.Validate();
        particles = new Particle[Settings.Capacity];
        random = new(seed);
    }

    public ParticleSettings Settings { get; }
    public bool Emitting { get; set; } = true;
    public int LiveCount => count;

    public void Emit(int amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));
        for (var i = 0; i < amount && count < particles.Length; i++)
        {
            var angle = (Settings.DirectionDegrees + (random.NextSingle() - 0.5f) * Settings.SpreadDegrees) * MathF.PI / 180;
            particles[count++] = new(Transform.Position, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * Settings.Speed,
                0);
        }
    }

    public void Clear()
    {
        count = 0;
        remainder = 0;
    }

    protected override void OnUpdate(float deltaTime)
    {
        for (var i = count - 1; i >= 0; i--)
        {
            ref var particle = ref particles[i];
            particle.Age += deltaTime;
            if (particle.Age >= Settings.Lifetime)
            {
                particles[i] = particles[--count];
                continue;
            }
            particle.Velocity += Settings.Gravity * deltaTime;
            particle.Position += particle.Velocity * deltaTime;
        }
        if (!Emitting)
            return;
        var amount = Math.Min(Settings.Capacity, remainder + Settings.Rate * (double)deltaTime);
        var whole = (int)amount;
        remainder = (float)(amount - whole);
        Emit(whole);
    }

    protected override void OnDraw()
    {
        for (var i = 0; i < count; i++)
        {
            var particle = particles[i];
            var t = particle.Age / Settings.Lifetime;
            var size = float.Lerp(Settings.StartSize, Settings.EndSize, t);
            if (size <= 0)
                continue;
            var a = Settings.StartColor;
            var b = Settings.EndColor;
            Raylib.DrawCircleV(particle.Position, size, new((byte)float.Lerp(a.R, b.R, t), (byte)float.Lerp(a.G, b.G, t),
                (byte)float.Lerp(a.B, b.B, t), (byte)float.Lerp(a.A, b.A, t)));
        }
    }

    private struct Particle(Vector2 position, Vector2 velocity, float age)
    {
        public Vector2 Position = position;
        public Vector2 Velocity = velocity;
        public float Age = age;
    }
}
