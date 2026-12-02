namespace DmxBox.Tests.Effects;

/// <summary>
/// The pixel patterns of Effects 2 (wipe, checker, spiral, fire, rain) and how every pattern takes its
/// colors: bars and rings all of them but the last in turn, the last between; sparkles each one of them.
/// </summary>
public sealed class EffectPatternTests
{
    private const string Red = "#ff0000";
    private const string Green = "#00ff00";
    private const string Blue = "#0000ff";

    // A wall of four bars of four cells, one behind the other on the plan: 16 pixels in a grid of 4 by 4,
    // a square apart, the bar at the back first.
    private static StagePlan Wall() => new(16, 10, [.. Enumerable.Range(1, 4).Select(row =>
        new StageLight(row, $"Bar {row}", 1 + ((row - 1) * 12), "RGBRGBRGBRGB", null, 8, row, 0) { Shape = StageLight.Square, Width = 4 })]);

    private static Effect Pattern(string shape, params string[] colors) =>
        new Effect(1, shape, Effect.PixelKind, shape) { Lights = [1, 2, 3, 4], Colors = colors }.Checked();

    // What the pattern gives every pixel at a moment, row by row from the back: the color and how bright.
    private static (string Color, double Bright)[] At(Effect effect, double cycles)
    {
        EffectRig rig = EffectRig.Of(Wall(), effect);
        return [.. rig.Pixels
            .Select(pixel => EffectEngine.Pattern(effect, rig, pixel, cycles, effect.Size))
            .Select(given => (given.Color.Hex, Math.Round(given.Brightness, 3)))];
    }

    private static double[] Brightness(Effect effect, double cycles) => [.. At(effect, cycles).Select(given => given.Bright)];

    private static string[] Colors(Effect effect, double cycles) => [.. At(effect, cycles).Select(given => given.Color)];

    [Fact]
    public void ThePixelsKnowTheirColumnAndRowAmongThePlacesOfAll()
    {
        EffectRig rig = EffectRig.Of(Wall(), Pattern("checker"));

        Assert.Equal([0, 1, 2, 3, 0, 1, 2, 3], rig.Pixels.Take(8).Select(pixel => pixel.Column));
        Assert.Equal([0, 0, 0, 0, 1, 1, 1, 1], rig.Pixels.Take(8).Select(pixel => pixel.Row));
        Assert.Equal(3, rig.Pixels[^1].Row);
    }

    [Fact]
    public void BarsAndRingsTakeTheColorsInTurnAndTheLastLiesBetweenThem()
    {
        // Bars half the wall long, half of each lit: with two colors red bars on blue, as before.
        Effect two = Pattern("bars", Red, Blue) with { Size = 50 };
        Assert.Equal([Red, Blue, Red, Red], Colors(two, 0).Take(4));

        // With three, the bars are red and green in turn, blue between them.
        Effect three = Pattern("bars", Red, Green, Blue) with { Size = 50 };
        Assert.Equal([Red, Blue, Green, Red], Colors(three, 0).Take(4));

        // Rings from the left end: the ring at the start is red, the next one green, blue between.
        Effect ripple = Pattern("ripple", Red, Green, Blue) with { Size = 34, PointX = 6.5, PointY = 1 };
        EffectRig rig = EffectRig.Of(Wall(), ripple);
        (EffectEngine.Rgb Color, double Brightness) start = EffectEngine.Pattern(ripple, rig, rig.Pixels[0], 0, ripple.Size);
        Assert.Equal(Red, start.Color.Hex);
        (EffectEngine.Rgb Color, double Brightness) later = EffectEngine.Pattern(ripple, rig, rig.Pixels[0], 1, ripple.Size);
        Assert.Equal(Green, later.Color.Hex);   // a cycle on, the next ring is at the point
    }

    [Fact]
    public void SparklesFlashInEachOfTheColors()
    {
        Effect sparkle = Pattern("sparkle", Red, Blue) with { Size = 100 };
        EffectRig rig = EffectRig.Of(Wall(), sparkle);
        string[] flashes = [.. Enumerable.Range(0, 200)
            .SelectMany(step => rig.Pixels.Select(pixel => EffectEngine.Pattern(sparkle, rig, pixel, step / 4.0, 100)))
            .Where(given => given.Brightness > 0)
            .Select(given => given.Color.Hex)
            .Distinct()
            .Order()];

        Assert.Equal([Blue, Red], flashes);
    }

    [Fact]
    public void AWipeOfOneColorComesInAndGoesOutAgain()
    {
        Effect wipe = Pattern("wipe", Red) with { Size = 1 };   // a hard edge

        Assert.Equal([0, 0, 0, 0], Brightness(wipe, 0).Take(4));          // nothing yet
        Assert.Equal([1, 1, 0, 0], Brightness(wipe, 0.25).Take(4));       // halfway across in the first half
        Assert.Equal([0, 0, 1, 1], Brightness(wipe, 0.75).Take(4));       // and out again in the second
        Assert.All(Colors(wipe, 0.25), color => Assert.Equal(Red, color));
    }

