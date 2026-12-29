using System.Diagnostics;
using Torch.Tooling;

return await Run(args);

static async Task<int> Run(string[] args)
{
    try
    {
        switch (args)
        {
            case ["doctor"]:
                Console.WriteLine($"Current RID: {TorchPlatforms.CurrentRid}");
                Console.WriteLine($"Native package targets: {string.Join(", ", TorchPlatforms.SupportedRids)}");
                Console.WriteLine($"Current target supported: {TorchPlatforms.IsSupported(TorchPlatforms.CurrentRid)}");
                return 0;
            case ["doctor", var directory, var rid]:
                if (!TorchPlatforms.IsSupported(rid)) throw new ArgumentException("Unsupported runtime identifier.");
                var root = Path.GetFullPath(directory);
                var native = TorchPlatforms.NativeLibraryName(rid);
                var found = TorchPlatforms.HasPublishedNativeLibrary(root, rid);
                Console.WriteLine(found ? $"Found {native} in {root}" : $"Missing {native} in {root}");
                return found ? 0 : 1;
            case ["assets", "build", var source, var output]:
                var manifest = AssetPipeline.Build(source, output);
                Console.WriteLine($"Built {manifest.Files.Count} assets.");
                return 0;
            case ["assets", "verify", var assetDirectory]:
                var errors = AssetPipeline.Verify(assetDirectory);
                foreach (var error in errors) Console.Error.WriteLine(error);
                Console.WriteLine(errors.Count == 0 ? "Assets verified." : "Asset verification failed.");
                return errors.Count == 0 ? 0 : 1;
            case ["publish", var project, var targetRid, var destination]:
                return await Publish(project, targetRid, destination, false);
            case ["publish", var project, var targetRid, var destination, "--self-contained"]:
                return await Publish(project, targetRid, destination, true);
            case ["package", var packageProject, var profile, var packageOutput]:
                await DesktopPackager.PublishAsync(packageProject, profile, packageOutput, Console.WriteLine);
                return 0;
            default:
                Console.Error.WriteLine("""
                    torch doctor [publish-directory rid]
                    torch assets build <source> <output>
                    torch assets verify <directory>
                    torch publish <project.csproj> <rid> <empty-output-directory> [--self-contained]
                    torch package <project.csproj> <build-profile.json> <empty-output-directory>
                    """);
                return 2;
        }
    }
    catch (Exception error) when (error is IOException or ArgumentException or InvalidOperationException or
        System.Text.Json.JsonException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
    {
        Console.Error.WriteLine(error.Message);
        return 1;
    }
}

static async Task<int> Publish(string project, string rid, string output, bool selfContained)
{
    if (!TorchPlatforms.IsSupported(rid)) throw new ArgumentException("Unsupported runtime identifier.");
    var projectFile = Path.GetFullPath(project);
    if (!File.Exists(projectFile) || Path.GetExtension(projectFile) != ".csproj")
        throw new ArgumentException("Provide an existing C# project file.");
    var projectDir = Path.GetDirectoryName(projectFile)!;
    var destination = Path.GetFullPath(output);
    var relative = Path.GetRelativePath(destination, projectFile);
    if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        throw new ArgumentException("Publish output cannot contain the project.");
    if (Directory.Exists(destination) && Directory.EnumerateFileSystemEntries(destination).Any())
        throw new ArgumentException("Publish output must be empty.");
    var assets = Path.Combine(projectDir, "assets");
    // Prevent publishing into the source assets tree.
    var fromAssets = Path.GetRelativePath(assets, destination);
    if (!Path.IsPathRooted(fromAssets) && fromAssets != ".." && !fromAssets.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        throw new ArgumentException("Publish output cannot be inside source assets.");
    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false };
    foreach (var arg in new[] { "publish", projectFile, "--configuration", "Release", "--runtime", rid,
        "--self-contained", selfContained ? "true" : "false", "--output", destination })
        start.ArgumentList.Add(arg);
    using var process = Process.Start(start) ?? throw new IOException("Could not start dotnet publish.");
    await process.WaitForExitAsync();
    if (process.ExitCode != 0) return process.ExitCode;
    if (!TorchPlatforms.HasPublishedNativeLibrary(destination, rid))
    {
        Console.Error.WriteLine("Published output is missing the target raylib native library.");
        return 1;
    }
    if (Directory.Exists(assets)) AssetPipeline.Build(assets, Path.Combine(destination, "assets"));
    Console.WriteLine($"Published {rid} to {destination}");
    return 0;
}
