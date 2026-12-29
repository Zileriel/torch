using Torch.Editor;

namespace Torch.Tests;

public sealed class EditorCodeTests
{
    [Fact]
    public async Task RoslynNavigatesAndRenamesAcrossFiles()
    {
        var root = Directory.CreateTempSubdirectory("torch-code-test-").FullName;
        try
        {
            var first = Path.Combine(root, "Player.cs");
            var second = Path.Combine(root, "User.cs");
            File.WriteAllText(first, "public class Player { public int Speed; }");
            File.WriteAllText(second, "public class User { public int Read(Player p) => p.Speed; }");
            using var service = new CSharpServices(root, new Dictionary<string, string>());
            var position = File.ReadAllText(second).IndexOf("Speed", StringComparison.Ordinal);
            var definition = await service.Definition(second, position);
            Assert.Equal(first, definition!.Value.Path);
            var changes = await service.Rename(second, position, "Velocity");
            Assert.Contains("Velocity", changes[first].After);
            Assert.Contains("p.Velocity", changes[second].After);
            var completions = await service.Complete(second, position);
            Assert.NotEmpty(completions);
        }
        finally { Directory.Delete(root, true); }
    }
}
