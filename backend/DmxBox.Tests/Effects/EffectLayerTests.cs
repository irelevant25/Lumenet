namespace DmxBox.Tests.Effects;

/// <summary>
/// The layers of an effect (Effects 2): played with it in their order, each at its share of the effect's
/// speed from its own offset, its size and spread scaled by the effect's live ones; and an effect or a
/// layer that follows the sound of an input, its level, size or spread changing with the bass, the
/// loudness or the beat, silence when nothing was heard for half a second.
/// </summary>
public sealed class EffectLayerTests
{
    private readonly ManualTime _time = new();
    private readonly Desk _desk;

    public EffectLayerTests()
    {
        _desk = new Desk(_time);
    }

    private int[] Output(int from, int count) => [.. _desk.GetOutput().Skip(from - 1).Take(count).Select(level => (int)level)];

    // An effect at one cycle a second, without a fade, on the lights given.
    private static Effect On(int number, string kind, string shape, params int[] lights) =>
        new(number, $"Effect {number}", kind, shape) { Lights = lights, Speed = 60, Spread = 0 };

    private void Start(Effect effect)
    {
        _desk.SetEffect(effect);
        _desk.SetEffectControl(effect.Number, "go", 1);
    }

    [Fact]
    public void ALayerThatMasksLiesOverTheLayerUnderItInTheSameEffect()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par()));
        Start(On(1, Effect.ColorKind, "chase", 1) with
        {
            Colors = ["#ff0000"],
            Layers = [On(1, Effect.IntensityKind, "sine", 1) with { Blend = Effect.MaskBlend }],
        });

        Assert.Equal([0, 255, 0, 0], Output(1, 4));     // red, masked at the bottom of the wave
        _time.Pass(0.5);
        Assert.Equal([255, 255, 0, 0], Output(1, 4));   // and let through at its top
    }

    [Fact]
    public void ALayerRunsAtItsShareOfTheEffectsSpeedFromItsOwnStart()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par(), EffectRuleTests.Par(id: 6, address: 5, x: 3)));
        Start(On(1, Effect.IntensityKind, "rampup", 1) with
        {
            Layers = [On(1, Effect.IntensityKind, "rampup", 6) with { SpeedFactor = 2, Offset = 25 }],
        });

        _time.Pass(0.25);
        Assert.Equal(64, Output(1, 1)[0]);    // the effect a quarter of the way up
        Assert.Equal(191, Output(5, 1)[0]);   // its layer at twice the pace, a quarter ahead: three quarters
    }

    [Fact]
    public void TheLiveSizeOfTheEffectScalesTheSizesOfItsLayers()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par(), EffectRuleTests.Par(id: 6, address: 5, x: 3)));
        Start(On(1, Effect.IntensityKind, "sine", 1) with
        {
            Layers = [On(1, Effect.IntensityKind, "sine", 6) with { Size = 50 }],
        });

        Assert.Equal(128, Output(5, 1)[0]);   // half deep: from half to full
        _desk.SetEffectControl(1, "size", 50);
        Assert.Equal(191, Output(5, 1)[0]);   // the effect at half its size: the layer a quarter deep
    }

    [Fact]
    public void AnEffectFollowsTheBassOfASoundInputAsMuchAsItsDepthSays()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par()));
        Effect bass = On(1, Effect.IntensityKind, "sine", 1) with { Size = 0, Follows = "bass" };   // full, as loud as the bass
        Start(bass);
        Assert.Equal(0, Output(1, 1)[0]);     // nothing heard yet: silence

        _desk.HearSound("", level: 0.5, bass: 0.25, mid: 0.1, treble: 0.1, beat: false);
        Assert.Equal(64, Output(1, 1)[0]);    // a quarter of the bass

        _desk.SetEffect(bass with { Depth = 50 });
        Assert.Equal(159, Output(1, 1)[0]);   // half of it follows the bass, half stays

        _desk.SetEffect(bass);
        _time.Pass(0.6);
        Assert.Equal(0, Output(1, 1)[0]);     // nothing heard for half a second: silence again
    }

    [Fact]
    public void TheBeatFlashesTheEffectAndFadesFast()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par()));
        Start(On(1, Effect.IntensityKind, "sine", 1) with { Size = 0, Follows = "beat", Input = "output:" });

        _desk.HearSound("output:", 0, 0, 0, 0, beat: true);
        Assert.Equal(255, Output(1, 1)[0]);
        _time.Pass(0.12);
        Assert.Equal(94, Output(1, 1)[0]);    // to a third in an eighth of a second
        _time.Pass(0.18);
        Assert.Equal(21, Output(1, 1)[0]);
    }

    [Fact]
    public void TheInputsTheEffectsAndTheirLayersFollowAreListedOnce()
    {
        _desk.SetEffect(On(1, Effect.IntensityKind, "sine") with { Follows = "bass" });
        _desk.SetEffect(On(2, Effect.ColorKind, "fade") with
        {
            Follows = "level",
            Layers = [On(2, Effect.PixelKind, "rain") with { Follows = "beat", Input = "output:Speakers" }],
        });
        _desk.SetEffect(On(3, Effect.PixelKind, "fire"));

        Assert.Equal(["", "output:Speakers"], _desk.FollowedInputs());
    }

    [Fact]
    public void AnEffectHasAtMostThreeLayersOfItsOwnAndALayerHasNone()
    {
        Effect layer = On(1, Effect.IntensityKind, "sine", 1);
        Assert.Throws<DeskException>(() => (On(1, Effect.ColorKind, "fade") with { Layers = [layer, layer, layer, layer] }).Checked());
        Assert.Throws<DeskException>(() => (On(1, Effect.ColorKind, "fade") with { Layers = [layer with { Layers = [layer] }] }).Checked());
        Assert.Throws<DeskException>(() => (On(1, Effect.ColorKind, "fade") with { Layers = [layer with { SpeedFactor = 5 }] }).Checked());
        Assert.Throws<DeskException>(() => (On(1, Effect.ColorKind, "fade") with { Follows = "pitch" }).Checked());
        Assert.Throws<DeskException>(() => (On(1, Effect.ColorKind, "fade") with { Follows = "bass", Changes = "speed" }).Checked());

        // A layer's name, speed, fades and times are its effect's.
        Effect kept = (On(4, Effect.ColorKind, "fade") with
        {
            Speed = 90,
            Layers = [layer with { Name = "Mine", Speed = 3, FadeIn = 2, Times = 4, Number = 9 }],
        }).Checked();
        Effect only = kept.Layers[0];
        Assert.Equal((4, "", 90.0, 0.0, 0), (only.Number, only.Name, only.Speed, only.FadeIn, only.Times));
        Assert.Equal(1, kept.SpeedFactor);
    }
}
