using System.Numerics;

namespace Torch.AI;

public static class Steering
{
    public static Vector2 Seek(Vector2 position, Vector2 target, float speed) => Direction(target - position, speed);
    public static Vector2 Flee(Vector2 position, Vector2 target, float speed) => Direction(position - target, speed);

    public static Vector2 Arrive(Vector2 position, Vector2 target, float speed, float slowingRadius)
    {
        if (!float.IsFinite(slowingRadius) || slowingRadius <= 0)
            throw new ArgumentOutOfRangeException(nameof(slowingRadius));
        var delta = target - position;
        return Direction(delta, ValidateSpeed(speed) * MathF.Min(1, delta.Length() / slowingRadius));
    }

    public static Vector2 Pursue(Vector2 position, Vector2 target, Vector2 targetVelocity, float speed, float predictionTime)
    {
        if (!float.IsFinite(predictionTime) || predictionTime < 0)
            throw new ArgumentOutOfRangeException(nameof(predictionTime));
        return Seek(position, target + targetVelocity * predictionTime, speed);
    }

    public static Vector2 Separate(Vector2 position, IEnumerable<Vector2> neighbors, float radius, float speed)
    {
        ArgumentNullException.ThrowIfNull(neighbors);
        if (!float.IsFinite(radius) || radius <= 0)
            throw new ArgumentOutOfRangeException(nameof(radius));
        var force = Vector2.Zero;
        foreach (var neighbor in neighbors)
        {
            var delta = position - neighbor;
            var distance = delta.Length();
            if (distance > 0 && distance < radius)
                force += delta / distance * (1 - distance / radius);
        }
        return Direction(force, speed);
    }

    public static Vector2 Limit(Vector2 vector, float maximum)
    {
        ValidateSpeed(maximum);
        var length = vector.Length();
        return length > maximum && length > 0 ? vector * (maximum / length) : vector;
    }

    private static Vector2 Direction(Vector2 delta, float speed)
    {
        ValidateSpeed(speed);
        var length = delta.Length();
        return length > 0 ? delta * (speed / length) : Vector2.Zero;
    }

    private static float ValidateSpeed(float speed) => float.IsFinite(speed) && speed >= 0
        ? speed : throw new ArgumentOutOfRangeException(nameof(speed));
}

public sealed class SteeringAgent
{
    private float maxSpeed = 100;
    private float maxAcceleration = 300;
    public Vector2 Position { get; set; }
    public Vector2 Velocity { get; set; }
    public float MaxSpeed
    {
        get => maxSpeed;
        set => maxSpeed = float.IsFinite(value) && value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }
    public float MaxAcceleration
    {
        get => maxAcceleration;
        set => maxAcceleration = float.IsFinite(value) && value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    public void Step(Vector2 desiredVelocity, float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        var desired = Steering.Limit(desiredVelocity, MaxSpeed);
        Velocity = Steering.Limit(Velocity + Steering.Limit(desired - Velocity, MaxAcceleration * deltaTime), MaxSpeed);
        Position += Velocity * deltaTime;
    }
}

public sealed class PathFollower
{
    private Vector2[] points = [];
    private int index;
    private float tolerance = 4;
    public float Tolerance
    {
        get => tolerance;
        set => tolerance = float.IsFinite(value) && value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }
    public bool Complete => index >= points.Length;
    public bool SlowAtWaypoints { get; set; }
    public int NextIndex => index;
    public IReadOnlyList<Vector2> Points => Array.AsReadOnly(points);

    public void SetPath(IEnumerable<Vector2> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        points = path.ToArray();
        index = 0;
    }

    public Vector2 DesiredVelocity(Vector2 position, float speed, float slowingRadius)
    {
        while (!Complete && Vector2.DistanceSquared(position, points[index]) <= tolerance * tolerance)
            index++;
        if (Complete)
            return Vector2.Zero;
        return index == points.Length - 1 || SlowAtWaypoints ? Steering.Arrive(position, points[index], speed, slowingRadius)
            : Steering.Seek(position, points[index], speed);
    }
}