    [Fact]
    public void WithMoreColorsEachWipesOverTheOneBefore()
    {
        Effect wipe = Pattern("wipe", Red, Green, Blue) with { Size = 1 };

        Assert.Equal([Green, Green, Red, Red], Colors(wipe, 0.5).Take(4));   // green halfway over red, in the second third
        Assert.Equal([Red, Red, Blue, Blue], Colors(wipe, 1 / 6.0).Take(4)); // red halfway over blue, in the first
        Assert.All(Brightness(wipe, 0.5), bright => Assert.Equal(1, bright));
    }

    [Fact]
    public void ACheckerSwapsItsSquaresTwiceACycle()
    {
        // Squares of one cell (12 % to 37 %) in red and dark.
        Effect checker = Pattern("checker", Red) with { Size = 25 };
        Assert.Equal([1, 0, 1, 0, 0, 1, 0, 1], Brightness(checker, 0).Take(8));
        Assert.Equal([0, 1, 0, 1, 1, 0, 1, 0], Brightness(checker, 0.5).Take(8));

        // Squares of two cells at 50 %, in red and blue.
        Effect two = Pattern("checker", Red, Blue) with { Size = 50 };
        Assert.Equal([Red, Red, Blue, Blue, Red, Red, Blue, Blue], Colors(two, 0).Take(8));
        Assert.Equal([Blue, Blue, Red, Red], Colors(two, 0).Skip(8).Take(4));
    }

    [Fact]
    public void ASpiralTurnsInTheColorsOfTheRainbowOrInItsOwn()
    {
        Effect rainbow = Pattern("spiral");
        Assert.All(Brightness(rainbow, 0), bright => Assert.Equal(1, bright));
        Assert.True(Colors(rainbow, 0).Distinct().Count() > 4);

        Effect one = Pattern("spiral", Red);
        Assert.All(Colors(one, 0), color => Assert.Equal(Red, color));
        Assert.True(Brightness(one, 0).Distinct().Count() > 2);   // its arms fade in and out

        Effect two = Pattern("spiral", Red, Blue);
        Assert.All(Brightness(two, 0.3), bright => Assert.Equal(1, bright));
        Assert.NotEqual(Colors(two, 0), Colors(two, 0.5));        // it turns
    }

    [Fact]
    public void FireIsHottestAtItsFootAndReachesAsHighAsItsSize()
    {
        // Rising to the back of the stage (270°): the bar at the front is its foot. Half the wall high.
        Effect fire = Pattern("fire") with { Angle = 270, Size = 50 };
        double[][] frames = [.. Enumerable.Range(0, 100).Select(step => Brightness(fire, step / 25.0))];
        double Row(int row) => frames.Average(frame => frame.Skip(row * 4).Take(4).Average());

        Assert.True(Row(3) > 0.3, $"the foot is at {Row(3):0.00}");
        Assert.True(Row(3) > Row(2));
        Assert.Equal(0, Row(1));   // above half the wall nothing burns
        Assert.Equal(0, Row(0));

        // It flickers: the foot is not the same from one moment to the next.
        Assert.True(frames.Select(frame => frame[12]).Distinct().Count() > 20);

        // In its own colors: from the first at its coolest to the last at its hottest.
        Effect blue = Pattern("fire", Blue, "#ffffff") with { Angle = 270, Size = 50 };
        Assert.All(At(blue, 0.3).Where(given => given.Bright > 0), given => Assert.Equal(1, EffectEngine.Rgb.Of(given.Color).B, 3));
    }

    [Fact]
    public void RainFallsTheWayOfItsAngleWithATailBehindEachDrop()
    {
        // Falling to the front (90°), a tail half the wall long: watch the first column.
        Effect rain = Pattern("rain", Blue) with { Angle = 90, Size = 100 };
        double[] Column(double cycles) => [.. Brightness(rain, cycles).Where((_, index) => index % 4 == 0)];

        // The moment a drop is on the third row from the back...
        double moment = Enumerable.Range(0, 3000).Select(step => step / 1000.0).MaxBy(cycles => Column(cycles)[2]);
        double[] column = Column(moment);
        Assert.True(column[2] > 0.95);
        Assert.InRange(column[1], 0.2, 0.5);   // the tail behind it, a third of the wall back
        Assert.Equal(0, column[3]);            // nothing in front of it yet

        // ...and it gets to the front row soon after, at its lane's pace (0.6 to 1.4 times the speed).
        double reached = Enumerable.Range(1, 500).Select(step => moment + (step / 1000.0)).First(cycles => Column(cycles)[3] > 0.95);
        Assert.InRange(reached - moment, 0.1, 0.3);
        Assert.All(Colors(rain, moment).Where((_, index) => index % 4 == 0), color => Assert.Equal(Blue, color));
    }

    [Fact]
    public void ThePatternsOfEffects2ComeBackTheSameForTheSameSeed()
    {
        foreach (string shape in Effect.NewerShapes[Effect.PixelKind])
        {
            Effect effect = Pattern(shape, Red, Blue) with { Seed = 3, Angle = 90 };
            Assert.Equal(At(effect, 1.37), At(effect, 1.37));
        }
    }
}
