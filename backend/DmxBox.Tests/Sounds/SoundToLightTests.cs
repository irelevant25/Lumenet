namespace DmxBox.Tests.Sounds;

/// <summary>
/// Sound to light: the sound inputs that the console's Sound to light controls name, heard with pretend
/// inputs whose sound the tests play (made-up music, see <see cref="BeatTrackerTests"/>): each input once,
/// closed when the console no longer names it, tried again when it is not there; the bars, beats and tempo
/// for the pages; the tempo on the rate while RATE is lit, from the first Sound to light whose tempo
/// counts; the lit buttons of the beat flashed on their beats, a quarter of a beat long, on the page that
/// presses the keys; an input switched off; and outputs, what the PC plays on them, heard the same way.
/// </summary>
public sealed class SoundToLightTests : IDisposable
{
    private const string Microphone = "Pretend microphone";
    private const string LineIn = "Line In (pretend)";
    private const string Speakers = "Speakers (pretend)";
    private const string Headset = "Headset (pretend)";

    private readonly ManualTime _time = new();
    private readonly Desk _desk;
    private readonly PretendSoundCapture _capture = new();
    private readonly PretendLightOut _out = new();
    private readonly SoundToLight _light;
    private TimeSpan _now;

    public SoundToLightTests()
    {
        _desk = new Desk(_time);
        _capture.Present.AddRange([LineIn, Microphone]);
        _capture.Default = Microphone;
        _capture.PresentOutputs.AddRange([Headset, Speakers]);
        _capture.DefaultOut = Speakers;
        _out.At = () => _capture.Seconds;
        _light = new SoundToLight(_capture, _desk, _out, now: () => _now);
    }

    public void Dispose()
    {
        _light.Dispose();
    }

    [Fact]
    public void AnInputAnEffectFollowsIsHeardWithoutAConsoleAndPlaysTheEffect()
    {
        _desk.SetStage(new StagePlan(16, 10, [new StageLight(1, "PAR", 1, "DRGB", null, 2, 2, 0)]));
        _desk.SetEffect(new Effect(1, "Loud", Effect.IntensityKind, "sine") { Lights = [1], Size = 0, Spread = 0, Follows = "level", Input = LineIn });
        _light.Look();
        Assert.Equal([LineIn], _light.View.Inputs.Select(input => input.Input));
        Assert.Equal(SoundToLight.Listening, _light.View.Inputs[0].State);

        _desk.SetEffectControl(1, "go", 1);
        Assert.Equal(0, _desk.GetOutput()[0]);   // nothing heard yet
        _capture.Play(LineIn, BeatTrackerTests.Music(120, seconds: 3, kick: 0.5));
        Assert.True(_desk.GetOutput()[0] > 50, $"the music lifts the PAR to {_desk.GetOutput()[0]}");

        // No effect follows it any more: it is not heard.
        _desk.DeleteEffect(1);
        _light.Look();
        Assert.Empty(_light.View.Inputs);
    }

    [Fact]
    public void TheInputsAreThoseTheConsoleNamesEachHeardOnce()
    {
        _light.Look();
        Assert.Empty(_light.View.Inputs);
        Assert.Empty(_capture.Started);

        Console(Music(1, 1, ""), Music(2, 4, LineIn), Music(3, 7, ""), Music(4, 10, "Gone"));
        SoundInputView[] inputs = _light.View.Inputs;
        Assert.Equal(["", LineIn, "Gone"], inputs.Select(input => input.Input));
        Assert.Equal([Microphone, LineIn, ""], inputs.Select(input => input.Name));
        Assert.Equal([SoundToLight.Listening, SoundToLight.Listening, SoundToLight.Missing], inputs.Select(input => input.State));
        Assert.Equal("\"Gone\" is not on this PC now.", inputs[2].Problem);
        Assert.All(inputs, input => Assert.True(input.On));
        Assert.Equal([Microphone, LineIn], _capture.Started.Select(source => source.Key));

        // No more on the console, it is not heard any more.
        Console(Music(2, 4, LineIn));
        Assert.Equal([LineIn], _light.View.Inputs.Select(input => input.Input));
        Assert.False(_capture.IsOpen(new SoundSource(false, Microphone)));
        Assert.True(_capture.IsOpen(new SoundSource(false, LineIn)));

        Assert.Equal(
            [
                new SoundInputChoice(LineIn, false, Output: false),
                new SoundInputChoice(Microphone, true, Output: false),
                new SoundInputChoice(Headset, false, Output: true),
                new SoundInputChoice(Speakers, true, Output: true),
            ],
            _light.Choices());
    }

