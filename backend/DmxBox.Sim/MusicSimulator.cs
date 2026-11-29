using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;

namespace DmxBox.Sim;

/// <summary>
/// A sound input that plays music (sim.cmd music), for sound to light without a microphone: a kick drum on
/// every beat, a hi-hat between the beats, at a tempo that + and - change while it runs, and S for silence.
/// The desk lists it among its sound inputs ("Music (simulator)"); its samples go through a named
/// pipe ("lumenet-music-MUSIC1"), as no sound device can be made without a driver, as they are heard: one
/// channel of 32-bit floats at 48 kHz, in pieces of 10 ms.
/// </summary>
internal sealed class MusicSimulator : ISimulator
{
    private const int Rate = SimulatedDevice.MusicRate;
    private const int Piece = Rate / 100;
    private const int SlowestBpm = 60, FastestBpm = 200, Step = 4;

    private readonly SimulatorClaim _claim;
    private readonly string _name;
    private readonly TextWriter _output;
    private readonly Lock _lock = new();
    private readonly List<string> _news = [];
    private readonly Random _random = new(7);
    private CancellationTokenSource? _stop;
    private Task? _serving;
    private int _bpm;
    private bool _silent;

    // Where the music is: the part of the beat played so far, and the time since the beat began.
    private double _phase;
    private double _hihat = double.PositiveInfinity;

    /// <summary>Prepares the input. Nothing runs until it is plugged in.</summary>
    /// <param name="folder">The registry of the simulators.</param>
    /// <param name="bpm">Its tempo at first, 60 to 200 beats per minute.</param>
    /// <param name="output">Where the lines go.</param>
    public MusicSimulator(string folder, int bpm, TextWriter output)
    {
        _bpm = Math.Clamp(bpm, SlowestBpm, FastestBpm);
        _output = output;
        (_name, _claim) = Claim(folder);
    }

    /// <inheritdoc />
    public string Title => $"{_name}: a kick drum at {_bpm} BPM";

    /// <inheritdoc />
    public string Finding => $"In the desk: a Sound to light of the console hears \"{_name}\" when its settings name it (as an input or an output), or as the PC's default on a desk that hears no other.";

    /// <inheritdoc />
    public IReadOnlyList<(char Key, string What)> Keys { get; } = [('+', "faster"), ('-', "slower"), ('S', "silence, and music again")];

    /// <inheritdoc />
    public bool PluggedIn => _stop is not null;

    /// <summary>Its tempo now, in beats per minute.</summary>
    public int Bpm
    {
        get
        {
            lock (_lock)
            {
                return _bpm;
            }
        }
    }

    /// <inheritdoc />
    public void PlugIn()
    {
        if (PluggedIn)
            return;

        _stop = new CancellationTokenSource();
        CancellationToken stop = _stop.Token;
        _serving = Task.Run(() => ServeAsync(stop));
        _claim.PluggedIn = true;
    }

    /// <inheritdoc />
    public void PullOut()
    {
        _claim.PluggedIn = false;
        if (_stop is null)
            return;

        _stop.Cancel();
        try
        {
            _serving?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // It ended with the pipe.
        }

        _stop.Dispose();
        _stop = null;
        _serving = null;
    }

    /// <inheritdoc />
    public void Press(char key)
    {
        lock (_lock)
        {
            switch (key)
            {
                case '+' or '=':
                    _bpm = Math.Min(FastestBpm, _bpm + Step);
                    _news.Add(string.Create(CultureInfo.InvariantCulture, $"Tempo {_bpm} BPM."));
                    break;
                case '-' or '_':
                    _bpm = Math.Max(SlowestBpm, _bpm - Step);
                    _news.Add(string.Create(CultureInfo.InvariantCulture, $"Tempo {_bpm} BPM."));
                    break;
                case 'S':
                    _silent = !_silent;
                    _news.Add(_silent ? "Silence." : string.Create(CultureInfo.InvariantCulture, $"Music again, {_bpm} BPM."));
                    break;
            }
        }
    }

