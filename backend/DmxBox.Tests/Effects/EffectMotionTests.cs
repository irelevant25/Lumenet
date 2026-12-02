namespace DmxBox.Tests.Effects;

/// <summary>
/// The movements and the timing of Effects 2: a square, a triangle, a Lissajous figure and a movement
/// drawn point by point; a shape as wide, as high and as turned as the effect says; an effect that runs
/// there and back, a set number of times, or starts into its cycle.
/// </summary>
public sealed class EffectMotionTests
{
    private readonly ManualTime _time = new();
    private readonly Desk _desk;

    public EffectMotionTests()
    {
        _desk = new Desk(_time);
    }

    private static Effect Movement(string shape) => new Effect(1, shape, Effect.MovementKind, shape).Checked();

    private static (double, double) At(Effect effect, double phase)
    {
        (double pan, double tilt) = EffectEngine.Movement(effect, phase, 1);
        return (Math.Round(pan, 6) + 0.0, Math.Round(tilt, 6) + 0.0);
    }

    [Fact]
    public void ASquareAndATriangleGoRoundTheirSidesFromTheMiddleOfTheirTopAtAnEvenPace()
    {
        Effect square = Movement("square");
        Assert.Equal((0.0, -0.5), At(square, 0));
        Assert.Equal((0.5, -0.5), At(square, 0.125));   // half a side along: the corner
        Assert.Equal((0.5, 0.0), At(square, 0.25));
        Assert.Equal((0.0, 0.5), At(square, 0.5));
        Assert.Equal((-0.5, 0.0), At(square, 0.75));

        Effect triangle = Movement("triangle");
        Assert.Equal((0.0, -0.5), At(triangle, 0));
        Assert.Equal((0.5, 0.5), At(triangle, Math.Sqrt(1.25) / (Math.Sqrt(1.25) * 2 + 1)));   // its first side, by length
    }

    [Fact]
    public void ALissajousFigureSwingsThePanAndTheTiltAsOftenAsItSays()
    {
        Effect circle = Movement("lissajous") with { PanSwings = 1, TiltSwings = 1 };
        Assert.Equal((0.5, 0.0), At(circle, 0));
        Assert.Equal((0.0, 0.5), At(circle, 0.25));   // once each way: a circle

        Effect figure = Movement("lissajous");   // 3 and 2 at first
        Assert.Equal((0.5, 0.0), At(figure, 0));
        Assert.Equal((0.0, 0.433013), At(figure, 1 / 12.0));   // the pan through the middle a twelfth of the way, three times as fast as a circle
        Assert.Equal((-0.5, 0.433013), At(figure, 1 / 6.0));   // and at its other end a sixth of the way
    }

    [Fact]
    public void AMovementDrawnPointByPointGoesRoundItsPointsInStraightLinesOrASmoothCurve()
    {
        Effect diamond = new Effect(1, "Diamond", Effect.MovementKind, "drawn") { Points = [0, -50, 50, 0, 0, 50, -50, 0] }.Checked();
        Assert.Equal((0.0, -0.5), At(diamond, 0));
        Assert.Equal((0.25, -0.25), At(diamond, 0.125));   // straight along its first side
        Assert.Equal((0.5, 0.0), At(diamond, 0.25));

        Effect smooth = diamond with { Smooth = true };
        Assert.Equal((0.0, -0.5), At(smooth, 0));          // through the points
        (double pan, double tilt) = At(smooth, 0.125);
        Assert.True(Math.Sqrt((pan * pan) + (tilt * tilt)) > 0.36, "the curve bulges out between two points");

        Assert.Throws<DeskException>(() => new Effect(1, "", Effect.MovementKind, "drawn") { Points = [0, 0, 10, 10] }.Checked());
        Assert.Throws<DeskException>(() => new Effect(1, "", Effect.MovementKind, "drawn") { Points = [0, 0, 10, 10, 60, 0] }.Checked());
        Assert.Throws<DeskException>(() => new Effect(1, "", Effect.MovementKind, "drawn") { Points = [0, 0, 10] }.Checked());
    }

