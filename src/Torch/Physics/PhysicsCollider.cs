using nkast.Aether.Physics2D.Dynamics;

namespace Torch.Physics;

public sealed class PhysicsCollider
{
    internal PhysicsCollider(PhysicsBody body, Fixture fixture)
    {
        Body = body;
        Fixture = fixture;
    }

    internal Fixture Fixture { get; }
    public PhysicsBody Body { get; }
    public bool IsSensor { get => Fixture.IsSensor; set => Fixture.IsSensor = value; }
    public float Friction { get => Fixture.Friction; set => Fixture.Friction = value; }
    public float Restitution { get => Fixture.Restitution; set => Fixture.Restitution = value; }
    public short CollisionGroup { get => Fixture.CollisionGroup; set => Fixture.CollisionGroup = value; }
    public string? Tag { get; set; }
}
