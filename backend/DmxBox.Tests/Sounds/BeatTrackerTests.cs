namespace DmxBox.Tests.Sounds;

/// <summary>
/// What the desk hears in music: made-up music played into the tracker, a kick drum on every beat over a
/// little noise, at tempos and volumes the tests choose; made-up records, a band pressed together as
/// mastering does (<see cref="MadeUpSong"/>); and sounds that have no beat.
/// </summary>
public sealed class BeatTrackerTests
{
    internal const int Rate = 48000;

    [Theory]
    [InlineData(120)]
    [InlineData(128)]
    [InlineData(95)]
    public void KickOnEveryBeatGivesTheBeatsAndTheTempo(int bpm)
    {
        var tracker = new BeatTracker(Rate);
        var beats = new List<double>();
        tracker.Beat = _ => beats.Add(tracker.Seconds);

        Play(tracker, Music(bpm, seconds: 12, kick: 0.5));

        // One beat for each kick but the first ones, which the tracker needs to hear its level; none else.
        int kicks = (int)Math.Ceiling((12 - 0.5) * bpm / 60);
        Assert.InRange(beats.Count, kicks - 3, kicks);
        double beat = 60.0 / bpm;
        double[] apart = [.. beats.Zip(beats.Skip(1), (a, b) => b - a)];
        Assert.All(apart[2..], interval => Assert.InRange(interval, beat - 0.03, beat + 0.03));
        Assert.Equal(bpm, tracker.Bpm);
    }

    [Fact]
    public void QuietMusicHasItsBeatsTooAndShowsItsLevel()
    {
        var tracker = new BeatTracker(Rate);
        double loudest = 0;
        tracker.Beat = _ => loudest = Math.Max(loudest, tracker.Level);
        Play(tracker, Music(120, seconds: 8, kick: 0.01));   // -40 dBFS: a microphone far from the speakers

        Assert.InRange(tracker.Beats, 12, 15);
        Assert.Equal(120, tracker.Bpm);
        Assert.InRange(loudest, 0.15, 0.5);   // about -45 dBFS where the kicks are
    }

    [Theory]
    [InlineData(100, 2)]    // the lowest bands one bin each (23 Hz at 48 kHz): 100 Hz in the third
    [InlineData(1000, 17)]  // above, a 32nd of the octaves from 40 Hz to 16 kHz each
    [InlineData(8000, 28)]
    public void TheSpectrumShowsWhereTheSoundIs(double hz, int band)
    {
        var tracker = new BeatTracker(Rate);
        Play(tracker, Tone(hz, seconds: 2, level: 0.5f));

        double[] spectrum = tracker.Spectrum;
        Assert.Equal(BeatTracker.SpectrumBands, spectrum.Length);
        Assert.InRange(Array.IndexOf(spectrum, spectrum.Max()), band - 1, band + 1);
        Assert.Equal(1, spectrum.Max());
        Assert.True(spectrum[0] < 0.3 || band < 4, $"Lows far from {hz} Hz: {spectrum[0]}");
        Assert.True(spectrum[^1] < 0.3 || band > 27, $"Highs far from {hz} Hz: {spectrum[^1]}");
    }

    [Fact]
    public void SilenceAndASteadyToneHaveNoBeats()
    {
        var silence = new BeatTracker(Rate);
        Play(silence, new float[Rate * 5]);
        Assert.Equal(0, silence.Beats);
        Assert.Equal(0, silence.Level);
        Assert.Null(silence.Bpm);

        var tone = new BeatTracker(Rate);
        Play(tone, Tone(110, seconds: 5, level: 0.5f));
        Assert.Equal(0, tone.Beats);
        Assert.True(tone.Bass > 0.5, $"a tone of 110 Hz is in the lows: {tone.Bass}");
        Assert.True(tone.Treble < 0.3, $"and not in the highs: {tone.Treble}");
    }

    [Fact]
    public void TempoChangesWhenTheMusicDoesAndOnlyThen()
    {
        var tracker = new BeatTracker(Rate);
        var tempos = new List<int>();
        tracker.TempoChanged = tempos.Add;

        Play(tracker, Music(100, seconds: 10, kick: 0.5));
        Play(tracker, Music(140, seconds: 10, kick: 0.5));

        Assert.Equal([100, 140], tempos);   // no wandering between: once each, when the beats agree
    }

