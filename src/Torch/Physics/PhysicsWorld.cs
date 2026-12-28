using System.Numerics;
using nkast.Aether.Physics2D.Collision;
using nkast.Aether.Physics2D.Dynamics;

namespace Torch.Physics;

public sealed class PhysicsWorld : IDisposable
{
    private readonly World world;
    private readonly Dictionary<GameObject, PhysicsBody> bodies = [];
    private readonly Dictionary<Fixture, (PhysicsBody Body, PhysicsCollider Collider)> fixtures = [];
    private readonly List<Action> pendingEvents = [];
    private bool disposed;

    public PhysicsWorld(Vector2 gravity = default) => world = new(PhysicsBody.Convert(gravity));

    public Vector2 Gravity
    {
        get => PhysicsBody.Convert(world.Gravity);
        set => world.Gravity = PhysicsBody.Convert(value);
    }

    public IReadOnlyCollection<PhysicsBody> Bodies => bodies.Values;

    public PhysicsBody CreateBody(GameObject owner, PhysicsBodyType type = PhysicsBodyType.Dynamic)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(owner);
        if (!ReferenceEquals(owner.Scene?.Physics, this))
            throw new InvalidOperationException("The body owner must belong to this physics world's scene.");
        if (bodies.ContainsKey(owner))
            throw new InvalidOperationException("This game object already has a physics body.");
        var body = world.CreateBody(PhysicsBody.Convert(owner.Transform.Position), owner.Transform.LocalRotation * MathF.PI / 180, (BodyType)type);
        var wrapper = new PhysicsBody(this, owner, body);
        bodies.Add(owner, wrapper);
        body.OnCollision += (self, other, _) => { wrapper.OnCollision(self, other); return true; };
        body.OnSeparation += (self, other, _) => wrapper.OnSeparation(self, other);
        return wrapper;
    }

    public PhysicsBody? GetBody(GameObject owner) => bodies.GetValueOrDefault(owner);

    public IReadOnlyList<PhysicsHit> QueryAabb(Vector2 minimum, Vector2 maximum)
    {
        if (minimum.X > maximum.X || minimum.Y > maximum.Y)
            throw new ArgumentException("AABB minimum must not exceed its maximum.");
        var hits = new List<PhysicsHit>();
        world.QueryAABB(fixture =>
        {
            if (TryGet(fixture, out var body, out var collider))
                hits.Add(new(body, collider, body.Position, Vector2.Zero, 0));
            return true;
        }, new AABB(PhysicsBody.Convert(minimum), PhysicsBody.Convert(maximum)));
        return hits;
    }

    public PhysicsHit? Raycast(Vector2 start, Vector2 end)
    {
        PhysicsHit? closest = null;
        world.RayCast((fixture, point, normal, fraction) =>
        {
            if (TryGet(fixture, out var body, out var collider))
                closest = new(body, collider, PhysicsBody.Convert(point), PhysicsBody.Convert(normal), fraction);
            return fraction;
        }, PhysicsBody.Convert(start), PhysicsBody.Convert(end));
        return closest;
    }

    public PhysicsHit? OverlapPoint(Vector2 point)
    {
        var fixture = world.TestPoint(PhysicsBody.Convert(point));
        return fixture is not null && TryGet(fixture, out var body, out var collider)
            ? new(body, collider, point, Vector2.Zero, 0)
            : null;
    }

    internal bool TryGet(Fixture fixture, out PhysicsBody body, out PhysicsCollider collider)
    {
        if (fixtures.TryGetValue(fixture, out var value))
        {
            body = value.Body;
            collider = value.Collider;
            return true;
        }
        body = null!;
        collider = null!;
        return false;
    }

    internal void Register(PhysicsBody body, PhysicsCollider collider) => fixtures.Add(collider.Fixture, (body, collider));

    internal void QueueCollision(PhysicsContact contact, bool started) => pendingEvents.Add(() =>
    {
        if (started)
            contact.Body.RaiseCollisionStarted(contact);
        else
            contact.Body.RaiseCollisionEnded(contact);
    });

    internal void Step(float deltaTime)
    {
        if (disposed)
            return;
        foreach (var body in bodies.Values)
            if (body.Type != PhysicsBodyType.Dynamic)
            {
                body.Position = body.Owner.Transform.Position;
                body.Rotation = body.Owner.Transform.LocalRotation;
            }
        world.Step(deltaTime);
        foreach (var body in bodies.Values)
            if (body.Type == PhysicsBodyType.Dynamic)
            {
                body.Owner.Transform.Position = body.Position;
                body.Owner.Transform.LocalRotation = body.Rotation;
            }
        foreach (var physicsEvent in pendingEvents.ToArray())
            physicsEvent();
        pendingEvents.Clear();
    }

    internal void RemoveOwner(GameObject owner)
    {
        if (!bodies.Remove(owner, out var body))
            return;
        foreach (var collider in body.Colliders)
            fixtures.Remove(collider.Fixture);
        world.Remove(body.Backend);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        foreach (var owner in bodies.Keys.ToArray())
            RemoveOwner(owner);
    }
}
