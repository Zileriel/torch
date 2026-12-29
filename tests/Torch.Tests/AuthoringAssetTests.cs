using System.Text;
using Torch.AI;
using Torch.Tooling;

namespace Torch.Tests;

public sealed class AuthoringAssetTests
{
    private static MemoryStream Json(string value) => new(Encoding.UTF8.GetBytes(value));

    [Fact]
    public void StateGraphResolvesBindingsAndTransitions()
    {
        using var stream = Json("""{"initial":"Idle","states":["Idle","Walk"],"transitions":[{"from":"Idle","to":"Walk","condition":"Moving"}]}""");
        var graph = StateGraphAsset.Load(stream);
        var count = 0;
        var player = graph.Compile(new object(), new Dictionary<string, IState<object>>
        {
            ["Idle"] = new State<object>(), ["Walk"] = new State<object>(update: (_, _) => count++)
        }, new Dictionary<string, Func<object, bool>> { ["Moving"] = _ => true });
        player.Update(.1f);
        Assert.Equal("Walk", player.Current);
        Assert.Equal(1, count);
        player.Stop();
    }

    [Fact]
    public void AudioMixAppliesCustomBusesAndRejectsCycles()
    {
        using var stream = Json("""{"version":1,"buses":[{"name":"Master","volume":0.5},{"name":"Ambient","parent":"Music","volume":0.4}]}""");
        var mix = AudioMixAsset.Load(stream);
        using var mixer = new Torch.Audio.AudioMixer(".");
        var buses = mix.Apply(mixer);
        Assert.Equal(.2f, buses["Ambient"].EffectiveVolume, 3);
        using var invalid = Json("""{"version":1,"buses":[{"name":"A","parent":"B"},{"name":"B","parent":"A"}]}""");
        Assert.Throws<InvalidDataException>(() => AudioMixAsset.Load(invalid));
    }

    [Fact]
    public void UiLayoutCreatesNamedControls()
    {
        using var stream = Json("""{"version":1,"width":960,"height":540,"elements":[{"name":"Play","type":"Button","x":10,"y":20,"width":100,"height":40,"text":"Play"}]}""");
        var asset = UiLayoutAsset.Load(stream);
        using var scene = new Scene();
        var panel = asset.Instantiate(scene.UI);
        var button = Assert.IsType<UI.UiButton>(Assert.Single(panel.Children));
        Assert.Equal("Play", button.AccessibleName);
        Assert.Equal(10, button.Position.X);
    }
}
