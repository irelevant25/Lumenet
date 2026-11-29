using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using DmxBox.Server.Boxes;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace DmxBox.Server.Sounds;

/// <summary>
/// The sound inputs of the PC that music can come in on (a microphone, a line in, a USB sound card), its
/// sound outputs whose sound can be heard as the PC plays it, and a way to hear one. Behind an interface so
/// that the tests and the simulators can put sound of their own in its place. Nothing is kept: the sound
/// goes to the one that hears it, and is gone.
/// </summary>
internal interface ISoundCapture
{
    /// <summary>The inputs there are now, by the names people know: "Microphone (Realtek(R) Audio)".</summary>
    string[] Inputs();

    /// <summary>The default recording device of the PC, as <see cref="Inputs"/> names it; null when there is none.</summary>
    string? DefaultInput();

    /// <summary>The outputs there are now, by the names people know: "Speakers (Realtek(R) Audio)".</summary>
    string[] Outputs();

    /// <summary>The default output of the PC, as <see cref="Outputs"/> names it; null when there is none.</summary>
    string? DefaultOutput();

    /// <summary>
    /// Starts hearing an input, or what the PC plays on an output. Its sound comes to <paramref name="heard"/>
    /// on a thread of its own, as one channel (the mean of its channels), -1 to 1, with its sample rate. When
    /// it stops by itself (pulled out), <paramref name="stopped"/> says why. Disposing the result stops it.
    /// </summary>
    /// <param name="source">The input or the output, by the name <see cref="Inputs"/> or <see cref="Outputs"/> gives it.</param>
    /// <param name="heard">Takes the sound as it comes.</param>
    /// <param name="stopped">Called once if it stops by itself.</param>
    /// <exception cref="InvalidOperationException">It is not there, or cannot be heard; the message says why.</exception>
    IDisposable Start(SoundSource source, Action<ReadOnlySpan<float>, int> heard, Action<string> stopped);
}

/// <summary>
/// The sound inputs and outputs of Windows (WASAPI, shared): those Windows lists as active, an output
/// heard as it plays (loopback). None elsewhere.
/// </summary>
internal sealed class WasapiSoundCapture : ISoundCapture
{
    // The subtype of 32-bit floats in a WAVE_FORMAT_EXTENSIBLE (KSDATAFORMAT_SUBTYPE_IEEE_FLOAT).
    private static readonly Guid IeeeFloat = new("00000003-0000-0010-8000-00aa00389b71");

    // How often an output that gives nothing is looked at, to fill its time with silence.
    private static readonly TimeSpan FillEvery = TimeSpan.FromMilliseconds(20);

    /// <summary>Turns the bytes of a sound into one channel of floats.</summary>
    /// <param name="bytes">The bytes as the input gave them.</param>
    internal delegate float[] MonoReader(ReadOnlySpan<byte> bytes);

    /// <inheritdoc />
    public string[] Inputs() => OperatingSystem.IsWindows() ? WindowsNames(DataFlow.Capture) : [];

    /// <inheritdoc />
    public string? DefaultInput() => OperatingSystem.IsWindows() ? WindowsDefault(DataFlow.Capture, Role.Console) : null;

    /// <inheritdoc />
    public string[] Outputs() => OperatingSystem.IsWindows() ? WindowsNames(DataFlow.Render) : [];

    /// <inheritdoc />
    /// <remarks>The default output for music, where the desk's own sounds go unless Settings name another.</remarks>
    public string? DefaultOutput() => OperatingSystem.IsWindows() ? WindowsDefault(DataFlow.Render, Role.Multimedia) : null;

    /// <inheritdoc />
    public IDisposable Start(SoundSource source, Action<ReadOnlySpan<float>, int> heard, Action<string> stopped)
    {
        return OperatingSystem.IsWindows()
            ? WindowsStart(source, heard, stopped)
            : throw new InvalidOperationException("Sound inputs and outputs are heard on Windows only.");
    }

