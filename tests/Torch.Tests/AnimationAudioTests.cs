using Torch.Animation;
using Torch.Audio;

namespace Torch.Tests;

public sealed class AnimationAudioTests
{
    [Fact]
    public void AudioBusCombinesVolumeAndMuteThroughParent()
    {
        var master = new AudioBus("Master") { Volume = 0.8f };
        var effects = new AudioBus("Effects", master) { Volume = 0.5f };
        Assert.Equal(0.4f, effects.EffectiveVolume, 3);
        master.Muted = true;
        Assert.Equal(0, effects.EffectiveVolume);
    }

    [Fact]
    public void FloatKeyframeTrackInterpolatesWithConfiguredEasing()
    {
        var track = new FloatKeyframeTrack([
            new(0, 0, Easing.QuadraticIn),
            new(2, 8)
        ]);
        Assert.Equal(2, track.Sample(1));
        Assert.Equal(8, track.Sample(3));
        Assert.Equal(0, track.Sample(-1));
    }

    [Fact]
    public void SpriteAnimationValidatesFramesAndComputesDuration()
    {
        var animation = new SpriteAnimation([
            new(new TextureRegion(0, 0, 16, 16), 0.1f),
            new(new TextureRegion(16, 0, 16, 16), 0.2f)
        ]);
        Assert.Equal(0.3f, animation.Duration, 3);
        Assert.True(animation.Loop);
        Assert.Throws<ArgumentException>(() => new SpriteAnimation([new(new TextureRegion(0, 0, 8, 8), 0)]));
    }
}
