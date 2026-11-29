using NAudio.Wave;

namespace DmxBox.Server.Sounds;

/// <summary>
/// The devices of ALSA that play (see <see cref="AlsaDevices"/>): the sound of the desk on Linux, a Raspberry Pi
/// among them. The default device is ALSA's "default" (a sound server's, when the system has one). Every
/// device plays 2 channels at 48 kHz; ALSA's plug layer makes of it what the card takes.
/// </summary>
internal sealed class AlsaSoundDevices : ISoundDevices
{
    /// <summary>The id of ALSA's default device.</summary>
    public const string DefaultDevice = "default";

    // How much sound ALSA holds ahead, as the 60 ms of Windows' devices.
    private const int Latency = 60_000;

    private const int Rate = 48000;

    /// <inheritdoc />
    public SoundDevice[] Devices() =>
        [.. AlsaDevices.List().Where(device => device.Plays).Select(device => new SoundDevice(device.Id, device.Name, 2))];

    /// <inheritdoc />
    public bool Has(string id) => id.Length == 0 || id == DefaultDevice ? Devices().Length > 0 : Devices().Any(device => device.Id == id);

    /// <inheritdoc />
    public string DefaultId() => Devices().Length > 0 ? DefaultDevice : "";

    /// <inheritdoc />
    public (ISoundOutput Output, string Name, string Id)? Open(string id, SoundMixer mixer)
    {
        if (!Has(id))
            return null;

        string device = id.Length == 0 ? DefaultDevice : id;
        AlsaPcm pcm = AlsaPcm.OpenToPlay(device, 2, Rate, Latency);
        if (mixer.WaveFormat.SampleRate != Rate || mixer.WaveFormat.Channels != 2)
            mixer.Reshape(Rate, 2);
        return (new AlsaSoundOutput(pcm, mixer), NameOf(device), device);
    }

    /// <inheritdoc />
    public (ISoundOutput Output, string Name, string Id)? OpenListen(string id, ListenTap tap)
    {
        if (!Has(id))
            return null;

        string device = id.Length == 0 ? DefaultDevice : id;
        AlsaPcm pcm = AlsaPcm.OpenToPlay(device, 2, tap.Rate, Latency);
        return (new AlsaSoundOutput(pcm, new ListenSource(tap, tap.Rate, 2)), NameOf(device), device);
    }

    private string NameOf(string device) =>
        device == DefaultDevice ? "The default device" : Devices().FirstOrDefault(each => each.Id == device)?.Name ?? device;
}

/// <summary>
/// A device of ALSA playing what a source gives, on a thread of its own: 10 ms at a time, whenever ALSA has room.
/// </summary>
internal sealed class AlsaSoundOutput : ISoundOutput
{
    private readonly AlsaPcm _pcm;
    private readonly ISampleProvider _source;
    private readonly Thread _thread;
    private volatile bool _stop;
    private volatile bool _failed;

