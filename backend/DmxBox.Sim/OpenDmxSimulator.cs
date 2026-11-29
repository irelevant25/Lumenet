using System.Globalization;
using System.IO.Pipes;

namespace DmxBox.Sim;

/// <summary>
/// A simulated Open DMX USB, the interface without a processor: a serial port "SIM2" (or another free
/// number) that the desk lists while the simulator runs, played through a named pipe
/// ("lumenet-sim-SIM2"), as no serial port can be made without a driver. The desk makes the whole DMX
/// line, and the pipe carries it as messages (see <see cref="OpenDmx"/>): the simulator checks each frame
/// as a light would (a break before it, the start code, 512 levels), counts the frames a second and
/// writes the levels when they change. A line that stops for a second is said, as lights would go dark
/// or hold.
/// </summary>
internal sealed class OpenDmxSimulator : ISimulator
{
    private static readonly TimeSpan LineEvery = TimeSpan.FromMilliseconds(200);

    // A light takes the line as gone after a second without a frame.
    private static readonly TimeSpan LineLost = TimeSpan.FromSeconds(1);

    private readonly SimulatorClaim _claim;
    private readonly int _show;
    private readonly TextWriter _output;
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private readonly Lock _lock = new();
    private readonly List<string> _news = [];
    private readonly Queue<TimeSpan> _frameTimes = new();
    private CancellationTokenSource? _stop;
    private Task? _serving;
    private byte[]? _frame;
    private byte[]? _shown;
    private TimeSpan? _shownAt;
    private TimeSpan? _lastFrameAt;
    private long _frames;
    private bool _lost;

    // The line as the desk last left it: in a break, after one (the mark), or sending bytes.
    private bool _inBreak;
    private bool _breakSeen;

    /// <summary>Prepares the interface. Nothing runs until it is plugged in.</summary>
    /// <param name="folder">The registry of the simulators.</param>
    /// <param name="port">Its port, "SIM2"; null for the first free one.</param>
    /// <param name="show">How many slots it writes when they change.</param>
    /// <param name="output">Where the lines go.</param>
    public OpenDmxSimulator(string folder, string? port, int show, TextWriter output)
    {
        _show = Math.Clamp(show, 1, 512);
        _output = output;
        (Port, _claim) = ClaimPort(folder, port);
    }

    /// <summary>Its serial port, as the desk lists it: "SIM2".</summary>
    public string Port { get; }

    /// <summary>The levels of the last good frame, slot 1 first; null before the first.</summary>
    public byte[]? Frame
    {
        get
        {
            lock (_lock)
            {
                return _frame;
            }
        }
    }

    /// <summary>How many good frames came.</summary>
    public long Frames
    {
        get
        {
            lock (_lock)
            {
                return _frames;
            }
        }
    }

    /// <inheritdoc />
    public string Title => $"Open DMX USB at {Port}";

    /// <inheritdoc />
    public string Finding => $"In the desk: Settings, Outputs: add an Open DMX USB at {Port}.";

    /// <inheritdoc />
    public IReadOnlyList<(char Key, string What)> Keys { get; } = [];

