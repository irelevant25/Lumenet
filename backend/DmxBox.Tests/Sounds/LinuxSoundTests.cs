using NAudio.Wave;

namespace DmxBox.Tests.Sounds;

/// <summary>
/// The sound of Linux: the devices ALSA has, read from a pretend /proc/asound of a Raspberry Pi 4 with a USB sound
/// card; what the desk plays heard by sound to light (its own output, as Linux has no other); and, on Linux with
/// ALSA only, a tone played through ALSA's file device and silence heard from its null device.
/// </summary>
public sealed class LinuxSoundTests : IDisposable
{
    private readonly string _proc = Path.Combine(Path.GetTempPath(), $"lumenet-asound-{Guid.NewGuid():N}");

    public LinuxSoundTests()
    {
        Directory.CreateDirectory(_proc);
        File.WriteAllText(Path.Combine(_proc, "cards"), string.Join('\n',
            " 0 [vc4hdmi0       ]: vc4-hdmi - vc4-hdmi-0",
            "                      vc4-hdmi-0",
            " 1 [vc4hdmi1       ]: vc4-hdmi - vc4-hdmi-1",
            "                      vc4-hdmi-1",
            " 2 [Headphones     ]: bcm2835_headpho - bcm2835 Headphones",
            "                      bcm2835 Headphones",
            " 3 [Device         ]: USB-Audio - USB Audio Device",
            "                      GeneralPlus USB Audio Device at usb-xhci-hcd.0-1.3, full speed",
            ""));
        File.WriteAllText(Path.Combine(_proc, "pcm"), string.Join('\n',
            "00-00: MAI PCM i2s-hifi-0 : MAI PCM i2s-hifi-0 : playback 1",
            "01-00: MAI PCM i2s-hifi-0 : MAI PCM i2s-hifi-0 : playback 1",
            "02-00: bcm2835 Headphones : bcm2835 Headphones : playback 8",
            "03-00: USB Audio : USB Audio : playback 1 : capture 1",
            "03-01: USB Audio #1 : USB Audio #1 : playback 1",
            ""));
    }

    public void Dispose()
    {
        Directory.Delete(_proc, recursive: true);
    }

    [Fact]
    public void TheDevicesOfAPiAreItsCardsByTheirNames()
    {
        AlsaDevice[] devices = AlsaDevices.List(_proc);
        Assert.Equal(
            [
                new AlsaDevice("sysdefault:CARD=vc4hdmi0", "vc4-hdmi-0", Plays: true, Hears: false),
                new AlsaDevice("sysdefault:CARD=vc4hdmi1", "vc4-hdmi-1", Plays: true, Hears: false),
                new AlsaDevice("sysdefault:CARD=Headphones", "bcm2835 Headphones", Plays: true, Hears: false),
                new AlsaDevice("sysdefault:CARD=Device", "USB Audio Device: USB Audio", Plays: true, Hears: true),
                new AlsaDevice("plughw:CARD=Device,DEV=1", "USB Audio Device: USB Audio #1", Plays: true, Hears: false),
            ],
            devices);

        Assert.Empty(AlsaDevices.List(Path.Combine(_proc, "nothing")));   // not Linux: none
    }

    [Fact]
    public async Task WhatTheDeskPlaysComesToSoundToLightInItsOrder()
    {
        OwnSound? where = null;
        var capture = new AlsaSoundCapture(own => where = own);
        Assert.Equal(["What Lumenet plays"], capture.Outputs());
        Assert.Equal("What Lumenet plays", capture.DefaultOutput());

        var heard = new List<float>();
        int rate = 0;
        using (capture.Start(new SoundSource(true, "What Lumenet plays"), (samples, at) => { lock (heard) heard.AddRange(samples.ToArray()); rate = at; }, _ => { }))
        {
            Assert.NotNull(where);
            for (int piece = 0; piece < 5; piece++)
                where.Write([piece, piece + 0.5f], 48000);
            await Wait.UntilAsync(() => { lock (heard) return heard.Count == 10; }, "The sound did not come.");
        }

        Assert.Null(where);   // stopped: the mixer writes nowhere
        Assert.Equal([0, 0.5f, 1, 1.5f, 2, 2.5f, 3, 3.5f, 4, 4.5f], heard);
        Assert.Equal(48000, rate);
        Assert.Throws<InvalidOperationException>(() => capture.Start(new SoundSource(true, "Speakers"), (_, _) => { }, _ => { }));
    }

    [Fact]
    public void TheMixerGivesWhatGoesOutInOneChannel()
    {
        var mixer = new SoundMixer(48000, 2);
        var own = new OwnSound();
        mixer.Hear(own);
        float[] buffer = new float[960];
        mixer.Read(buffer.AsSpan());
        (float[] samples, int rate) = Assert.Single(own.Take());
        Assert.Equal((480, 48000), (samples.Length, rate));
        Assert.All(samples, sample => Assert.Equal(0, sample));   // nothing plays: silence

        mixer.Hear(null);
        mixer.Read(buffer.AsSpan());
        Assert.Empty(own.Take());
    }

    [Fact]
    public async Task OnLinuxATonePlaysThroughAlsaAndSilenceIsHeard()
    {
        if (!AlsaPcm.Available)
            return;   // Windows, or Linux without ALSA

        // ALSA's "file" device keeps what it gets in a file: the tone comes back as it was played.
        string file = Path.Combine(_proc, "played.raw");
        var tone = new ToneSource(48000);
        using (var output = new AlsaSoundOutput(AlsaPcm.OpenToPlay($"file:'{file}',raw", 2, 48000, 60_000), tone))
        {
            await Wait.UntilAsync(() => File.Exists(file) && new FileInfo(file).Length >= 48000 * 2 * 4 / 10, "Nothing was played.");
            Assert.False(output.Failed);
        }

        byte[] bytes = File.ReadAllBytes(file);
        float[] played = new float[bytes.Length / 4];
        Buffer.BlockCopy(bytes, 0, played, 0, played.Length * 4);
        for (int frame = 0; frame < 4800; frame++)
            Assert.Equal(ToneSource.At(frame), played[frame * 2], 5);

        // Its "null" device hears silence.
        using AlsaPcm silence = AlsaPcm.OpenToHear("null", 1, 48000, 100_000);
        float[] heard = new float[480];
        int read = 0;
        for (int round = 0; round < 50 && read == 0; round++)
        {
            if (silence.Wait(100))
                read = silence.Read(heard);
        }

        Assert.True(read > 0, "The null device gave nothing.");
        Assert.All(heard.Take(read), sample => Assert.Equal(0, sample));
        Assert.Throws<InvalidOperationException>(() => AlsaPcm.OpenToPlay("no such device", 2, 48000, 60_000));
    }

    // A tone of 440 Hz, the same on both channels.
    private sealed class ToneSource(int rate) : ISampleProvider
    {
        private long _frame;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(rate, 2);

        public static float At(long frame) => (float)(0.25 * Math.Sin(2 * Math.PI * 440 * frame / 48000));

        public int Read(Span<float> buffer)
        {
            for (int at = 0; at + 1 < buffer.Length; at += 2, _frame++)
                buffer[at] = buffer[at + 1] = At(_frame);
            return buffer.Length;
        }
    }
}