    [Fact]
    public void AShapeIsAsWideAndAsHighAsTheEffectSaysAndTurnedClockwise()
    {
        Effect circle = Movement("circle");
        Assert.Equal((0.0, -0.25), At(circle with { Height = 50 }, 0));
        Assert.Equal((0.25, 0.0), At(circle with { Width = 50 }, 0.25));
        Assert.Equal((0.5, 0.0), At(circle with { Rotation = 90 }, 0));   // its top turned to the right

        // A pan swing that is turned moves the tilt as well.
        Assert.False(EffectEngine.UsesTilt(Movement("pan")));
        Assert.True(EffectEngine.UsesTilt(Movement("pan") with { Rotation = 30 }));
        Assert.False(EffectEngine.UsesTilt(Movement("pan") with { Rotation = 180 }));
    }

    [Fact]
    public void AnEffectRunsThereAndBackASetNumberOfTimesOrStartsIntoItsCycle()
    {
        Effect effect = Movement("circle");
        Assert.Equal(1.25, EffectEngine.RunAt(effect, 1.25));

        Effect bounces = effect with { Run = Effect.Bounce };
        Assert.Equal(0.25, EffectEngine.RunAt(bounces, 0.25), 9);
        Assert.Equal(0.75, EffectEngine.RunAt(bounces, 1.25), 9);   // on its way back
        Assert.Equal(2.25, EffectEngine.RunAt(bounces, 2.25), 9);   // and there again
        Assert.Equal(2, EffectEngine.RoundOf(bounces));

        Effect twice = effect with { Times = 2 };
        Assert.Equal(1.5, EffectEngine.RunAt(twice, 1.5), 9);
        Assert.Equal(2, EffectEngine.RunAt(twice, 7), 5);            // at the very end of its second cycle, for good

        Assert.Equal(0.25, EffectEngine.RunAt(effect with { Offset = 25 }, 0), 9);
    }

    [Fact]
    public void OnTheDeskARampThatRunsOnceStaysUpAndOneThatBouncesComesDownAgain()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par()));
        Effect ramp = new(1, "Ramp", Effect.IntensityKind, "rampup") { Lights = [1], Speed = 60, Spread = 0, Times = 1 };
        _desk.SetEffect(ramp);
        _desk.SetEffectControl(1, "go", 1);

        _time.Pass(0.5);
        Assert.Equal(128, _desk.GetOutput()[0]);
        _time.Pass(2);
        Assert.Equal(255, _desk.GetOutput()[0]);   // once up, and there it stays

        _desk.SetEffect(ramp with { Times = 0, Run = Effect.Bounce });
        _desk.SetEffectControl(1, "go", 0);
        _desk.SetEffectControl(1, "go", 1);
        _time.Pass(0.75);
        Assert.Equal(191, _desk.GetOutput()[0]);
        _time.Pass(0.5);
        Assert.Equal(191, _desk.GetOutput()[0]);   // 1.25 cycles: on its way down, as high as at 0.75
        _time.Pass(0.5);
        Assert.Equal(64, _desk.GetOutput()[0]);    // 1.75: nearly down again
    }

    [Fact]
    public void ThePreviewOfAnEffectThatBouncesShowsTheWayThereAndBack()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par()));
        Effect ramp = new(1, "Ramp", Effect.IntensityKind, "rampup") { Lights = [1], Spread = 0, Run = Effect.Bounce, Times = 1 };

        EffectPreview preview = _desk.PreviewEffect(ramp);
        Assert.Equal((2, 96), (preview.Cycles, preview.Frames));
        double[] levels = preview.Items[0].Levels;
        Assert.Equal(0.5, levels[24], 2);   // half up
        Assert.Equal(0.5, levels[72], 2);   // half down again: the preview loops, whatever its times
        Assert.Equal(1, _desk.PreviewEffect(ramp with { Run = Effect.Loop }).Cycles);
    }

    [Fact]
    public void TheRunsTimesAndStartsOfAnEffectAreChecked()
    {
        Assert.Throws<DeskException>(() => (Movement("circle") with { Run = "sideways" }).Checked());
        Assert.Throws<DeskException>(() => (Movement("circle") with { Times = 1000 }).Checked());
        Assert.Throws<DeskException>(() => (Movement("circle") with { Offset = 100 }).Checked());
        Assert.Throws<DeskException>(() => (Movement("lissajous") with { PanSwings = 10 }).Checked());
        Assert.Equal(Effect.Bounce, (Movement("circle") with { Run = " Bounce " }).Checked().Run);
        Assert.Equal(350, (Movement("circle") with { Rotation = -10 }).Checked().Rotation);
    }
}
