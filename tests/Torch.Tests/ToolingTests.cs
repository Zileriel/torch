using Torch;
using Torch.Plugins;
using Torch.Tooling;
using Xunit;

namespace Torch.Tests;

public sealed class ToolingTests
{
    [Fact]
    public void AssetBuildIsDeterministicIncrementalAndDetectsChanges()
    {
        var root = Path.Combine(Path.GetTempPath(), "torch-test-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source");
        var output = Path.Combine(root, "output");
        Directory.CreateDirectory(Path.Combine(source, "sprites"));
        try
        {
            var file = Path.Combine(source, "sprites", "player.txt");
            File.WriteAllText(file, "first");
            var manifest = AssetPipeline.Build(source, output);
            Assert.Equal("sprites/player.txt", Assert.Single(manifest.Files).Path);
            Assert.Empty(AssetPipeline.Verify(output));
            var copy = Path.Combine(output, "sprites", "player.txt");
            var timestamp = File.GetLastWriteTimeUtc(copy);
            Assert.Equal(manifest.Files[0].Sha256, AssetPipeline.Build(source, output).Files[0].Sha256);
            Assert.Equal(timestamp, File.GetLastWriteTimeUtc(copy));
            File.WriteAllText(copy, "broken");
            Assert.Single(AssetPipeline.Verify(output));
            AssetPipeline.Build(source, output);
            Assert.Empty(AssetPipeline.Verify(output));
            File.WriteAllText(file, "second");
            Assert.NotEqual(manifest.Files[0].Sha256, AssetPipeline.Build(source, output).Files[0].Sha256);
            Assert.Throws<ArgumentException>(() => AssetPipeline.Build(source, Path.Combine(source, "out")));
            File.WriteAllText(Path.Combine(output, AssetPipeline.ManifestName),
                """{"version":1,"files":[{"path":"../escape","bytes":0,"sha256":"0000000000000000000000000000000000000000000000000000000000000000"}]}""");
            Assert.Throws<InvalidDataException>(() => AssetPipeline.Verify(output));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void PluginHostValidatesAndStopsInReverseOrderAfterFailure()
    {
        var calls = new List<string>();
        using var scene = new Scene();
        var host = new PluginHost();
        var a = new Plugin("a", calls);
        var b = new Plugin("b", calls);
        Assert.Throws<ArgumentException>(() => host.Start([a, a], scene));
        Assert.Empty(calls);
        Assert.Throws<InvalidOperationException>(() => host.Start([a, b, new Plugin("fail", calls, true)], scene));
        host.Dispose();
        host.Dispose();
        Assert.Equal(new[] { "start:a", "start:b", "start:fail", "stop:b", "stop:a" }, calls);
    }

    [Fact]
    public void EditorMetadataExposesOnlyAnnotatedProperties()
    {
        var camera = new Camera();
        var metadata = EditorMetadata.Describe<Camera>();
        Assert.Equal("Camera", metadata.Name);
        var zoom = Assert.Single(metadata.Properties, p => p.PropertyName == "Zoom");
        zoom.SetValue(camera, 2f);
        Assert.Equal(2f, camera.Zoom);
        Assert.Throws<ArgumentOutOfRangeException>(() => zoom.SetValue(camera, -1f));
        Assert.Throws<ArgumentException>(() => zoom.SetValue(camera, "2"));
        Assert.DoesNotContain(metadata.Properties, p => p.PropertyName == "LayerMask");
        Assert.Same(metadata, EditorMetadata.Describe<Camera>());
    }

    [Fact]
    public void ProfilerBoundsHistoryAndWritesEscapedCsv()
    {
        var profiler = new FrameProfiler { Enabled = true, Capacity = 2 };
        for (var i = 0; i < 3; i++)
        {
            profiler.BeginFrame();
            using (profiler.Measure("a,\"b")) { }
            profiler.EndFrame();
        }
        Assert.Equal(2, profiler.Frames.Count);
        Assert.Equal(2, profiler.Frames[0].Number);
        Assert.Single(profiler.Frames[0].Samples);
        using var csv = new StringWriter();
        profiler.WriteCsv(csv);
        Assert.Contains("\"a,\"\"b\"", csv.ToString());
        profiler.Clear();
        Assert.Empty(profiler.Frames);
    }

    [Fact]
    public void PlatformTargetsMatchNativeLibraryNames()
    {
        Assert.True(TorchPlatforms.IsSupported("win-x64"));
        Assert.False(TorchPlatforms.IsSupported("linux-arm64"));
        Assert.Equal("libraylib.dylib", TorchPlatforms.NativeLibraryName("osx-arm64"));
        Assert.Throws<ArgumentException>(() => TorchPlatforms.NativeLibraryName("win-unknown"));
    }

    private sealed class Plugin(string id, List<string> calls, bool fail = false) : ITorchPlugin
    {
        public string Id => id;
        public void Start(Scene scene)
        {
            calls.Add("start:" + id);
            if (fail) throw new InvalidOperationException();
        }
        public void Stop() => calls.Add("stop:" + id);
    }
}
