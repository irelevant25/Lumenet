namespace DmxBox.Tests.Effects;

/// <summary>
/// Effects that add, mask or subtract (Effects 2): they act on top of the rest of the desk and of the
/// effects that mix as usual, whenever they started; a movement that adds goes on from where the
/// head is taken already.
/// </summary>
public sealed class EffectBlendTests
{
    private readonly ManualTime _time = new();
    private readonly Desk _desk;

    public EffectBlendTests()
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

    private void Look(int from, params int[] levels)
    {
        for (int index = 0; index < levels.Length; index++)
            _desk.SetChannel(from + index, (byte)levels[index]);
    }

    [Fact]
    public void AnIntensityThatMasksLetsTheLookRiseAndFallWithItsWave()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par(), EffectRuleTests.Par(id: 6, address: 5, x: 3)));
        Look(1, 255, 255);   // the first PAR full red, the second dark
        Start(On(1, Effect.IntensityKind, "sine", 1, 6) with { Blend = Effect.MaskBlend });

        Assert.Equal([0, 255, 0, 0], Output(1, 4));     // the sine starts at dark: nothing of the look is let through
        _time.Pass(1 / 6.0);
        Assert.Equal([64, 255, 0, 0], Output(1, 4));    // a quarter up: a quarter of the look, by its dimmer
        _time.Pass(1 / 3.0);
        Assert.Equal([255, 255, 0, 0], Output(1, 4));   // the top of the wave: the whole look
        Assert.Equal([0, 0, 0, 0], Output(5, 4));       // a mask gives no light of its own
    }

    [Fact]
    public void APatternThatAddsPutsItsLightOnTopOfTheLook()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Bar()));
        Look(41, 255);   // the first cell red
        Start(On(1, Effect.PixelKind, "bars", 4) with { Colors = ["#00ff00"], Size = 50, Duty = 50, Blend = Effect.AddBlend });

        // Bars half the bar long: the first, third and fourth cells lit. Red and green add up to yellow.
        Assert.Equal([255, 255, 0, 0, 0, 0, 0, 255, 0, 0, 255, 0], Output(41, 12));
    }

    [Fact]
    public void APatternThatMasksLetsTheLookThroughOnlyWhereItIsWhite()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Bar()));
        Look(41, [.. Enumerable.Repeat(255, 12)]);   // all cells white
        Start(On(1, Effect.PixelKind, "bars", 4) with { Colors = ["#ffffff", "#000000"], Size = 50, Duty = 50, Blend = Effect.MaskBlend });

        Assert.Equal([255, 255, 255, 0, 0, 0, 255, 255, 255, 255, 255, 255], Output(41, 12));
    }

    [Fact]
    public void AColorThatMasksFiltersTheLookAsMuchAsItsFaderSays()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par()));
        Look(1, 255, 255, 255, 255);   // white
        Start(On(1, Effect.ColorKind, "chase", 1) with { Colors = ["#ff0000"], Blend = Effect.MaskBlend });

        Assert.Equal([255, 255, 0, 0], Output(1, 4));     // a red filter
        _desk.SetEffectControl(1, "level", 50);
        Assert.Equal([255, 255, 127, 127], Output(1, 4)); // half of it
    }

    [Fact]
    public void AColorThatSubtractsTakesItsColorOutOfTheLook()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par()));
        Look(1, 255, 255, 255, 255);   // white
        Start(On(1, Effect.ColorKind, "chase", 1) with { Colors = ["#ff0000"], Blend = Effect.SubtractBlend });

        Assert.Equal([255, 0, 255, 255], Output(1, 4));   // white without red: cyan
    }

    [Fact]
    public void AMaskActsOnTopOfAnEffectThatMixesAsUsualEvenOneStartedAfterIt()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par()));
        Start(On(1, Effect.IntensityKind, "sine", 1) with { Blend = Effect.MaskBlend });
        Start(On(2, Effect.ColorKind, "chase", 1) with { Colors = ["#ff0000"] });   // lights the dark PAR red

        Assert.Equal([0, 255, 0, 0], Output(1, 4));     // the bottom of the mask's wave: red, but the dimmer down
        _time.Pass(0.5);
        Assert.Equal([255, 255, 0, 0], Output(1, 4));   // its top
    }

    [Fact]
    public void AMovementThatAddsGoesOnFromWhereTheMovementUnderItTakesTheHead()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Head()));
        Start(On(1, Effect.MovementKind, "circle", 3) with { Size = 20, CenterPan = 50, CenterTilt = 50 });
        Start(On(2, Effect.MovementKind, "pan", 3) with { Size = 10, CenterPan = 20, CenterTilt = 20, Blend = Effect.AddBlend });

        _time.Pass(0.125);   // an eighth of a cycle: the circle is up and to the right, the swing to the right
        Assert.Equal([155, 109], Output(31, 2));   // its own center is not used: it adds to the circle

        _desk.SetEffectControl(2, "go", 0);
        Assert.Equal([146, 109], Output(31, 2));   // the circle alone
    }

    [Fact]
    public void AMovementMixesAsUsualOrAddsAndTheOthersCanAlsoMaskOrSubtract()
    {
        Assert.Throws<DeskException>(() => new Effect(1, "", Effect.MovementKind, "circle") { Blend = Effect.MaskBlend }.Checked());
        Assert.Throws<DeskException>(() => new Effect(1, "", Effect.ColorKind, "fade") { Blend = "multiply" }.Checked());
        Assert.Equal(Effect.UsualBlend, new Effect(1, "", Effect.ColorKind, "fade") { Blend = " Usual " }.Checked().Blend);
        Assert.Equal(Effect.MaskBlend, new Effect(1, "", Effect.PixelKind, "bars") { Blend = "MASK" }.Checked().Blend);
        Assert.Equal(Effect.AddBlend, new Effect(1, "", Effect.MovementKind, "circle") { Blend = "add" }.Checked().Blend);
    }
}