    /// <summary>
    /// How the bytes of a format become one channel of floats: 32-bit floats, or 16, 24 or 32-bit whole
    /// numbers, the channels taken together; null for any other format.
    /// </summary>
    /// <param name="format">The format of the input.</param>
    internal static MonoReader? MonoOf(WaveFormat format)
    {
        int channels = Math.Max(1, format.Channels);
        bool floats = format.Encoding == WaveFormatEncoding.IeeeFloat
            || (format.Encoding == WaveFormatEncoding.Extensible && format is WaveFormatExtensible { SubFormat: var sub } && sub == IeeeFloat);
        int size = format.BitsPerSample / 8;
        int kind = (floats, format.BitsPerSample) switch
        {
            (true, 32) => 0,
            (false, 16) => 1,
            (false, 24) => 2,
            (false, 32) => 3,
            _ => -1,
        };
        if (kind < 0)
            return null;

        int frame = size * channels;
        return bytes =>
        {
            float[] samples = new float[bytes.Length / frame];
            for (int index = 0; index < samples.Length; index++)
            {
                float sum = 0;
                for (int channel = 0; channel < channels; channel++)
                {
                    ReadOnlySpan<byte> one = bytes.Slice((index * frame) + (channel * size), size);
                    sum += kind switch
                    {
                        0 => BinaryPrimitives.ReadSingleLittleEndian(one),
                        1 => BinaryPrimitives.ReadInt16LittleEndian(one) / 32768f,
                        2 => ((one[2] << 24) | (one[1] << 16) | (one[0] << 8)) / 2147483648f,
                        _ => BinaryPrimitives.ReadInt32LittleEndian(one) / 2147483648f,
                    };
                }

                samples[index] = sum / channels;
            }

            return samples;
        };
    }

    [SupportedOSPlatform("windows")]
    private static string[] WindowsNames(DataFlow flow)
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            return [.. enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active)
                .Select(device => device.FriendlyName)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    [SupportedOSPlatform("windows")]
    private static string? WindowsDefault(DataFlow flow, Role role)
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            if (!enumerator.HasDefaultAudioEndpoint(flow, role))
                return null;

            using MMDevice device = enumerator.GetDefaultAudioEndpoint(flow, role);
            return device.FriendlyName;
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    private static IDisposable WindowsStart(SoundSource source, Action<ReadOnlySpan<float>, int> heard, Action<string> stopped)
    {
        string what = source.Output ? "sound output" : "sound input";
        WasapiRecorder recorder;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            MMDevice device = enumerator.EnumerateAudioEndPoints(source.Output ? DataFlow.Render : DataFlow.Capture, DeviceState.Active)
                .FirstOrDefault(found => found.FriendlyName == source.Name)
                ?? throw new InvalidOperationException($"There is no {what} \"{source.Name}\" now.");
            WasapiRecorderBuilder builder = new WasapiRecorderBuilder().WithDevice(device).WithSharedMode();
            recorder = (source.Output ? builder.WithLoopbackCapture() : builder).Build();
        }
        catch (COMException e)
        {
            throw new InvalidOperationException($"The {what} \"{source.Name}\" cannot be heard: {e.Message}", e);
        }

        // An output gives sound only while something plays on it: the time between is silence.
        var clock = Stopwatch.StartNew();
        SilenceBetween? between = source.Output ? new SilenceBetween(heard) : null;

        // The format is known once the recorder is built; the first sound reads it if it was not.
        MonoReader? mono = null;
        int rate = 0;
        recorder.DataAvailable += (buffer, flags, _, _) =>
        {
            if (mono is null)
            {
                WaveFormat format = recorder.WaveFormat;
                mono = MonoOf(format);
                rate = format.SampleRate;
                if (mono is null)
                {
                    stopped($"The {what} \"{source.Name}\" gives its sound as {format}, which the desk cannot read.");
                    return;
                }
            }

            float[] samples = mono(buffer);
            if ((flags & AudioClientBufferFlags.Silent) != 0)
                Array.Clear(samples);
            if (between is null)
                heard(samples, rate);
            else
                between.Heard(samples, rate, clock.Elapsed);
        };
        recorder.RecordingStopped += (_, e) =>
        {
            if (e.Exception is not null)
                stopped(e.Exception.Message);
        };

