using System.Numerics;
using Raylib_cs;

namespace Torch;

public enum MaterialBlend { Alpha, Additive, Multiply }

public sealed class Material(ShaderProgram? shader = null)
{
    private readonly Dictionary<string, object> uniforms = new(StringComparer.Ordinal);

    public ShaderProgram? Shader { get; set; } = shader;
    public MaterialBlend Blend { get; set; }
    public void Set(string name, float value) => SetValue(name, value);
    public void Set(string name, int value) => SetValue(name, value);
    public void Set(string name, Vector2 value) => SetValue(name, value);
    public void Set(string name, Vector3 value) => SetValue(name, value);
    public void Set(string name, Vector4 value) => SetValue(name, value);
    public bool Remove(string name) => uniforms.Remove(name);

    private void SetValue(string name, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        uniforms[name] = value;
    }

    internal void Begin()
    {
        if (Shader is { } shader)
        {
            foreach (var (name, value) in uniforms)
                shader.Set(name, value);
            Raylib.BeginShaderMode(shader.Native);
        }
        if (Blend != MaterialBlend.Alpha)
            Raylib.BeginBlendMode(Blend == MaterialBlend.Additive ? BlendMode.Additive : BlendMode.Multiplied);
    }

    internal void End()
    {
        if (Blend != MaterialBlend.Alpha)
            Raylib.EndBlendMode();
        if (Shader is not null)
            Raylib.EndShaderMode();
    }
}
