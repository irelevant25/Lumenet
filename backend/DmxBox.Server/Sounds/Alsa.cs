using System.Runtime.InteropServices;

namespace DmxBox.Server.Sounds;

/// <summary>
/// A sound device of ALSA, Linux's own sound system (libasound.so.2), opened to play or to hear: 32-bit floats,
/// interleaved, at the rate and channels asked for (ALSA's plug layer converts to what the card takes). Not
/// blocking: <see cref="Wait"/> waits for room or for sound, so that the thread that owns it can stop between.
/// One thread opens it, uses it and disposes of it.
/// </summary>
internal sealed class AlsaPcm : IDisposable
{
    private const int Playback = 0, Capture = 1, NonBlocking = 1;
    private const int FloatLittleEndian = 14, Interleaved = 3;
    private const int TryAgain = -11, Underrun = -32;
    private const string Library = "libasound.so.2";

    private IntPtr _pcm;

    private AlsaPcm(IntPtr pcm, int channels, int rate)
    {
        _pcm = pcm;
        Channels = channels;
        Rate = rate;
    }

    /// <summary>The channels of a frame.</summary>
    public int Channels { get; }

    /// <summary>Frames a second.</summary>
    public int Rate { get; }

    /// <summary>True when libasound.so.2 is on this system (Linux with ALSA).</summary>
    public static bool Available { get; } = OperatingSystem.IsLinux() && NativeLibrary.TryLoad(Library, out _);

    /// <summary>Opens a device to play on.</summary>
    /// <param name="device">ALSA's name of it: "default", "sysdefault:CARD=Headphones", "plughw:CARD=Device,DEV=1".</param>
    /// <param name="channels">Channels of a frame.</param>
    /// <param name="rate">Frames a second.</param>
    /// <param name="latency">How much sound ALSA holds ahead, in microseconds.</param>
    /// <exception cref="InvalidOperationException">It cannot be opened; the message says why.</exception>
    public static AlsaPcm OpenToPlay(string device, int channels, int rate, int latency) => Open(device, Playback, channels, rate, latency);

    /// <summary>Opens a device to hear.</summary>
    /// <param name="device">ALSA's name of it.</param>
    /// <param name="channels">Channels of a frame.</param>
    /// <param name="rate">Frames a second.</param>
    /// <param name="latency">How much sound ALSA holds, in microseconds.</param>
    /// <exception cref="InvalidOperationException">It cannot be opened; the message says why.</exception>
    public static AlsaPcm OpenToHear(string device, int channels, int rate, int latency) => Open(device, Capture, channels, rate, latency);

    /// <summary>Waits until frames can be written or read, or the time is up.</summary>
    /// <param name="milliseconds">How long at most.</param>
    /// <returns>True when it is ready.</returns>
    /// <exception cref="InvalidOperationException">The device failed (pulled out).</exception>
    public bool Wait(int milliseconds)
    {
        int ready = snd_pcm_wait(_pcm, milliseconds);
        if (ready >= 0)
            return ready > 0;
        Recover(ready, "waiting");
        return false;
    }

    /// <summary>Writes frames, as many as there is room for now.</summary>
    /// <param name="samples">Interleaved samples, whole frames.</param>
    /// <returns>The frames written; 0 when there was no room.</returns>
    /// <exception cref="InvalidOperationException">The device failed (pulled out).</exception>
    public int Write(ReadOnlySpan<float> samples)
    {
        nint written = snd_pcm_writei(_pcm, ref MemoryMarshal.GetReference(samples), (nuint)(samples.Length / Channels));
        if (written >= 0)
            return (int)written;
        if (written == TryAgain)
            return 0;
        Recover((int)written, "playing");
        return 0;
    }

    /// <summary>Reads frames, as many as there are now.</summary>
    /// <param name="samples">Where they go, interleaved, whole frames.</param>
    /// <returns>The frames read; 0 when there were none.</returns>
    /// <exception cref="InvalidOperationException">The device failed (pulled out).</exception>
    public int Read(Span<float> samples)
    {
        nint read = snd_pcm_readi(_pcm, ref MemoryMarshal.GetReference(samples), (nuint)(samples.Length / Channels));
        if (read >= 0)
            return (int)read;
        if (read == TryAgain)
            return 0;
        Recover((int)read, "hearing");
        return 0;
    }

    /// <summary>Stops at once and closes the device.</summary>
    public void Dispose()
    {
        if (_pcm == IntPtr.Zero)
            return;

        snd_pcm_drop(_pcm);
        snd_pcm_close(_pcm);
        _pcm = IntPtr.Zero;
    }

    private static AlsaPcm Open(string device, int stream, int channels, int rate, int latency)
    {
        if (!Available)
            throw new InvalidOperationException("This system has no ALSA (libasound.so.2).");

        int failed = snd_pcm_open(out IntPtr pcm, device, stream, NonBlocking);
        if (failed < 0)
            throw new InvalidOperationException($"The sound device \"{device}\" cannot be opened: {Said(failed)}.");

        failed = snd_pcm_set_params(pcm, FloatLittleEndian, Interleaved, (uint)channels, (uint)rate, 1, (uint)latency);
        if (failed < 0)
        {
            snd_pcm_close(pcm);
            throw new InvalidOperationException($"The sound device \"{device}\" does not take {channels} channels at {rate} Hz: {Said(failed)}.");
        }

        return new AlsaPcm(pcm, channels, rate);
    }

    // An underrun or overrun (the thread was late) is put right; anything else ends the device.
    private void Recover(int failed, string doing)
    {
        if (failed == Underrun && snd_pcm_recover(_pcm, failed, 1) >= 0)
            return;

        throw new InvalidOperationException($"The sound device stopped while {doing}: {Said(failed)}.");
    }

    private static string Said(int failed)
    {
        return Marshal.PtrToStringUTF8(snd_strerror(failed)) ?? $"error {failed}";
    }

    [DllImport(Library)]
    private static extern int snd_pcm_open(out IntPtr pcm, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, int stream, int mode);

    [DllImport(Library)]
    private static extern int snd_pcm_set_params(IntPtr pcm, int format, int access, uint channels, uint rate, int softResample, uint latency);

    [DllImport(Library)]
    private static extern int snd_pcm_wait(IntPtr pcm, int timeout);

    [DllImport(Library)]
    private static extern nint snd_pcm_writei(IntPtr pcm, ref float buffer, nuint frames);

    [DllImport(Library)]
    private static extern nint snd_pcm_readi(IntPtr pcm, ref float buffer, nuint frames);

    [DllImport(Library)]
    private static extern int snd_pcm_recover(IntPtr pcm, int error, int silent);

    [DllImport(Library)]
    private static extern int snd_pcm_drop(IntPtr pcm);

    [DllImport(Library)]
    private static extern int snd_pcm_close(IntPtr pcm);

    [DllImport(Library)]
    private static extern IntPtr snd_strerror(int error);
}