        try
        {
            recorder.StartRecording();
        }
        catch (Exception e) when (e is COMException or InvalidOperationException)
        {
            recorder.Dispose();
            throw new InvalidOperationException($"The {what} \"{source.Name}\" cannot be heard: {e.Message}", e);
        }

        Timer? filling = between is null ? null : new Timer(_ => between.Fill(clock.Elapsed), null, FillEvery, FillEvery);
        return new Session(recorder, filling);
    }

    [SupportedOSPlatform("windows")]
    private sealed class Session(WasapiRecorder recorder, Timer? filling) : IDisposable
    {
        public void Dispose()
        {
            filling?.Dispose();
            try
            {
                recorder.StopRecording();
            }
            catch (Exception e) when (e is COMException or InvalidOperationException)
            {
                // Pulled out already.
            }

            recorder.Dispose();
        }
    }
}

/// <summary>
/// The sound of an output, silence included. Windows gives what an output plays only while something plays
/// on it; when nothing came for longer than <see cref="Gap"/>, this gives silence for the time that passed
/// (a second at most at once), so that the bars of a Sound to light fall and its flashes end, as on an input
/// that hears silence. Before the first sound it gives nothing: its rate is not known yet.
/// </summary>
/// <remarks>Thread-safe: the sound and the silence come on threads of their own, and go on one at a time.</remarks>
internal sealed class SilenceBetween
{
    /// <summary>How long an output may give nothing before its time is filled with silence.</summary>
    public static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(50);

    private static readonly TimeSpan MostAtOnce = TimeSpan.FromSeconds(1);

    private readonly Lock _lock = new();
    private readonly Action<ReadOnlySpan<float>, int> _heard;
    private int _rate;
    private TimeSpan? _until;

    /// <summary>Silence between the sounds that go to <paramref name="heard"/>.</summary>
    /// <param name="heard">Takes the sound and the silence, with the sample rate.</param>
    public SilenceBetween(Action<ReadOnlySpan<float>, int> heard)
    {
        _heard = heard;
    }

    /// <summary>Sound came: it goes on as it is.</summary>
    /// <param name="samples">The sound.</param>
    /// <param name="rate">Its sample rate.</param>
    /// <param name="now">The time it came.</param>
    public void Heard(ReadOnlySpan<float> samples, int rate, TimeSpan now)
    {
        lock (_lock)
        {
            _rate = rate;
            _until = now;
            _heard(samples, rate);
        }
    }

    /// <summary>Looks at the time: after more than <see cref="Gap"/> without sound, silence for all of it.</summary>
    /// <param name="now">The time now.</param>
    public void Fill(TimeSpan now)
    {
        lock (_lock)
        {
            if (_until is not { } until || _rate <= 0 || now - until <= Gap)
                return;

            TimeSpan passed = now - until < MostAtOnce ? now - until : MostAtOnce;
            _until = now;
            _heard(new float[(int)(passed.TotalSeconds * _rate)], _rate);
        }
    }
}

/// <summary>
/// The sound that simulators play (sim.cmd music): a sound input under the simulator's name, and an output
/// of the same name as if the PC played it there, its samples in its named pipe (see
/// <see cref="SimulatedDevice.MusicPipeName"/>). One desk hears it at a time, one way.
/// </summary>
internal sealed class SimulatedSoundCapture : ISoundCapture
{
    private static readonly TimeSpan ConnectWithin = TimeSpan.FromSeconds(1);

    private readonly Simulators _simulators;

    /// <summary>Finds the simulators in the desk's registry.</summary>
    /// <param name="simulators">The registry of the simulators.</param>
    public SimulatedSoundCapture(Simulators simulators)
    {
        _simulators = simulators;
    }

    /// <inheritdoc />
    public string[] Inputs() => [.. Devices().Select(device => device.Name)];

    /// <inheritdoc />
    /// <remarks>The first simulated input: a desk that hears only these (a test desk) takes it as the PC's.</remarks>
    public string? DefaultInput() => Inputs().FirstOrDefault();

    /// <inheritdoc />
    /// <remarks>The simulated music again: what a test desk hears of an output.</remarks>
    public string[] Outputs() => Inputs();

