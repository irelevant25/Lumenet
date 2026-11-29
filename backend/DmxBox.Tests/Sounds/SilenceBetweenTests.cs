namespace DmxBox.Tests.Sounds;

/// <summary>
/// The sound of an output, silence included: Windows gives what an output plays only while something plays
/// on it, and the time between is filled with silence, so that the bars of a Sound to light fall and its
/// flashes end. The time is set by hand.
/// </summary>
public sealed class SilenceBetweenTests
{
    private const int Rate = 48000;

    private readonly List<(int Samples, int Rate, bool Silent)> _heard = [];
    private readonly SilenceBetween _between;

    public SilenceBetweenTests()
    {
        _between = new SilenceBetween((samples, rate) => _heard.Add((samples.Length, rate, !samples.ContainsAnyExcept(0f))));
    }

    [Fact]
    public void SoundGoesOnAsItIsAndTheTimeWithoutAnyIsSilence()
    {
        _between.Fill(At(1000));
        Assert.Empty(_heard);   // before the first sound its rate is not known

        _between.Heard(Sound(480), Rate, At(10));
        _between.Fill(At(40));   // 30 ms without sound: it may still come
        Assert.Equal([(480, Rate, false)], _heard);

        _between.Fill(At(70));   // 60 ms: silence for all of it
        _between.Fill(At(90));
        _between.Fill(At(130));
        Assert.Equal([(480, Rate, false), (2880, Rate, true), (2880, Rate, true)], _heard);

        // Sound again, and then a long pause: a second of silence at most at once.
        _between.Heard(Sound(480), Rate, At(135));
        _between.Fill(At(150));
        _between.Fill(At(60_000));
        Assert.Equal([(480, Rate, false), (Rate, Rate, true)], _heard[^2..]);
    }

    private static TimeSpan At(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private static float[] Sound(int samples) => [.. Enumerable.Repeat(0.5f, samples)];
}
