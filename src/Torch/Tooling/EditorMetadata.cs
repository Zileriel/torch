using System.Collections.Concurrent;
using System.Reflection;

namespace Torch.Tooling;

[AttributeUsage(AttributeTargets.Class, Inherited = true)]
public sealed class EditorTypeAttribute(string name) : Attribute
{
    public string Name { get; } = name;
    public string Category { get; init; } = "General";
}

[AttributeUsage(AttributeTargets.Property, Inherited = true)]
public sealed class EditorPropertyAttribute : Attribute
{
    public string? Name { get; init; }
    public string Category { get; init; } = "General";
    public double Minimum { get; init; } = double.NaN;
    public double Maximum { get; init; } = double.NaN;
    public int Order { get; init; }
}

public sealed class EditorProperty
{
    private readonly PropertyInfo property;
    internal EditorProperty(PropertyInfo property, EditorPropertyAttribute attribute)
    {
        this.property = property;
        Name = attribute.Name ?? property.Name;
        Category = attribute.Category;
        Minimum = attribute.Minimum;
        Maximum = attribute.Maximum;
        Order = attribute.Order;
    }

    public string Name { get; }
    public string PropertyName => property.Name;
    public Type ValueType => property.PropertyType;
    public string Category { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    public int Order { get; }
    public object? GetValue(object target) => property.GetValue(target);
    public void SetValue(object target, object? value)
    {
        if (value is null ? ValueType.IsValueType && Nullable.GetUnderlyingType(ValueType) is null : !ValueType.IsInstanceOfType(value))
            throw new ArgumentException("Value has the wrong type.", nameof(value));
        if (value is float or double or decimal or byte or sbyte or short or ushort or int or uint or long or ulong)
        {
            var number = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
            if (!double.IsFinite(number) || (!double.IsNaN(Minimum) && number < Minimum) ||
                (!double.IsNaN(Maximum) && number > Maximum))
                throw new ArgumentOutOfRangeException(nameof(value));
        }
        property.SetValue(target, value);
    }
}

public sealed record EditorType(Type Type, string Name, string Category, IReadOnlyList<EditorProperty> Properties);

public static class EditorMetadata
{
    private static readonly ConcurrentDictionary<Type, EditorType> cache = new();
    public static EditorType Describe<T>() => Describe(typeof(T));
    public static EditorType Describe(Type type) => cache.GetOrAdd(type, static t =>
    {
        var info = t.GetCustomAttribute<EditorTypeAttribute>(true);
        var properties = t.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.GetMethod?.IsPublic == true && p.SetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0)
            .Select(p => (Property: p, Attribute: p.GetCustomAttribute<EditorPropertyAttribute>(true)))
            .Where(p => p.Attribute is not null)
            .Select(p => new EditorProperty(p.Property, p.Attribute!))
            .OrderBy(p => p.Order).ThenBy(p => p.Name, StringComparer.Ordinal).ToArray();
        return new(t, info?.Name ?? t.Name, info?.Category ?? "General", Array.AsReadOnly(properties));
    });
}
