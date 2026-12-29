using System.Runtime.InteropServices;

namespace Torch.Tooling;

public static class TorchPlatforms
{
    private static readonly string[] targets = ["win-x64", "win-x86", "linux-x64", "osx-x64", "osx-arm64"];
    public static IReadOnlyList<string> SupportedRids => Array.AsReadOnly(targets);
    public static string CurrentRid => RuntimeInformation.RuntimeIdentifier;
    public static bool IsSupported(string rid) => targets.Contains(rid, StringComparer.Ordinal);
    public static string NativeLibraryName(string rid) => !IsSupported(rid) ? throw new ArgumentException("Unsupported runtime identifier.", nameof(rid)) : rid.StartsWith("win-", StringComparison.Ordinal) ? "raylib.dll" :
        rid.StartsWith("linux-", StringComparison.Ordinal) ? "libraylib.so" :
        rid.StartsWith("osx-", StringComparison.Ordinal) ? "libraylib.dylib" :
        throw new ArgumentException("Unsupported runtime identifier.", nameof(rid));

    public static bool HasPublishedNativeLibrary(string directory, string rid)
    {
        var name = NativeLibraryName(rid);
        return File.Exists(Path.Combine(directory, name)) || File.Exists(Path.Combine(directory, "runtimes", rid, "native", name));
    }
}