    /// <inheritdoc />
    public bool PluggedIn => _stop is not null;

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
    }

    /// <inheritdoc />
    public void Tick()
    {
        TimeSpan now = _clock.Elapsed;
        var lines = new List<string>();
        lock (_lock)
        {
            lines.AddRange(_news);
            _news.Clear();
            if (_lastFrameAt is { } last && !_lost && now - last >= LineLost)
            {
                _lost = true;
                lines.Add("No frame for a second: the lights take the line as gone.");
            }

            bool soon = _shownAt is { } shownAt && now - shownAt < LineEvery;
            bool same = _shown is not null && _frame is not null && _frame.AsSpan(0, _show).SequenceEqual(_shown.AsSpan(0, _show));
            if (_frame is not null && !_lost && !soon && !same)
            {
                _shown = _frame;
                _shownAt = now;
                lines.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"DMX, frame {_frames}, {_frameTimes.Count} a second, 1-{_show}:{Shown.Levels(_frame, _show)}"));
            }
        }

        foreach (string line in lines)
            _output.WriteLine(line);
    }

    /// <summary>Pulls the interface out for good, and gives its port back.</summary>
    public void Dispose()
    {
        PullOut();
        _claim.Dispose();
    }

    /// <summary>
    /// What the interface does with one message of the pipe. Public for the tests, which feed it
    /// messages without a pipe.
    /// </summary>
    /// <param name="kind"><see cref="OpenDmx.PipeBreakOn"/>, <see cref="OpenDmx.PipeBreakOff"/> or <see cref="OpenDmx.PipeData"/>.</param>
    /// <param name="data">The bytes of a <see cref="OpenDmx.PipeData"/> message.</param>
    public void Take(byte kind, byte[] data)
    {
        lock (_lock)
        {
            if (kind == OpenDmx.PipeBreakOn)
            {
                _inBreak = true;
                return;
            }

            if (kind == OpenDmx.PipeBreakOff)
            {
                _breakSeen = _inBreak;
                _inBreak = false;
                return;
            }

            // Bytes during a break are lost on a real line; bytes without a break before them are no frame.
            bool hadBreak = _breakSeen && !_inBreak;
            _breakSeen = false;
            if (!hadBreak)
            {
                _news.Add(string.Create(CultureInfo.InvariantCulture, $"{data.Length} bytes came without a break before them: no light takes them."));
                return;
            }

            if (data.Length == 0 || data[0] != OpenDmx.StartCode)
            {
                _news.Add(data.Length == 0
                    ? "A break came with no bytes after it."
                    : string.Create(CultureInfo.InvariantCulture, $"A frame with the start code {data[0]}: lights take only 0 as levels."));
                return;
            }

            if (data.Length != OpenDmx.FrameLength)
                _news.Add(string.Create(CultureInfo.InvariantCulture, $"A frame of {data.Length - 1} levels; DMX has up to 512, the desk sends 512."));

            byte[] frame = new byte[512];
            data.AsSpan(1, Math.Min(data.Length - 1, 512)).CopyTo(frame);
            _frame = frame;
            _frames++;
            TimeSpan now = _clock.Elapsed;
            _frameTimes.Enqueue(now);
            while (_frameTimes.Count > 0 && now - _frameTimes.Peek() > TimeSpan.FromSeconds(1))
                _frameTimes.Dequeue();
            _lastFrameAt = now;
            if (_lost)
                _news.Add("DMX comes again.");
            _lost = false;
        }
    }

    // Claims the port asked for, or else the first of SIM1, SIM2 ... that no other simulator has.
    private static (string Port, SimulatorClaim Claim) ClaimPort(string folder, string? asked)
    {
        if (asked is not null)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(asked, "^SIM[1-9][0-9]{0,2}$"))
                throw new ArgumentException($"A simulated port is SIM1 to SIM999, not \"{asked}\".", nameof(asked));
            return (asked, Claim(folder, asked));
        }

        for (int number = 1; number < 1000; number++)
        {
            string port = string.Create(CultureInfo.InvariantCulture, $"SIM{number}");
            try
            {
                return (port, Claim(folder, port));
            }
            catch (AddressTakenException)
            {
                // Another simulator's: the next one.
            }
        }

        throw new InvalidOperationException("Every port from SIM1 to SIM999 has a simulator.");
    }

    private static SimulatorClaim Claim(string folder, string port)
    {
        return SimulatorRegistry.Claim(folder, new SimulatedDevice(
            SimulatedDevice.OpenDmx, port, $"Open DMX USB at {port} (simulator)", Environment.ProcessId));
    }

    // Takes one program at a time, as a serial port does, until it is pulled out.
    private async Task ServeAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(
                EnttecProSimulator.PipeName(Port), PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            try
            {
                await pipe.WaitForConnectionAsync(stop);
                Say("The desk opened the port.");
                await ListenAsync(pipe, stop);
                Say("The desk closed the port.");
            }
            catch (OperationCanceledException)
            {
                return;   // pulled out: the pipe closes, and the desk's next write fails
            }
            catch (IOException)
            {
                Say("The desk closed the port.");
            }
        }
    }

    private async Task ListenAsync(NamedPipeServerStream pipe, CancellationToken stop)
    {
        byte[] buffer = new byte[4096];
        var received = new List<byte>();
        int count;
        while ((count = await pipe.ReadAsync(buffer, stop)) > 0)
        {
            received.AddRange(buffer.AsSpan(0, count));
            while (OpenDmx.TryTake(received, out byte kind, out byte[] data))
                Take(kind, data);
        }

        lock (_lock)
        {
            _inBreak = false;
            _breakSeen = false;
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