    [Fact]
    public void AfterAChangeTheTempoSettlesOnTheMusicsOwn()
    {
        var tracker = new BeatTracker(Rate);
        Play(tracker, Music(136, seconds: 8, kick: 0.5));
        Play(tracker, Music(120, seconds: 10, kick: 0.5));

        Assert.Equal(120, tracker.Bpm);   // not one off, where the change was heard on its way
    }
    [Theory]
    [InlineData(158, "Rock")]
    [InlineData(160, "Rock")]
    [InlineData(128, "Floor")]
    [InlineData(100, "Rock")]
    [InlineData(90, "HalfTime")]
    public void ARecordGivesItsTempoSoonAndItsBeatsOnItsBeat(int bpm, string groove)
    {
        // The kick only a few dB over the bass: the tracker of before heard no beat in these.
        var tracker = new BeatTracker(MadeUpSong.Rate);
        var beats = new List<double>();
        var tempos = new List<(double At, int Bpm)>();
        tracker.Beat = _ => { if (tracker.OnTheTempo) beats.Add(tracker.Seconds); };
        tracker.TempoChanged = tempo => tempos.Add((tracker.Seconds, tempo));

        Play(tracker, MadeUpSong.Song(bpm, seconds: 20, Enum.Parse<MadeUpSong.Groove>(groove)));

        (double at, int found) = Assert.Single(tempos);   // found once, and kept
        Assert.Equal(bpm, found);
        Assert.InRange(at, 4, 6);

        // A beat on every beat of the song once the tempo is there, each given when its sound has been
        // heard: up to 30 ms after it, never between two.
        double beat = 60.0 / bpm;
        Assert.InRange(beats.Count, (int)((20 - 6) / beat), (int)(20 / beat));
        Assert.All(beats, given =>
        {
            double since = (given - 0.3) / beat;
            Assert.InRange((since - Math.Round(since)) * beat, -0.005, 0.03);
        });
    }

    [Fact]
    public void ABeatComesWhereTheDrumsLeaveOneOut()
    {
        var tracker = new BeatTracker(Rate);
        var beats = new List<double>();
        tracker.Beat = _ => beats.Add(tracker.Seconds);
        Play(tracker, Music(120, seconds: 12, kick: 0.5, leaveOut: 4));   // no kick on every 4th beat

        Assert.Equal(120, tracker.Bpm);
        Assert.InRange(beats.Count(given => given > 6), 11, 12);   // a beat every half second, there too
    }

    [Fact]
    public void HissHasNoTempo()
    {
        var random = new Random(3);
        var tracker = new BeatTracker(Rate);
        Play(tracker, [.. Enumerable.Range(0, Rate * 15).Select(_ => (float)(0.03 * ((random.NextDouble() * 2) - 1)))]);

        Assert.Null(tracker.Bpm);
        Assert.False(tracker.OnTheTempo);
    }

    [Fact]
    public void FastMusicIsTakenAtHalfItsTempo()
    {
        var tracker = new BeatTracker(Rate);
        Play(tracker, Music(174, seconds: 10, kick: 0.5));   // drum and bass

        Assert.Equal(87, tracker.Bpm);   // one step of the rate every second beat
    }

    // Plays samples in pieces of 480 (10 ms), as a sound card gives them.
    private static void Play(BeatTracker tracker, float[] samples)
    {
        for (int at = 0; at < samples.Length; at += 480)
            tracker.Feed(samples.AsSpan(at, Math.Min(480, samples.Length - at)));
    }

    // A kick drum (55 Hz falling to 45, fading in 80 ms) on every beat from 0.5 s on, over a little noise
    // and a steady hi-hat hiss, as most dance music has; with leaveOut, none on every so many beats.
    internal static float[] Music(int bpm, double seconds, double kick, int leaveOut = 0)
    {
        var random = new Random(bpm);
        float[] samples = new float[(int)(Rate * seconds)];
        double beat = 60.0 / bpm;
        for (int index = 0; index < samples.Length; index++)
        {
            double time = (double)index / Rate;
            double sinceBeat = time < 0.5 ? double.PositiveInfinity : (time - 0.5) % beat;
            bool left = leaveOut > 0 && time >= 0.5 && (int)((time - 0.5) / beat) % leaveOut == leaveOut - 1;
            double drum = sinceBeat < 0.3 && !left
                ? kick * Math.Exp(-sinceBeat / 0.08) * Math.Sin(2 * Math.PI * (55 - (sinceBeat * 30)) * sinceBeat)
                : 0;
            double noise = kick * 0.04 * ((random.NextDouble() * 2) - 1);
            samples[index] = (float)(drum + noise);
        }

        return samples;
    }

    private static float[] Tone(double hz, double seconds, float level)
    {
        float[] samples = new float[(int)(Rate * seconds)];
        for (int index = 0; index < samples.Length; index++)
            samples[index] = level * (float)Math.Sin(2 * Math.PI * hz * index / Rate);
        return samples;
    }
}