    /// <inheritdoc />
    public string? DefaultOutput() => DefaultInput();

    /// <inheritdoc />
    public IDisposable Start(SoundSource source, Action<ReadOnlySpan<float>, int> heard, Action<string> stopped)
    {
        SimulatedDevice device = Devices().FirstOrDefault(found => found.Name == source.Name)
            ?? throw new InvalidOperationException($"There is no simulated sound {(source.Output ? "output" : "input")} \"{source.Name}\" now.");

        var pipe = new NamedPipeClientStream(".", SimulatedDevice.MusicPipeName(device.Address), PipeDirection.In, PipeOptions.Asynchronous);
        try
        {
            pipe.Connect(ConnectWithin);
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
        {
            pipe.Dispose();
            throw new InvalidOperationException($"\"{source.Name}\" cannot be heard: {e.Message} Another desk may have it.", e);
        }

        var stop = new CancellationTokenSource();
        _ = Task.Run(() => ListenAsync(pipe, heard, stopped, stop.Token));
        return new Session(pipe, stop);
    }

    private IEnumerable<SimulatedDevice> Devices()
    {
        return _simulators.Devices.Where(device => device.Kind == SimulatedDevice.Music);
    }

    // Its samples as they come, 4 bytes each, until it closes.
    private static async Task ListenAsync(NamedPipeClientStream pipe, Action<ReadOnlySpan<float>, int> heard, Action<string> stopped, CancellationToken stop)
    {
        byte[] buffer = new byte[4800 * 4];
        int kept = 0;
        try
        {
            int count;
            while ((count = await pipe.ReadAsync(buffer.AsMemory(kept), stop)) > 0)
            {
                kept += count;
                int whole = kept / 4;
                float[] samples = new float[whole];
                for (int index = 0; index < whole; index++)
                    samples[index] = BinaryPrimitives.ReadSingleLittleEndian(buffer.AsSpan(index * 4, 4));
                heard(samples, SimulatedDevice.MusicRate);
                kept -= whole * 4;
                if (kept > 0)
                    Array.Copy(buffer, whole * 4, buffer, 0, kept);
            }

            stopped("The simulated sound input was pulled out.");
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException or InvalidOperationException)
        {
            if (!stop.IsCancellationRequested)
                stopped("The simulated sound input was pulled out.");
        }
    }

    private sealed class Session(NamedPipeClientStream pipe, CancellationTokenSource stop) : IDisposable
    {
        public void Dispose()
        {
            stop.Cancel();
            pipe.Dispose();
            stop.Dispose();
        }
    }
}

/// <summary>The sound inputs and outputs of several kinds as one list each: those of the PC and the simulated ones.</summary>
internal sealed class CombinedSoundCapture(params ISoundCapture[] parts) : ISoundCapture
{
    /// <inheritdoc />
    public string[] Inputs() => [.. parts.SelectMany(part => part.Inputs()).Distinct(StringComparer.Ordinal)];

    /// <inheritdoc />
    /// <remarks>The default of the first part that has one: the PC's own before a simulated one.</remarks>
    public string? DefaultInput() => parts.Select(part => part.DefaultInput()).FirstOrDefault(name => name is not null);

    /// <inheritdoc />
    public string[] Outputs() => [.. parts.SelectMany(part => part.Outputs()).Distinct(StringComparer.Ordinal)];

    /// <inheritdoc />
    /// <remarks>The default of the first part that has one: the PC's own before a simulated one.</remarks>
    public string? DefaultOutput() => parts.Select(part => part.DefaultOutput()).FirstOrDefault(name => name is not null);

    /// <inheritdoc />
    public IDisposable Start(SoundSource source, Action<ReadOnlySpan<float>, int> heard, Action<string> stopped)
    {
        foreach (ISoundCapture part in parts)
        {
            if ((source.Output ? part.Outputs() : part.Inputs()).Contains(source.Name, StringComparer.Ordinal))
                return part.Start(source, heard, stopped);
        }

        throw new InvalidOperationException($"There is no sound {(source.Output ? "output" : "input")} \"{source.Name}\" now.");
    }
}
