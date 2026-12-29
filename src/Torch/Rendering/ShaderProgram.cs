using System.Numerics;
using Raylib_cs;

namespace Torch;

public sealed class ShaderProgram : IDisposable
{
    private readonly Shader shader;
    private readonly Dictionary<string, int> locations = new(StringComparer.Ordinal);
    private bool disposed;

    private ShaderProgram(Shader shader)
    {
        if (!Raylib.IsShaderValid(shader))
            throw new InvalidOperationException("The shader could not be loaded or compiled.");
        this.shader = shader;
    }

    public static ShaderProgram Load(string? vertexPath, string? fragmentPath) =>
        new(Raylib.LoadShader(vertexPath, fragmentPath));

    public static ShaderProgram FromSource(string? vertexSource, string? fragmentSource) =>
        new(Raylib.LoadShaderFromMemory(vertexSource, fragmentSource));

    internal Shader Native
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return shader;
        }
    }

    internal void Set(string name, object value)
    {
        if (!locations.TryGetValue(name, out var location))
            locations[name] = location = Raylib.GetShaderLocation(Native, name);
        if (location < 0)
            throw new ArgumentException($"Shader uniform '{name}' was not found.", nameof(name));
        switch (value)
        {
            case float scalar: Raylib.SetShaderValue(Native, location, scalar, ShaderUniformDataType.Float); break;
            case int integer: Raylib.SetShaderValue(Native, location, integer, ShaderUniformDataType.Int); break;
            case Vector2 vector: Raylib.SetShaderValue(Native, location, vector, ShaderUniformDataType.Vec2); break;
            case Vector3 vector: Raylib.SetShaderValue(Native, location, vector, ShaderUniformDataType.Vec3); break;
            case Vector4 vector: Raylib.SetShaderValue(Native, location, vector, ShaderUniformDataType.Vec4); break;
            default: throw new ArgumentException("Unsupported shader uniform type.", nameof(value));
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        Raylib.UnloadShader(shader);
        disposed = true;
    }
}
