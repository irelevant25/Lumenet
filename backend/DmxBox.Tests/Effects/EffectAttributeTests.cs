using System.Text.Json;

namespace DmxBox.Tests.Effects;

/// <summary>
/// Intensities on attributes (Effects 2): the channel found by its name in the fixture library (or the
/// strobe at a light's letter S), the wave between its lowest and highest, taking the channel over from
/// the rest as far as its fader is up or swinging it around where the rest puts it; the brightness left
/// alone. And the new waves: triangle, steps and smooth random.
/// </summary>
public sealed class EffectAttributeTests
{
    private readonly ManualTime _time = new();
    private readonly Desk _desk;

    public EffectAttributeTests()
    {
        _desk = new Desk(_time);
    }

    // A spot from the library at 101-113: pan, tilt, dimmer, shutter, zoom (16 bits), a gobo wheel and its
    // rotation, a prism and its rotation, a CTO, frost and focus.
    private static FixtureType ZoomSpot() => new(1, "Maker", "Zoom spot", "13-channel", "maker/zoom-spot",
    [
        new FixtureChannel("Pan", "P"),
        new FixtureChannel("Tilt", "T"),
        new FixtureChannel("Dimmer", "D"),
        new FixtureChannel("Shutter", "S"),
        new FixtureChannel("Zoom", "X"),
        new FixtureChannel("Zoom fine", "F") { Fine = 4 },
        new FixtureChannel("Gobo Wheel", "X"),
        new FixtureChannel("Gobo Rotation", "X"),
        new FixtureChannel("Prism", "X"),
        new FixtureChannel("Prism Rotation", "X"),
        new FixtureChannel("CTO", "X"),
        new FixtureChannel("Frost", "X"),
        new FixtureChannel("Focus", "X"),
    ]);

    private static StageLight Spot() => new(1, "Spot", 101, "PTDSXFXXXXXXX", null, 4, 2, 0) { Type = 1 };

    private static StagePlan Plan(params StageLight[] lights) => new(16, 10, lights) { Types = [ZoomSpot()] };

    private static Effect On(string attribute, string shape = "sine") =>
        new(1, attribute, Effect.IntensityKind, shape) { Lights = [1, 2], Speed = 60, Spread = 0, Attribute = attribute };

    private int[] Output(int from, int count) => [.. _desk.GetOutput().Skip(from - 1).Take(count).Select(level => (int)level)];

    private void Start(Effect effect)
    {
        _desk.SetEffect(effect);
        _desk.SetEffectControl(effect.Number, "go", 1);
    }

    [Fact]
    public void TheChannelOfAnAttributeIsFoundByItsNameTheBetterOneWhereTwoFit()
    {
        FixtureType spot = ZoomSpot();
        Assert.Equal(4, EffectAttributes.ChannelOf(spot, EffectAttributes.Zoom));   // not its fine part
        Assert.Equal(12, EffectAttributes.ChannelOf(spot, EffectAttributes.Focus));
        Assert.Equal(-1, EffectAttributes.ChannelOf(spot, EffectAttributes.Iris));
        Assert.Equal(6, EffectAttributes.ChannelOf(spot, EffectAttributes.Gobo));
        Assert.Equal(7, EffectAttributes.ChannelOf(spot, EffectAttributes.GoboRotation));
        Assert.Equal(9, EffectAttributes.ChannelOf(spot, EffectAttributes.Prism));   // the rotation of the prism
        Assert.Equal(3, EffectAttributes.ChannelOf(spot, EffectAttributes.Strobe));  // the shutter
        Assert.Equal(10, EffectAttributes.ChannelOf(spot, EffectAttributes.Temperature));
        Assert.Equal(11, EffectAttributes.ChannelOf(spot, EffectAttributes.Frost));

        // A rotating gobo wheel chooses gobos; the rotation is the channel of its own beside it.
        FixtureType turning = spot with
        {
            Channels = [new FixtureChannel("Rotating Gobo Wheel", "X"), new FixtureChannel("Gobo Rotation", "X"), new FixtureChannel("Static Gobo Wheel", "X")],
        };
        Assert.Equal(1, EffectAttributes.ChannelOf(turning, EffectAttributes.GoboRotation));
        Assert.Equal(2, EffectAttributes.ChannelOf(turning, EffectAttributes.Gobo));
        Assert.Equal(0, EffectAttributes.ChannelOf(turning with { Channels = turning.Channels[..1] }, EffectAttributes.GoboRotation));
    }

    [Fact]
    public void AWaveOnTheZoomTakesItOverBetweenItsLowestAndHighestInSixteenBitsAndLeavesTheLightAlone()
    {
        _desk.SetStage(Plan(Spot(), EffectRuleTests.Par(id: 2, address: 1)));
        Start(On(EffectAttributes.Zoom) with { Low = 20, High = 80 });

        Assert.Equal([51, 51], Output(105, 2));   // 20 %: 13107 of 65535
        Assert.Equal([0, 0, 0, 0], Output(1, 4)); // the PAR has no zoom: it takes no part
        Assert.Equal(0, Output(103, 1)[0]);       // the spot's dimmer stays where the rest has it

        _time.Pass(0.5);
        Assert.Equal([204, 204], Output(105, 2)); // the top of the wave: 80 %

        Assert.Equal([1], EffectRig.Of(Plan(Spot(), EffectRuleTests.Par(id: 2, address: 1)), On(EffectAttributes.Zoom)).Targets.Select(target => target.Light.Id));
    }

