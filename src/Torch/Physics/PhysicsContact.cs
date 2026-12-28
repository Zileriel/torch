namespace Torch.Physics;

public sealed record PhysicsContact(PhysicsBody Body, PhysicsCollider Collider, PhysicsBody OtherBody, PhysicsCollider OtherCollider);
