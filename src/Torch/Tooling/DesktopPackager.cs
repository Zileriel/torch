using System.Diagnostics;
using System.Text.Json;

namespace Torch.Tooling;

public sealed record BuildProfile
{
    public int Version { get; init; } = 1;
    public string Name { get; init; } = "Desktop";
    public string Runtime { get; init; } = "win-x64";
    public bool SelfContained { get; init; } = true;
    public bool StripEditorAssets { get; init; } = true;
    public string[] ShaderVariants { get; init; } = ["default"];
}

/// <summary>Publishes a desktop game and a filtered, hash-verified asset bundle.</summary>
public static class DesktopPackager
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    public static BuildProfile ReadProfile(string path)
    {
        var profile = JsonSerializer.Deserialize<BuildProfile>(File.ReadAllText(path), Json)
            ?? throw new InvalidDataException("Empty build profile.");
        if (profile.Version != 1 || !TorchPlatforms.IsSupported(profile.Runtime) || profile.ShaderVariants is null ||
            profile.ShaderVariants.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Unsupported build profile or runtime.");
        return profile;
    }

    public static async Task PublishAsync(string project, string profilePath, string output, Action<string>? log = null)
    {
        var projectFile = Path.GetFullPath(project);
        if (!File.Exists(projectFile) || !projectFile.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose an existing C# project.", nameof(project));
        var profile = ReadProfile(profilePath);
        var root = Path.GetDirectoryName(projectFile)!;
        var destination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(output));
        var assets = Directory.EnumerateDirectories(root).FirstOrDefault(d => Path.GetFileName(d).Equals("assets", StringComparison.OrdinalIgnoreCase));
        static bool Within(string parent, string child)
        {
            var relative = Path.GetRelativePath(parent, child);
            return relative == "." || !Path.IsPathRooted(relative) && relative != ".." &&
                !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        }
        if (Within(destination, projectFile) || assets is not null && Within(assets, destination))
            throw new ArgumentException("Output cannot contain the project or be inside its assets.");
        if (Directory.Exists(destination) && Directory.EnumerateFileSystemEntries(destination).Any())
            throw new ArgumentException("Build output must be empty.");
        Directory.CreateDirectory(destination);
        var token = Guid.NewGuid().ToString("N");
        var publish = Path.Combine(destination, ".torch-publish-" + token);
        var stage = Path.Combine(destination, ".torch-stage-" + token);
        try
        {
            var start = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = root, CreateNoWindow = true
            };
            foreach (var arg in new[] { "publish", projectFile, "-c", "Release", "-r", profile.Runtime,
                         "--self-contained", profile.SelfContained ? "true" : "false", "-o", publish,
                         "-p:TorchBuildProfile=" + profile.Name })
                start.ArgumentList.Add(arg);
            using var process = Process.Start(start) ?? throw new IOException("Could not start dotnet publish.");
            async Task Drain(StreamReader reader)
            {
                while (await reader.ReadLineAsync() is { } line) log?.Invoke(line);
            }
            await Task.WhenAll(Drain(process.StandardOutput), Drain(process.StandardError), process.WaitForExitAsync());
            if (process.ExitCode != 0) throw new IOException($"dotnet publish failed with exit code {process.ExitCode}.");
            if (!TorchPlatforms.HasPublishedNativeLibrary(publish, profile.Runtime))
                throw new IOException("Published output is missing the target raylib library.");
            foreach (var file in Directory.EnumerateFiles(publish, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(publish, file);
                if (relative.Split(Path.DirectorySeparatorChar)[0].Equals("assets", StringComparison.OrdinalIgnoreCase)) continue;
                var target = Path.Combine(destination, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(file, target);
            }
            if (assets is not null)
            {
                Directory.CreateDirectory(stage);
                void CopyAssets(string dir)
                {
                    foreach (var entry in Directory.EnumerateFileSystemEntries(dir))
                    {
                        var attr = File.GetAttributes(entry);
                        if ((attr & FileAttributes.ReparsePoint) != 0) throw new IOException("Asset links are unsupported: " + entry);
                        var relative = Path.GetRelativePath(assets, entry);
                        var parts = relative.Split(Path.DirectorySeparatorChar);
                        if (profile.StripEditorAssets && parts.Any(p => p.Equals(".editor", StringComparison.OrdinalIgnoreCase) ||
                                p.Contains(".editor.", StringComparison.OrdinalIgnoreCase))) continue;
                        var variants = Array.FindIndex(parts, p => p.Equals("variants", StringComparison.OrdinalIgnoreCase));
                        if (variants >= 0 && variants + 1 < parts.Length &&
                            !profile.ShaderVariants.Contains(parts[variants + 1], StringComparer.OrdinalIgnoreCase)) continue;
                        if ((attr & FileAttributes.Directory) != 0) { CopyAssets(entry); continue; }
                        var target = Path.Combine(stage, relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(entry, target);
                    }
                }
                CopyAssets(assets);
                AssetPipeline.Build(stage, Path.Combine(destination, "assets"));
            }
            File.WriteAllText(Path.Combine(destination, "torch-build.json"), JsonSerializer.Serialize(profile, Json));
            log?.Invoke("Published " + profile.Runtime + " to " + destination);
        }
        finally
        {
            // Only remove the two uniquely named directories created for this invocation.
            foreach (var temp in new[] { publish, stage })
                if (Path.GetDirectoryName(temp) == destination && Path.GetFileName(temp).EndsWith(token, StringComparison.Ordinal) && Directory.Exists(temp))
                    Directory.Delete(temp, true);
        }
    }
}