    [Fact]
    public void AnOutputIsHeardAsThePcPlaysItAndIsNotTheInputOfItsName()
    {
        // The default output, a named one, and an input and an output of the same name: four to hear.
        _capture.Present.Add(Headset);
        Console(Music(1, 1, "output:"), Music(2, 4, "output:" + Headset), Music(3, 7, Headset), Music(4, 10, "output:Gone"));
        SoundInputView[] heard = _light.View.Inputs;
        Assert.Equal(["output:", "output:" + Headset, Headset, "output:Gone"], heard.Select(input => input.Input));
        Assert.Equal([Speakers, Headset, Headset, ""], heard.Select(input => input.Name));
        Assert.Equal([SoundToLight.Listening, SoundToLight.Listening, SoundToLight.Listening, SoundToLight.Missing], heard.Select(input => input.State));
        Assert.Equal("\"Gone\" is not on this PC now.", heard[3].Problem);
        Assert.Empty(heard[3].Bands);   // not heard: no bands
        Assert.Equal(
            [new SoundSource(true, Speakers), new SoundSource(true, Headset), new SoundSource(false, Headset)],
            _capture.Started);

        // What the speakers play gives beats and a tempo to its own Sound to light only.
        _capture.Play(new SoundSource(true, Speakers), BeatTrackerTests.Music(120, seconds: 6, kick: 0.5));
        Assert.Equal(120, _light.View.Inputs[0].Bpm);
        Assert.All(_light.View.Inputs.Skip(1), input => Assert.Equal(0, input.Beats));

        // Switched off by its key, the output alone is off.
        _light.SetOn("output:" + Headset, false);
        Assert.Equal([true, false, true, true], _light.View.Inputs.Select(input => input.On));
    }

    [Fact]
    public void APcWithoutAnOutputSaysSo()
    {
        _capture.PresentOutputs.Clear();
        _capture.DefaultOut = null;
        Console(Music(1, 1, "output:"));
        SoundInputView missing = Assert.Single(_light.View.Inputs);
        Assert.Equal((SoundToLight.Missing, "This PC has no sound output now."), (missing.State, missing.Problem));
        Assert.Empty(_capture.Started);
    }