    /// <inheritdoc />
    public void Tick()
    {
        string[] lines;
        lock (_lock)
        {
            lines = [.. _news];
            _news.Clear();
        }

        foreach (string line in lines)
            _output.WriteLine(line);
    }

    /// <summary>Pulls the input out for good, and gives its address back.</summary>
    public void Dispose()
    {
        PullOut();
        _claim.Dispose();
    }

    /// <summary>The next piece of music: 10 ms. Public for the tests, which hear it without a pipe.</summary>
    public float[] NextPiece()
    {
        float[] piece = new float[Piece];
        lock (_lock)
        {
            double beat = 60.0 / _bpm;
            for (int index = 0; index < Piece; index++)
            {
                double since = _phase * beat;
                double kick = since < 0.3 ? 0.5 * Math.Exp(-since / 0.08) * Math.Sin(2 * Math.PI * (55 - (since * 30)) * since) : 0;
                double hihat = _hihat < 0.05 ? 0.08 * Math.Exp(-_hihat / 0.015) * ((_random.NextDouble() * 2) - 1) : 0;
                double hiss = 0.004 * ((_random.NextDouble() * 2) - 1);
                piece[index] = _silent ? 0 : (float)(kick + hihat + hiss);

                _phase += 1.0 / (beat * Rate);
                _hihat += 1.0 / Rate;
                if (_phase >= 0.5 && _phase - (1.0 / (beat * Rate)) < 0.5)
                    _hihat = 0;   // the hi-hat between the beats
                if (_phase >= 1)
                    _phase -= 1;
            }
        }

        return piece;
    }

    // A free address MUSIC1, MUSIC2 ..., and a name no other simulator has: "Music (simulator)", then "Music 2 (simulator)".
    private static (string Name, SimulatorClaim Claim) Claim(string folder)
    {
        var taken = SimulatorRegistry.Read(folder, pulledOutToo: true).Select(device => device.Name).ToHashSet(StringComparer.Ordinal);
        string name = Enumerable.Range(1, 99)
            .Select(count => count == 1 ? "Music (simulator)" : string.Create(CultureInfo.InvariantCulture, $"Music {count} (simulator)"))
            .First(candidate => !taken.Contains(candidate));

        for (int number = 1; number < 100; number++)
        {
            string address = string.Create(CultureInfo.InvariantCulture, $"MUSIC{number}");
            try
            {
                return (name, SimulatorRegistry.Claim(folder, new SimulatedDevice(SimulatedDevice.Music, address, name, Environment.ProcessId)));
            }
            catch (AddressTakenException)
            {
                // Another simulator's: the next one.
            }
        }

        throw new InvalidOperationException("Every address from MUSIC1 to MUSIC99 has a simulator.");
    }

    // Takes one desk at a time, as a sound card does, and plays to it in time until it is pulled out.
    private async Task ServeAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(
                SimulatedDevice.MusicPipeName(_claim.Device.Address), PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            try
            {
                await pipe.WaitForConnectionAsync(stop);
                Say("The desk listens.");
                await PlayAsync(pipe, stop);
            }
            catch (OperationCanceledException)
            {
                return;   // pulled out: the pipe closes, and the desk hears that
            }
            catch (IOException)
            {
                Say("The desk stopped listening.");
            }
        }
    }

    // A piece every 10 ms, as a sound card gives them: the desk hears the music in time.
    private async Task PlayAsync(NamedPipeServerStream pipe, CancellationToken stop)
    {
        var clock = Stopwatch.StartNew();
        long pieces = 0;
        byte[] bytes = new byte[Piece * 4];
        while (!stop.IsCancellationRequested)
        {
            float[] piece = NextPiece();
            for (int index = 0; index < piece.Length; index++)
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 4, 4), piece[index]);
            await pipe.WriteAsync(bytes, stop);
            pieces++;

            TimeSpan due = TimeSpan.FromMilliseconds(pieces * 10);
            TimeSpan wait = due - clock.Elapsed;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, stop);
        }
    }

    private void Say(string news)
    {
        lock (_lock)
        {
            _news.Add(news);
        }
    }
}
