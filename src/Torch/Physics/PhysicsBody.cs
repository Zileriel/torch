using System.Numerics;
using nkast.Aether.Physics2D.Dynamics;
using AetherVertices = nkast.Aether.Physics2D.Common.Vertices;
using AetherVector2 = nkast.Aether.Physics2D.Common.Vector2;

namespace Torch.Physics;

public sealed class PhysicsBody
{
    private readonly List<PhysicsCollider> colliders = [];

    internal PhysicsBody(PhysicsWorld world, GameObject owner, Body backend)
    {
        World = world;
        Owner = owner;
        Backend = backend;
    }

    internal PhysicsWorld World { get; }
    internal Body Backend { get; }
    internal IReadOnlyList<PhysicsCollider> Colliders => colliders;
    public GameObject Owner { get; }
    public PhysicsBodyType Type => (PhysicsBodyType)Backend.BodyType;
    public Vector2 Position
    {
        get => Convert(Backend.Position);
        set => Backend.Position = Convert(value);
    }
    public float Rotation
    {
        get => Backend.Rotation * (180 / MathF.PI);
        set => Backend.Rotation = value * (MathF.PI / 180);
    }
    public Vector2 LinearVelocity
    {
        get => Convert(Backend.LinearVelocity);
        set => Backend.LinearVelocity = Convert(value);
    }
    public float AngularVelocity { get => Backend.AngularVelocity; set => Backend.AngularVelocity = value; }
    public float LinearDamping { get => Backend.LinearDamping; set => Backend.LinearDamping = value; }
    public float AngularDamping { get => Backend.AngularDamping; set => Backend.AngularDamping = value; }
    public bool FixedRotation { get => Backend.FixedRotation; set => Backend.FixedRotation = value; }
    public bool Enabled { get => Backend.Enabled; set => Backend.Enabled = value; }

    public event Action<PhysicsContact>? CollisionStarted;
    public event Action<PhysicsContact>? CollisionEnded;

    public PhysicsCollider AddBox(Vector2 size, Vector2 offset = default, float density = 1)
    {
        if (size.X <= 0 || size.Y <= 0 || density < 0)
            throw new ArgumentOutOfRangeException(nameof(size), "Box dimensions must be positive and density cannot be negative.");
        return Add(Backend.CreateRectangle(size.X, size.Y, density, Convert(offset)));
    }

    public PhysicsCollider AddCircle(float radius, Vector2 offset = default, float density = 1)
    {
        if (radius <= 0 || density < 0)
            throw new ArgumentOutOfRangeException(nameof(radius), "Circle radius must be positive and density cannot be negative.");
        return Add(Backend.CreateCircle(radius, density, Convert(offset)));
    }

    public PhysicsCollider AddPolygon(IEnumerable<Vector2> vertices, Vector2 offset = default, float density = 1)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        var points = vertices.ToArray();
        if (points.Length < 3 || points.Any(point => !float.IsFinite(point.X) || !float.IsFinite(point.Y)) || density < 0)
            throw new ArgumentOutOfRangeException(nameof(vertices), "A polygon needs at least three finite vertices and non-negative density.");
        return Add(Backend.CreatePolygon(new AetherVertices(points.Select(point => Convert(point + offset))), density));
    }

    private PhysicsCollider Add(Fixture fixture)
    {
        var collider = new PhysicsCollider(this, fixture);
        colliders.Add(collider);
        World.Register(this, collider);
        return collider;
    }

    internal void OnCollision(Fixture self, Fixture other)
    {
        if (World.TryGet(other, out var otherBody, out var otherCollider))
            World.QueueCollision(new(this, Find(self), otherBody, otherCollider), started: true);
    }

    internal void OnSeparation(Fixture self, Fixture other)
    {
        if (World.TryGet(other, out var otherBody, out var otherCollider))
            World.QueueCollision(new(this, Find(self), otherBody, otherCollider), started: false);
    }

    internal void RaiseCollisionStarted(PhysicsContact contact) => CollisionStarted?.Invoke(contact);
    internal void RaiseCollisionEnded(PhysicsContact contact) => CollisionEnded?.Invoke(contact);

    private PhysicsCollider Find(Fixture fixture) => colliders.First(collider => ReferenceEquals(collider.Fixture, fixture));
    internal static AetherVector2 Convert(Vector2 vector) => new(vector.X, vector.Y);
    internal static Vector2 Convert(AetherVector2 vector) => new(vector.X, vector.Y);
}
