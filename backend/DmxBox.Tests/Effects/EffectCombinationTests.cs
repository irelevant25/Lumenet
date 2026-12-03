namespace DmxBox.Tests.Effects;

/// <summary>
/// Effects in combination, as a sweep over many of them found them: a layer runs as its preview shows it,
/// from its own start and there and back over its own cycles; Keep leaves the layers looking as they did;
/// the preview shows the colors as the lights give them, the end of a ramp where a round there and back
/// turns, and bars, rings and a checker of several colors until their colors come round.
/// </summary>
public sealed class EffectCombinationTests
{
    private readonly ManualTime _time = new();
    private readonly Desk _desk;

    public EffectCombinationTests()
    {
        _desk = new Desk(_time);
    }

    private int[] Output(int from, int count) => [.. _desk.GetOutput().Skip(from - 1).Take(count).Select(level => (int)level)];

    // An effect at one cycle a second, without a fade, on the lights given.
    private static Effect On(int number, string kind, string shape, params int[] lights) =>
        new(number, $"Effect {number}", kind, shape) { Lights = lights, Speed = 60, Spread = 0 };

    private static StagePlan TwoPars() => EffectRuleTests.Plan(EffectRuleTests.Par(), EffectRuleTests.Par(id: 6, address: 5, x: 3));

    private void Start(Effect effect)
    {
        _desk.SetEffect(effect);
        _desk.SetEffectControl(effect.Number, "go", 1);
    }

    private void Pass(double seconds)
    {
        _time.Pass(seconds);
        _desk.Tick();
    }

    // The frame of a preview the Effects view shows for the phase of the effect's playback.
    private static int FrameAt(EffectPreview preview, double phase)
    {
        double round = phase / preview.Cycles;
        return (int)Math.Floor((round - Math.Floor(round)) * preview.Frames) % preview.Frames;
    }

    [Fact]
    public void KeepStoresTheSizesAndSpreadsTheLayersPlayAtSoTheEffectLooksAsItDid()
    {
        _desk.SetStage(TwoPars());
        Start(On(1, Effect.IntensityKind, "sine", 1) with
        {
            Spread = 100,
            Layers = [On(1, Effect.IntensityKind, "sine", 6) with { Size = 50, Spread = 80 }],
        });
        _desk.SetEffectControl(1, "size", 50);
        _desk.SetEffectControl(1, "spread", 50);
        Assert.Equal(191, Output(5, 1)[0]);   // the layer a quarter deep: half its own, as the effect is at half its size

        Effect kept = _desk.KeepEffect(1);

        Assert.Equal(191, Output(5, 1)[0]);   // the same after Keep
        Assert.Equal((50, 50), (kept.Size, kept.Spread));
        Assert.Equal((25, 40), (kept.Layers[0].Size, kept.Layers[0].Spread));
        Assert.False(_desk.GetEffectPlayback(1).Changed);
    }

    [Fact]
    public void ALayerStartsWhereItsOwnStartSaysWhereverTheEffectItselfStarts()
    {
        _desk.SetStage(TwoPars());
        Start(On(1, Effect.IntensityKind, "rampup", 1) with
        {
            Offset = 50,
            Layers = [On(1, Effect.IntensityKind, "rampup", 6)],
        });

        Pass(0.25);
        Assert.Equal(191, Output(1, 1)[0]);   // the effect starts half way: three quarters up
        Assert.Equal(64, Output(5, 1)[0]);    // its layer from its own start: a quarter up, as its preview shows it
    }

    [Fact]
    public void ALayerOfAnEffectThatRunsThereAndBackGoesThereAndBackOverItsOwnCyclesAndNeverJumps()
    {
        _desk.SetStage(TwoPars());
        Start(On(1, Effect.IntensityKind, "rampup", 1) with
        {
            Run = Effect.Bounce,
            Layers = [On(1, Effect.IntensityKind, "rampup", 6) with { SpeedFactor = 0.25 }],
        });

        int last = Output(5, 1)[0], biggest = 0;
        var seen = new Dictionary<int, int>();
        for (int step = 1; step <= 900; step++)
        {
            Pass(0.01);
            int now = Output(5, 1)[0];
            biggest = Math.Max(biggest, Math.Abs(now - last));
            last = now;
            if (step % 100 == 0)
                seen[step / 100] = now;
        }

        Assert.True(biggest <= 2, $"the layer jumped by {biggest}");   // at a quarter of the speed a ramp moves under 1 a hundredth of a second
        Assert.Equal(128, seen[2]);   // up its ramp at a quarter of the speed: half way after 2 s
        Assert.Equal(255, seen[4]);   // at its top after a cycle of its own, 4 s
        Assert.Equal(128, seen[6]);   // and back down
        Assert.Equal(64, seen[7]);
    }

