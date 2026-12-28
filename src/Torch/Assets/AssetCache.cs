namespace Torch;

public sealed class AssetCache : IDisposable
{
    private readonly string rootDirectory;
    private readonly Dictionary<string, Texture> textures = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private bool disposed;

    public AssetCache(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        this.rootDirectory = Path.GetFullPath(rootDirectory);
    }

    public Texture LoadTexture(string path)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path, rootDirectory);
        if (textures.TryGetValue(fullPath, out var cached))
            return cached;
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Texture asset was not found: '{fullPath}'.", fullPath);
        var texture = Texture.Load(fullPath);
        textures.Add(fullPath, texture);
        return texture;
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        foreach (var texture in textures.Values)
            texture.Dispose();
        textures.Clear();
        GC.SuppressFinalize(this);
    }
}
