using System.Numerics;

namespace Torch;

public sealed class Transform
{
    private readonly GameObject owner;
    private readonly List<Transform> children = [];
    private Transform? parent;

    internal Transform(GameObject owner) => this.owner = owner;
    internal GameObject Owner => owner;

    public Vector2 LocalPosition { get; set; }
    public float LocalRotation { get; set; }
    public Vector2 LocalScale { get; set; } = Vector2.One;
    public Transform? Parent => parent;
    public IReadOnlyList<Transform> Children => children;
    public Matrix3x2 LocalMatrix => Matrix3x2.CreateScale(LocalScale) *
        Matrix3x2.CreateRotation(LocalRotation * (MathF.PI / 180)) *
        Matrix3x2.CreateTranslation(LocalPosition);
    public Matrix3x2 WorldMatrix => parent is null ? LocalMatrix : LocalMatrix * parent.WorldMatrix;
    public Vector2 WorldPosition => Vector2.Transform(Vector2.Zero, WorldMatrix);

    public Vector2 Position
    {
        get => WorldPosition;
        set
        {
            if (parent is null)
                LocalPosition = value;
            else if (Matrix3x2.Invert(parent.WorldMatrix, out var inverse))
                LocalPosition = Vector2.Transform(value, inverse);
            else
                throw new InvalidOperationException("Cannot set world position under a singular parent transform.");
        }
    }

    public void SetParent(Transform? value, bool preserveWorld = false)
    {
        if (ReferenceEquals(value, this))
            throw new InvalidOperationException("A transform cannot parent itself.");
        for (var ancestor = value; ancestor is not null; ancestor = ancestor.parent)
            if (ReferenceEquals(ancestor, this))
                throw new InvalidOperationException("A transform cannot be parented to one of its descendants.");
        if (value is not null && !ReferenceEquals(owner.Scene, value.owner.Scene) &&
            (owner.Scene is not null || value.owner.Scene is not null))
            throw new InvalidOperationException("Transforms in different scenes cannot be parented together.");
        if (ReferenceEquals(parent, value))
            return;

        var world = WorldMatrix;
        Vector2 scale = default;
        Vector2 position = default;
        float rotation = 0;
        if (preserveWorld)
        {
            var local = world;
            if (value is not null)
            {
                if (!Matrix3x2.Invert(value.WorldMatrix, out var inverse))
                    throw new InvalidOperationException("Cannot preserve world transform under a singular parent transform.");
                local = world * inverse;
            }
            if (!TryDecompose(local, out scale, out rotation, out position))
                throw new InvalidOperationException("Cannot decompose the resulting transform.");
        }
        parent?.children.Remove(this);
        parent = value;
        parent?.children.Add(this);
        if (!preserveWorld)
            return;
        LocalPosition = position;
        LocalRotation = rotation * (180 / MathF.PI);
        LocalScale = scale;
    }

    internal void DetachChildrenPreservingWorld()
    {
        foreach (var child in children.ToArray())
        {
            try
            {
                child.SetParent(null, true);
            }
            catch (InvalidOperationException)
            {
                child.SetParent(null);
            }
        }
    }

    internal void DetachFromParentPreservingWorld()
    {
        try
        {
            SetParent(null, true);
        }
        catch (InvalidOperationException)
        {
            SetParent(null);
        }
    }

    internal static bool TryDecompose(Matrix3x2 matrix, out Vector2 scale, out float rotation, out Vector2 position)
    {
        var scaleX = MathF.Sqrt(matrix.M11 * matrix.M11 + matrix.M12 * matrix.M12);
        var determinant = matrix.M11 * matrix.M22 - matrix.M12 * matrix.M21;
        if (scaleX <= float.Epsilon || !float.IsFinite(scaleX) || !float.IsFinite(determinant))
        {
            scale = default;
            rotation = default;
            position = default;
            return false;
        }
        scale = new(scaleX, determinant / scaleX);
        rotation = MathF.Atan2(matrix.M12, matrix.M11);
        position = new(matrix.M31, matrix.M32);
        return true;
    }
}
