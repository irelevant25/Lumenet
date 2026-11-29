using NAudio.Wave;

namespace DmxBox.Tests.Sounds;

/// <summary>
/// The MP3 reader of Linux (NLayer), tried everywhere on an example's sound: its format and length, its
/// sound, and a place to start from, as the desk plays files with it.
/// </summary>
public sealed class Mp3ReaderTests
{
    private static readonly string Applause = Path.Combine(AppContext.BaseDirectory, "examples", "8 Playing sounds sounds", "applause.mp3");

    [Fact]
    public void AnMp3GivesItsFloatsItsLengthAndItsSound()
    {
        using var reader = new Mp3Reader(Applause);
        Assert.Equal(WaveFormatEncoding.IeeeFloat, reader.WaveFormat.Encoding);
        Assert.Equal((44100, 1), (reader.WaveFormat.SampleRate, reader.WaveFormat.Channels));
        Assert.InRange(reader.TotalTime.TotalSeconds, 6.0, 6.1);

        float[] samples = new float[44100];
        ISampleProvider floats = reader.ToSampleProvider();
        reader.Position = reader.Length / 2;   // the middle of the applause
        Assert.Equal(samples.Length, floats.Read(samples.AsSpan()));
        Assert.Contains(samples, sample => Math.Abs(sample) > 0.05f);
        Assert.InRange(reader.CurrentTime.TotalSeconds, 4.0, 4.1);
    }

    [Fact]
    public void ThePlaceIsOnAWholeSampleInsideTheFile()
    {
        using var reader = new Mp3Reader(Applause);
        reader.Position = 4003;   // inside a sample of 4 bytes
        Assert.Equal(4000, reader.Position);
        reader.Position = reader.Length + 100;
        Assert.Equal(reader.Length, reader.Position);
        Assert.Equal(0, reader.Read(new byte[64], 0, 64));
    }

    [Fact]
    public void OnLinuxAnMp3OpensWithIt()
    {
        using WaveStream opened = SoundFiles.Open(Applause);
        Assert.IsType(OperatingSystem.IsWindows() ? typeof(MediaFoundationReader) : typeof(Mp3Reader), opened);
    }
}