    [Fact]
    public void WhereARoundThereAndBackTurnsARampStandsAtItsEnd()
    {
        _desk.SetStage(TwoPars());
        Effect ramp = On(1, Effect.IntensityKind, "rampup", 1) with { Run = Effect.Bounce };

        EffectPreview preview = _desk.PreviewEffect(ramp);

        Assert.Equal(96, preview.Frames);
        Assert.Equal(1, preview.Items[0].Levels[48]);   // the turn: at the top, not for a moment at the bottom
        Assert.Equal(0.979, preview.Items[0].Levels[47], 3);
        Assert.Equal(0.979, preview.Items[0].Levels[49], 3);
    }

    [Fact]
    public void ThePreviewShowsTheColorsOfAFadeAndOfAPatternAsTheLightsGiveThem()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Wash(), EffectRuleTests.Bar()));
        Effect fade = On(1, Effect.ColorKind, "fade", 2) with { Colors = ["#ff0000", "#0000ff"] };
        Start(fade);
        Pass(0.25);

        EffectPreview preview = _desk.PreviewEffect(fade);

        Assert.Equal([255, 0, 255], Output(11, 3));                 // half way from red to blue the wash is a full magenta
        Assert.Equal("#ff00ff", preview.Items[0].Colors[12]);       // and so is the preview, not a dim one

        EffectPreview gradient = _desk.PreviewEffect(On(2, Effect.PixelKind, "gradient", 4) with { Colors = ["#ff0000", "#0000ff"] });
        Assert.All(gradient.Items.SelectMany(item => item.Colors), color => Assert.Contains("ff", color[1..].Chunk(2).Select(part => new string(part))));
    }

    [Fact]
    public void ThePreviewOfBarsRingsAndACheckerOfSeveralColorsRunsUntilTheirColorsComeRound()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Bar()));
        Effect bars = On(1, Effect.PixelKind, "bars", 4) with { Size = 50, Colors = ["#ff0000", "#00ff00", "#0000ff"] };

        Assert.Equal((2, 96), Cycles(bars));   // red and green bars in turn on blue: two cycles
        Assert.Equal((1, 48), Cycles(bars with { Colors = ["#ff0000", "#0000ff"] }));
        Assert.Equal((7, 189), Cycles(bars with { Colors = ["#ff0000", "#00ff00", "#0000ff", "#ffff00", "#00ffff", "#ff00ff", "#ff8000", "#000000"] }));
        Assert.Equal((6, 192), Cycles(bars with { Colors = ["#ff0000", "#00ff00", "#0000ff", "#ffffff"], Run = Effect.Bounce }));
        Assert.Equal((3, 144), Cycles(bars with { Shape = "ripple", Colors = ["#ff0000", "#00ff00", "#0000ff", "#ffffff"] }));
        Assert.Equal((3, 144), Cycles(bars with { Shape = "checker" }));
        Assert.Equal((1, 48), Cycles(bars with { Shape = "rainbow" }));

        // the bar shows what the preview shows, also in the second cycle
        EffectPreview preview = _desk.PreviewEffect(bars);
        Start(bars);
        foreach (double moment in new[] { 0.3, 1.3, 1.7 })
        {
            Pass(moment - _desk.GetEffectPlayback(1).Phase);
            int frame = FrameAt(preview, _desk.GetEffectPlayback(1).Phase);
            int[] cells = Output(41, 12);
            for (int cell = 0; cell < 4; cell++)
            {
                (double red, double green, double blue) = FixtureLooks.RgbOf(preview.Items[cell].Colors[frame]);
                Assert.Equal([(int)red, (int)green, (int)blue], cells[(cell * 3)..((cell * 3) + 3)]);
            }
        }

        (int Cycles, int Frames) Cycles(Effect effect)
        {
            EffectPreview shown = _desk.PreviewEffect(effect);
            return (shown.Cycles, shown.Frames);
        }
    }
}