    [Fact]
    public void MusicGivesItsBarsItsBeatsAndItsTempo()
    {
        Console(Music(1, 1, ""));
        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 10, kick: 0.5));

        SoundInputView view = Assert.Single(_light.View.Inputs);
        Assert.InRange(view.Beats, 15, 19);   // a kick every half second, after the first half second
        Assert.Equal(120, view.Bpm);

        // The pages heard of every beat, and saw the bars move, the 32 of the spectrum too.
        Assert.Equal(view.Beats, _out.Views.Select(told => told.Inputs[0].Beats).Distinct().Count(beats => beats > 0));
        Assert.Contains(_out.Views, told => told.Inputs[0] is { Level: > 0, Bass: > 0 });
        Assert.Equal(BeatTracker.SpectrumBands, view.Bands.Length);
        Assert.Contains(_out.Views, told => told.Inputs[0].Bands.Take(8).Any(band => band > 0.5));   // the kick in the lows
    }

    [Fact]
    public void TheTempoSetsTheRateOnlyWhileRateIsLit()
    {
        Console(Music(1, 1, ""));
        _desk.SetRate(false, 100);
        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 6, kick: 0.5));
        Assert.Equal((false, 100.0), _desk.Rate);
        Assert.Empty(_out.Rates);

        // Lit later, RATE takes the tempo on the next 4th beat.
        _desk.SetRate(true, 100);
        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 3, kick: 0.5));
        Assert.Equal((true, 120.0), _desk.Rate);
        Assert.Equal([120.0], _out.Rates);
    }

    [Fact]
    public void TheFirstSoundToLightWhoseTempoCountsSetsTheRate()
    {
        Console(Music(1, 1, "", tempo: false), Music(2, 4, LineIn));
        _desk.SetRate(true, 90);
        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 6, kick: 0.5));
        Assert.Equal(90.0, _desk.Rate.Bpm);   // the microphone's tempo does not count
        _capture.Play(LineIn, BeatTrackerTests.Music(100, seconds: 7, kick: 0.5));
        Assert.Equal(100.0, _desk.Rate.Bpm);

        // Its tempo counting, the first one of the console leads; switched off, the next one does.
        Console(Music(1, 1, ""), Music(2, 4, LineIn));
        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 3, kick: 0.5));
        Assert.Equal(120.0, _desk.Rate.Bpm);
        _capture.Play(LineIn, BeatTrackerTests.Music(100, seconds: 3, kick: 0.5));
        Assert.Equal(120.0, _desk.Rate.Bpm);
        _light.SetOn("", false);
        _capture.Play(LineIn, BeatTrackerTests.Music(100, seconds: 3, kick: 0.5));
        Assert.Equal(100.0, _desk.Rate.Bpm);
    }

    [Fact]
    public void LitButtonsOfTheBeatFlashOnTheirBeatsForAQuarterOfABeat()
    {
        Console(Music(1, 1, ""), BeatButton(10, 1), BeatButton(11, 2, every: 2), BeatButton(12, 3, every: 4), BeatButton(13, 4));
        foreach (int lit in new[] { 10, 11, 12 })
            Assert.True(_desk.SetConsoleBeat(lit, true));

        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 10, kick: 0.5));
        _capture.Play(Microphone, new float[BeatTrackerTests.Rate / 2]);   // half a second of silence: the last flash ends

        long beats = Assert.Single(_light.View.Inputs).Beats;
        Assert.Equal(beats, Downs(10));
        Assert.Equal(beats / 2, Downs(11));
        Assert.Equal(beats / 4, Downs(12));
        Assert.Equal(0, Downs(13));   // not lit

        // Each flash ends before the next one, an eighth of a second later at 120 BPM, on the page that flashed it.
        foreach (int control in new[] { 10, 11, 12 })
        {
            (int Control, bool Down, double At)[] flashes = [.. _out.Flashes.Where(flash => flash.Control == control)];
            Assert.All(flashes.Chunk(2), pair =>
            {
                Assert.Equal([true, false], pair.Select(flash => flash.Down));
                Assert.InRange(pair[1].At - pair[0].At, 0.09, 0.17);
            });
        }

        Assert.All(_out.Ups, up => Assert.Equal(PretendLightOut.ThePage, up.Page));
    }

    [Fact]
    public void AButtonOfTheBeatFollowsItsOwnSoundToLight()
    {
        Console(Music(1, 1, ""), Music(2, 4, LineIn), BeatButton(10, 1, music: 2));
        Assert.True(_desk.SetConsoleBeat(10, true));

        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 5, kick: 0.5));
        Assert.Equal(0, Downs(10));
        _capture.Play(LineIn, BeatTrackerTests.Music(120, seconds: 5, kick: 0.5));
        Assert.InRange(Downs(10), 7, 10);
    }

    [Fact]
    public void WithoutAPageOnThePcNothingFlashesButTheTempoStillCounts()
    {
        _out.Page = null;
        Console(Music(1, 1, ""), BeatButton(10, 1));
        Assert.True(_desk.SetConsoleBeat(10, true));
        _desk.SetRate(true, 100);

        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 6, kick: 0.5));
        Assert.Empty(_out.Flashes);
        Assert.Empty(_out.Ups);
        Assert.Equal(120.0, _desk.Rate.Bpm);
    }

    [Fact]
    public void OffAnInputPlaysNothingButItsBarsStillMove()
    {
        Console(Music(1, 1, ""), Music(2, 4, LineIn), BeatButton(10, 1));
        Assert.True(_desk.SetConsoleBeat(10, true));
        _desk.SetRate(true, 100);

        // Switched off just after a beat: its flash ends at once.
        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 6.08, kick: 0.5));
        _light.SetOn("", false);
        Assert.Equal(Downs(10), Ups(10));
        int flashes = _out.Flashes.Count;
        double rate = _desk.Rate.Bpm;

        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 4, kick: 0.5));
        Assert.Equal(flashes, _out.Flashes.Count);
        SoundInputView off = _light.View.Inputs[0];
        Assert.False(off.On);
        Assert.InRange(off.Beats, 17, 22);
        Assert.Equal(rate, _desk.Rate.Bpm);

        // On again, it plays again; the key switches every input.
        _light.SetOn("", true);
        _capture.Play(Microphone, BeatTrackerTests.Music(120, seconds: 2, kick: 0.5));
        Assert.True(_out.Flashes.Count > flashes);
        _light.SetAllOn(false);
        Assert.All(_light.View.Inputs, input => Assert.False(input.On));
        _light.SetAllOn(true);
        Assert.All(_light.View.Inputs, input => Assert.True(input.On));
    }

    [Fact]
    public void AnInputThatStopsIsTriedAgainTwoSecondsLater()
    {
        Console(Music(1, 1, ""));
        _capture.Stop(Microphone, "The microphone was pulled out.");
        SoundInputView stopped = Assert.Single(_light.View.Inputs);
        Assert.Equal((SoundToLight.Failed, "The microphone was pulled out."), (stopped.State, stopped.Problem));

        _now += TimeSpan.FromSeconds(1);
        _light.Look();
        Assert.Single(_capture.Started);

        // Gone from the PC meanwhile, it is missing; back, it is heard again.
        _capture.Present.Remove(Microphone);
        _capture.Default = null;
        _now += TimeSpan.FromSeconds(1.5);
        _light.Look();
        Assert.Equal(
            (SoundToLight.Missing, "This PC has no sound input now: plug in a microphone or a sound card with a line in."),
            (_light.View.Inputs[0].State, _light.View.Inputs[0].Problem));

        _capture.Present.Add(Microphone);
        _capture.Default = Microphone;
        _now += TimeSpan.FromSeconds(2);
        _light.Look();
        Assert.Equal(SoundToLight.Listening, _light.View.Inputs[0].State);
        Assert.Equal([Microphone, Microphone], _capture.Started.Select(source => source.Key));
    }

    [Fact]
    public void AnInputThatCannotBeHeardSaysWhy()
    {
        _capture.Refusing = "Another program has the microphone.";
        Console(Music(1, 1, ""));
        SoundInputView failed = Assert.Single(_light.View.Inputs);
        Assert.Equal((SoundToLight.Failed, "Another program has the microphone.", Microphone), (failed.State, failed.Problem, failed.Name));
    }

    private static ConsoleControl Music(int id, int x, string input, bool tempo = true) =>
        new(id, ConsoleControl.MusicKind, x, 1, 3, 2) { Input = input, Tempo = tempo };

    private static ConsoleControl BeatButton(int id, int x, int every = 1, int music = 0) =>
        new(id, ConsoleControl.ButtonKind, x, 4, 1, 1)
        {
            Mode = ConsoleControl.Beat,
            Every = every,
            Music = music,
            Targets = [new ConsoleTarget(ConsoleTarget.MemoryKind, id)],
        };

    // The console with these controls on one page, and Sound to light looking at it.
    private void Console(params ConsoleControl[] controls)
    {
        _desk.SetConsole(new ConsolePlan([new ConsolePage("Music", controls)]));
        _light.Look();
    }

    private int Downs(int control) => _out.Flashes.Count(flash => flash.Control == control && flash.Down);

    private int Ups(int control) => _out.Flashes.Count(flash => flash.Control == control && !flash.Down);

    // Sound inputs and outputs whose sound the tests play, in pieces of 10 ms as a sound card gives them.
    private sealed class PretendSoundCapture : ISoundCapture
    {
        private readonly Dictionary<SoundSource, (Action<float[]> Heard, Action<string> Stopped)> _open = [];
        private long _played;

        public List<string> Present { get; } = [];

        public string? Default { get; set; }

        public List<string> PresentOutputs { get; } = [];

        public string? DefaultOut { get; set; }

        public List<SoundSource> Started { get; } = [];

        /// <summary>Why an input cannot be heard now; null while it can.</summary>
        public string? Refusing { get; set; }

        /// <summary>The seconds of sound played so far, on all inputs.</summary>
        public double Seconds => (double)_played / BeatTrackerTests.Rate;

        public string[] Inputs() => [.. Present];

        public string? DefaultInput() => Default;

        public string[] Outputs() => [.. PresentOutputs];

        public string? DefaultOutput() => DefaultOut;

        public IDisposable Start(SoundSource source, Action<ReadOnlySpan<float>, int> heard, Action<string> stopped)
        {
            if (Refusing is not null)
                throw new InvalidOperationException(Refusing);
            if (!(source.Output ? PresentOutputs : Present).Contains(source.Name))
                throw new InvalidOperationException($"There is no sound input or output \"{source.Name}\" now.");

            _open[source] = (samples => heard(samples, BeatTrackerTests.Rate), stopped);
            Started.Add(source);
            return new Session(this, source);
        }

        public bool IsOpen(SoundSource source) => _open.ContainsKey(source);

        public void Play(string input, float[] samples) => Play(new SoundSource(false, input), samples);

        public void Play(SoundSource source, float[] samples)
        {
            for (int at = 0; at < samples.Length; at += 480)
            {
                float[] piece = samples[at..Math.Min(at + 480, samples.Length)];
                _played += piece.Length;
                if (_open.TryGetValue(source, out var open))
                    open.Heard(piece);
            }
        }

        public void Stop(string input, string reason)
        {
            if (_open.Remove(new SoundSource(false, input), out var open))
                open.Stopped(reason);
        }

        private sealed class Session(PretendSoundCapture capture, SoundSource source) : IDisposable
        {
            public void Dispose() => capture._open.Remove(source);
        }
    }

    // What sound to light tells, written down; the page that presses the keys is "page 1" unless there is none.
    private sealed class PretendLightOut : ISoundToLightOut
    {
        public const string ThePage = "page 1";

        public List<SoundToLightView> Views { get; } = [];

        public List<double> Rates { get; } = [];

        public List<(int Control, bool Down, double At)> Flashes { get; } = [];

        public List<(string Page, int Control)> Ups { get; } = [];

        public string? Page { get; set; } = ThePage;

        public Func<double> At { get; set; } = () => 0;

        public void Changed(SoundToLightView view) => Views.Add(view);

        public void RateChanged(double bpm) => Rates.Add(bpm);

        public string? FlashDown(int control)
        {
            if (Page is null)
                return null;
            Flashes.Add((control, true, At()));
            return Page;
        }

        public void FlashUp(string page, int control)
        {
            Flashes.Add((control, false, At()));
            Ups.Add((page, control));
        }
    }
}
