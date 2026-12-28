using System.Numerics;

namespace Torch.Physics;

public sealed record PhysicsHit(PhysicsBody Body, PhysicsCollider Collider, Vector2 Point, Vector2 Normal, float Fraction);