    /// <summary>Starts playing.</summary>
    /// <param name="pcm">The device, opened to play; it is this one's to close.</param>
    /// <param name="source">What it plays, in the device's rate and channels.</param>
    public AlsaSoundOutput(AlsaPcm pcm, ISampleProvider source)
    {
        _pcm = pcm;
        _source = source;
        _thread = new Thread(Play) { IsBackground = true, Name = "ALSA out", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    /// <inheritdoc />
    public bool Failed => _failed;

    /// <inheritdoc />
    public void Dispose()
    {
        _stop = true;
        _thread.Join(TimeSpan.FromSeconds(1));
    }

    private void Play()
    {
        float[] buffer = new float[_pcm.Rate / 100 * _pcm.Channels];
        try
        {
            while (!_stop)
            {
                int filled = _source.Read(buffer.AsSpan());
                if (filled < buffer.Length)
                    Array.Clear(buffer, filled, buffer.Length - filled);

                int done = 0;
                while (!_stop && done < buffer.Length)
                {
                    if (!_pcm.Wait(100))
                        continue;
                    done += _pcm.Write(buffer.AsSpan(done)) * _pcm.Channels;
                }
            }
        }
        catch (InvalidOperationException)
        {
            _failed = true;   // pulled out: the engine opens it again when it is back
        }
        finally
        {
            _pcm.Dispose();
        }
    }
}

/// <summary>
/// What the desk plays, in one channel, for sound to light on Linux, which has no way of its own to hear an
/// output: the mixer writes it (<see cref="SoundMixer.Hear"/>), one reader takes it as it comes.
/// </summary>
/// <remarks>One thread writes (the mixer's), one reads; a lock between them, held for a copy.</remarks>
internal sealed class OwnSound
{
    private readonly Lock _lock = new();
    private readonly Queue<(float[] Samples, int Rate)> _waiting = new();

    /// <summary>On the mixer's thread: what went out, one channel, at the mixer's rate.</summary>
    public void Write(ReadOnlySpan<float> samples, int rate)
    {
        lock (_lock)
        {
            if (_waiting.Count < 200)   // two seconds of 10 ms: a reader that stopped does not fill the memory
                _waiting.Enqueue((samples.ToArray(), rate));
        }
    }

    /// <summary>What went out since the last time, in the order it went.</summary>
    public (float[] Samples, int Rate)[] Take()
    {
        lock (_lock)
        {
            var taken = _waiting.ToArray();
            _waiting.Clear();
            return taken;
        }
    }
}

/// <summary>
/// The sound inputs of Linux for sound to light, ALSA's devices that hear (heard in one channel at 48 kHz), and
/// as its one output what the desk itself plays (<see cref="OwnSound"/>): on Linux nothing hears what other
/// programs play.
/// </summary>
internal sealed class AlsaSoundCapture : ISoundCapture
{
    /// <summary>The output of Linux: what Lumenet plays, on whatever device.</summary>
    public const string WhatLumenetPlays = "What Lumenet plays";

    private const int Rate = 48000;
    private const int Latency = 100_000;

    private readonly Action<OwnSound?> _hear;

    /// <summary>Sound to light's way to the sound of the PC.</summary>
    /// <param name="hear">Sets where the mixer writes what goes out (null: nowhere): <see cref="SoundEngine.HearOwnSound"/>.</param>
    public AlsaSoundCapture(Action<OwnSound?> hear)
    {
        _hear = hear;
    }

    /// <inheritdoc />
    public string[] Inputs() => [.. AlsaDevices.List().Where(device => device.Hears).Select(device => device.Name)];

    /// <inheritdoc />
    /// <remarks>The first that hears: a Raspberry Pi has none of its own, so it is the one plugged in.</remarks>
    public string? DefaultInput() => Inputs().FirstOrDefault();

    /// <inheritdoc />
    public string[] Outputs() => [WhatLumenetPlays];

    /// <inheritdoc />
    public string? DefaultOutput() => WhatLumenetPlays;

    /// <inheritdoc />
    public IDisposable Start(SoundSource source, Action<ReadOnlySpan<float>, int> heard, Action<string> stopped)
    {
        if (source.Output)
        {
            if (source.Name != WhatLumenetPlays)
                throw new InvalidOperationException($"There is no sound output \"{source.Name}\" now.");
            return new OwnSoundSession(_hear, heard);
        }

        AlsaDevice device = AlsaDevices.List().FirstOrDefault(each => each.Hears && each.Name == source.Name)
            ?? throw new InvalidOperationException($"There is no sound input \"{source.Name}\" now.");
        return new InputSession(AlsaPcm.OpenToHear(device.Id, 1, Rate, Latency), heard, stopped);
    }

    // An input of ALSA, heard on a thread of its own, 10 ms at a time.
    private sealed class InputSession : IDisposable
    {
        private readonly AlsaPcm _pcm;
        private readonly Action<ReadOnlySpan<float>, int> _heard;
        private readonly Action<string> _stopped;
        private readonly Thread _thread;
        private volatile bool _stop;

        public InputSession(AlsaPcm pcm, Action<ReadOnlySpan<float>, int> heard, Action<string> stopped)
        {
            _pcm = pcm;
            _heard = heard;
            _stopped = stopped;
            _thread = new Thread(Hear) { IsBackground = true, Name = "ALSA in" };
            _thread.Start();
        }

        public void Dispose()
        {
            _stop = true;
            _thread.Join(TimeSpan.FromSeconds(1));
        }

        private void Hear()
        {
            float[] buffer = new float[_pcm.Rate / 100];
            try
            {
                while (!_stop)
                {
                    if (!_pcm.Wait(100))
                        continue;
                    int read = _pcm.Read(buffer);
                    if (read > 0)
                        _heard(buffer.AsSpan(0, read), _pcm.Rate);
                }
            }
            catch (InvalidOperationException e)
            {
                if (!_stop)
                    _stopped(e.Message);
            }
            finally
            {
                _pcm.Dispose();
            }
        }
    }

    // What the desk plays, taken from the mixer every 10 ms on a thread of its own: one at a time, in order.
    private sealed class OwnSoundSession : IDisposable
    {
        private readonly Action<OwnSound?> _hear;
        private readonly Action<ReadOnlySpan<float>, int> _heard;
        private readonly OwnSound _own = new();
        private readonly Thread _thread;
        private volatile bool _stop;

        public OwnSoundSession(Action<OwnSound?> hear, Action<ReadOnlySpan<float>, int> heard)
        {
            _hear = hear;
            _heard = heard;
            _hear(_own);
            _thread = new Thread(Pass) { IsBackground = true, Name = "What Lumenet plays" };
            _thread.Start();
        }

        public void Dispose()
        {
            _hear(null);
            _stop = true;
            _thread.Join(TimeSpan.FromSeconds(1));
        }

        private void Pass()
        {
            while (!_stop)
            {
                foreach ((float[] samples, int rate) in _own.Take())
                    _heard(samples, rate);
                Thread.Sleep(10);
            }
        }
    }
}