    [Fact]
    public void AWaveThatAddsSwingsTheChannelAroundWhereTheRestPutsIt()
    {
        _desk.SetStage(Plan(Spot()));
        _desk.SetChannel(108, 128);   // the gobo rotation half way
        Start(On(EffectAttributes.GoboRotation) with { Low = 0, High = 40, Blend = Effect.AddBlend });

        Assert.Equal(77, Output(108, 1)[0]);   // 20 % below the middle of its range
        _time.Pass(0.5);
        Assert.Equal(179, Output(108, 1)[0]);  // and 20 % above it
    }

    [Fact]
    public void ALightOfLettersHasItsStrobeAtTheLetterS()
    {
        _desk.SetStage(new StagePlan(16, 10, [new StageLight(1, "Strobe", 1, "DS", null, 2, 2, 0)]));
        Start(On(EffectAttributes.Strobe) with { Low = 10, High = 100 });

        Assert.Equal([0, 26], Output(1, 2));   // the strobe at 10 %, the dimmer left alone
    }

    [Fact]
    public void TheNewWavesGoUpAndDownInATriangleInStepsOrGlideAtRandom()
    {
        Effect triangle = new(1, "", Effect.IntensityKind, "triangle");
        Assert.Equal(0.5, EffectEngine.Wave(triangle, 0.25, 1), 9);
        Assert.Equal(1, EffectEngine.Wave(triangle, 0.5, 1), 9);
        Assert.Equal(0.5, EffectEngine.Wave(triangle, 0.75, 1), 9);

        Effect steps = triangle with { Shape = "steps" };
        Assert.Equal([0, 1 / 3.0, 2 / 3.0, 1], new[] { 0.1, 0.3, 0.6, 0.8 }.Select(phase => EffectEngine.Wave(steps, phase, 1)));

        Effect smooth = triangle with { Shape = "smooth", Seed = 4 };
        double[] levels = [.. Enumerable.Range(0, 400).Select(step => EffectEngine.Wave(smooth, step / 100.0, 1))];
        Assert.All(levels, level => Assert.InRange(level, 0, 1));
        Assert.True(levels.Zip(levels.Skip(1)).Max(pair => Math.Abs(pair.First - pair.Second)) < 0.05, "it glides, it does not jump");
        Assert.True(levels.Max() - levels.Min() > 0.2);
    }

    [Fact]
    public void OnlyAnIntensityMovesAnAttributeAndItTakesOverOrAdds()
    {
        Assert.Throws<DeskException>(() => new Effect(1, "", Effect.ColorKind, "fade") { Attribute = "zoom" }.Checked());
        Assert.Throws<DeskException>(() => new Effect(1, "", Effect.IntensityKind, "sine") { Attribute = "smoke" }.Checked());
        Assert.Throws<DeskException>(() => new Effect(1, "", Effect.IntensityKind, "sine") { Attribute = "zoom", Blend = Effect.MaskBlend }.Checked());
        Assert.Throws<DeskException>(() => new Effect(1, "", Effect.IntensityKind, "sine") { Attribute = "zoom", High = 101 }.Checked());
        Assert.Equal(EffectAttributes.Brightness, new Effect(1, "", Effect.IntensityKind, "sine") { Attribute = "Dimmer" }.Checked().Attribute);
        Assert.Equal(EffectAttributes.Iris, new Effect(1, "", Effect.IntensityKind, "sine") { Attribute = " IRIS " }.Checked().Attribute);
    }

    [Fact]
    public void AnIntensityOnAnAttributeComesBackWholeFromTheFile()
    {
        _desk.SetStage(Plan(Spot()));
        _desk.SetEffect(On(EffectAttributes.Zoom) with { Lights = [1], Low = 20, High = 80 });

        string text = ProjectFormat.WriteText(_desk.GetProject().Content);
        using (JsonDocument file = JsonDocument.Parse(text))
        {
            Assert.Equal(15, file.RootElement.GetProperty("version").GetInt32());
            JsonElement effect = file.RootElement.GetProperty("effects")[0];
            Assert.Equal("zoom", effect.GetProperty("attribute").GetString());
            Assert.Equal([20, 80], effect.GetProperty("range").EnumerateArray().Select(part => part.GetInt32()));
        }

        var loaded = new Desk(_time);
        loaded.ReplaceProject(ProjectFormat.ReadText(text));
        Effect back = loaded.GetEffects()[0];
        Assert.Equal((EffectAttributes.Zoom, 20, 80), (back.Attribute, back.Low, back.High));
    }
}
