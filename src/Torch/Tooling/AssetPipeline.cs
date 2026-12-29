using System.Security.Cryptography;
using System.Text.Json;

namespace Torch.Tooling;

public sealed record AssetEntry(string Path, long Bytes, string Sha256);
public sealed record AssetManifest(int Version, IReadOnlyList<AssetEntry> Files);

/// <summary>Copies source assets into a portable, hash-verified distribution directory.</summary>
public static class AssetPipeline
{
    public const string ManifestName = ".torch-assets.json";
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    public static AssetManifest Build(string sourceDirectory, string outputDirectory)
    {
        var source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceDirectory));
        var output = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDirectory));
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException(source);
        if (Within(source, output) || Within(output, source))
            throw new ArgumentException("Source and output directories must be separate.");
        CheckLinks(source, source);
        CheckLinks(output, output);
        var files = new List<(string Full, string Relative)>();
        Collect(source, source, files);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, relative) in files)
        {
            ValidateRelative(relative);
            if (string.Equals(relative, ManifestName, StringComparison.OrdinalIgnoreCase) || !names.Add(relative))
                throw new InvalidDataException($"Conflicting asset path: {relative}");
        }
        Directory.CreateDirectory(output);
        var entries = new List<AssetEntry>();
        foreach (var (full, relative) in files.OrderBy(f => f.Relative, StringComparer.Ordinal))
        {
            var destination = Path.Combine(output, relative.Replace('/', Path.DirectorySeparatorChar));
            CheckLinks(destination, output);
            var hash = Hash(full);
            var length = new FileInfo(full).Length;
            if (!File.Exists(destination) || new FileInfo(destination).Length != length || Hash(destination) != hash)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                var temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.Copy(full, temp);
                    if (Hash(temp) != hash) throw new IOException($"Asset changed during build: {relative}");
                    File.Move(temp, destination, true);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            entries.Add(new(relative, length, hash));
        }
        var manifest = new AssetManifest(1, entries.AsReadOnly());
        var manifestPath = Path.Combine(output, ManifestName);
        CheckLinks(manifestPath, output);
        var tempManifest = manifestPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempManifest, JsonSerializer.Serialize(manifest, Json));
            File.Move(tempManifest, manifestPath, true);
        }
        finally { if (File.Exists(tempManifest)) File.Delete(tempManifest); }
        return manifest;
    }

    public static IReadOnlyList<string> Verify(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        CheckLinks(root, root);
        var manifestPath = Path.Combine(root, ManifestName);
        CheckLinks(manifestPath, root);
        var manifest = JsonSerializer.Deserialize<AssetManifest>(File.ReadAllText(manifestPath), Json)
            ?? throw new InvalidDataException("Empty asset manifest.");
        if (manifest.Version != 1 || manifest.Files is null) throw new InvalidDataException("Unsupported asset manifest.");
        var errors = new List<string>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in manifest.Files)
        {
            if (entry is null) throw new InvalidDataException("Invalid asset entry.");
            ValidateRelative(entry.Path);
            if (!names.Add(entry.Path) || entry.Bytes < 0 || entry.Sha256 is null ||
                entry.Sha256.Length != 64 || !entry.Sha256.All(Uri.IsHexDigit))
                throw new InvalidDataException("Invalid or duplicate asset entry.");
            var path = Path.Combine(root, entry.Path.Replace('/', Path.DirectorySeparatorChar));
            CheckLinks(path, root);
            if (!File.Exists(path)) errors.Add($"Missing: {entry.Path}");
            else if (new FileInfo(path).Length != entry.Bytes || Hash(path) != entry.Sha256)
                errors.Add($"Changed: {entry.Path}");
        }
        return errors;
    }

    private static void Collect(string root, string directory, List<(string, string)> files)
    {
        foreach (var path in Directory.EnumerateFileSystemEntries(directory))
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException($"Asset links are unsupported: {path}");
            if ((attributes & FileAttributes.Directory) != 0) Collect(root, path, files);
            else files.Add((path, Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/')));
        }
    }

    private static void ValidateRelative(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) || path.Contains('\\') ||
            path.Split('/').Any(s => s.Length == 0 || s is "." or ".." || s.IndexOfAny(['<', '>', ':', '"', '|', '?', '*']) >= 0))
            throw new InvalidDataException($"Invalid asset path: {path}");
    }

    private static bool Within(string parent, string child)
    {
        var relative = Path.GetRelativePath(parent, child);
        return relative == "." || (!Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal));
    }

    private static void CheckLinks(string path, string boundary)
    {
        for (string? current = Path.GetFullPath(path); current is not null; current = Path.GetDirectoryName(current))
            if ((File.Exists(current) || Directory.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException($"Asset links are unsupported: {current}");
            else if (string.Equals(current, boundary, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                break;
    }

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
}
