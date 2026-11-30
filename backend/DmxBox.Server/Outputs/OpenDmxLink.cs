using System.Diagnostics;

namespace DmxBox.Server.Outputs;

/// <summary>A link that keeps a DMX USB interface at a serial port playing a universe, on a thread of its own.</summary>
internal interface ISerialOutputLink : IDisposable
{
    /// <summary>The universe the interface plays now, 1 to 16, or 0 for none. Any thread may set it.</summary>
    int Universe { set; }

    /// <summary>The link's thread: it runs until it is told to stop.</summary>
    /// <param name="stopping">Signals that the link is to stop.</param>
    void Run(CancellationToken stopping);
}

/// <summary>
/// Keeps an Open DMX USB, or any DMX interface without a processor of its own (see <see cref="OpenDmx"/>),
/// playing a universe of the desk for as long as the project lists it. Such an interface repeats
/// nothing: the link makes the whole line, about 33 frames a second, each a break, a mark after it and
/// the start code with the 512 levels. It opens the interface's serial port when the port is there,
/// and closes it when the interface is pulled out, to open it again when it is back.
/// <see cref="OutputNetwork"/> has a link for every Open DMX output.
/// </summary>
/// <remarks>
/// <para>
/// A frame takes 22.6 ms on the line (513 bytes of 11 bits at 250,000 baud). A serial port takes the
/// bytes before they have gone out, and a break begun too early would cut the end of the frame off;
/// so the frames are 30 ms apart, with time to spare.
/// </para>
/// <para>
/// The interface does not answer anything: an open port that takes the frames is "sending", and
/// whether DMX comes out of it only the lights can tell.
/// </para>
/// </remarks>
internal sealed class OpenDmxLink : ISerialOutputLink
{
    /// <summary>The time from one frame to the next: about 33 frames a second.</summary>
    public static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(30);

    /// <summary>
    /// How long the line is held low for the break, at the least: DMX asks for 92 microseconds. The calls
    /// that begin and end it take longer than that on a USB port by themselves.
    /// </summary>
    public static readonly TimeSpan BreakTime = TimeSpan.FromMicroseconds(150);

    // How often a missing interface is looked for, and whether an open one is still there.
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(1);

    private readonly Desk _desk;
    private readonly string _name;
    private readonly Func<string, IOpenDmxPort> _portAt;
    private readonly Func<string[]> _names;
    private readonly Action<string, string> _report;
    private readonly Action<TimeSpan> _pause;
    private readonly ILogger _logger;
    private volatile int _universe;

    // Everything below belongs to the link's thread alone.
    private IOpenDmxPort? _port;
    private TimeSpan _nextTry;
    private TimeSpan _nextPresence;
    private (string State, string Detail)? _reported;
    private string? _lastFailure;

    /// <summary>Prepares the link. Nothing is opened until it is run.</summary>
    /// <param name="desk">The desk whose output the interface has to play.</param>
    /// <param name="name">The interface's serial port: "COM3", "/dev/ttyUSB0".</param>
    /// <param name="universe">The universe it plays, 1 to 16, or 0 for none: then its frames are dark.</param>
    /// <param name="portAt">Makes the port of a name; the tests make pretend ones.</param>
    /// <param name="names">The serial ports of this PC now.</param>
    /// <param name="report">Takes the state when it changes, and what it means.</param>
    /// <param name="logger">Gets a line when the interface comes or goes.</param>
    /// <param name="pause">Waits the time of a break; null for a real wait. The tests pass one that does not wait.</param>
    public OpenDmxLink(
        Desk desk,
        string name,
        int universe,
        Func<string, IOpenDmxPort> portAt,
        Func<string[]> names,
        Action<string, string> report,
        ILogger logger,
        Action<TimeSpan>? pause = null)
    {
        _desk = desk;
        _name = name;
        _universe = universe;
        _portAt = portAt;
        _names = names;
        _report = report;
        _logger = logger;
        _pause = pause ?? Pause;
    }

    /// <inheritdoc />
    public int Universe
    {
        set => _universe = value;
    }

    /// <summary>
    /// One round: open the interface, or send it a frame. The link's thread does a round every
    /// <see cref="FrameInterval"/>. The tests call this themselves instead of starting the thread.
    /// </summary>
    /// <param name="now">The time on a clock that only runs forward.</param>
    public void Step(TimeSpan now)
    {
        try
        {
            if (_port is not null)
                Serve(now);
            else if (now >= _nextTry)
                Open(now);
        }
        catch (Exception e)
        {
            // Whatever went wrong, the desk has to carry on: the interface counts as missing until it
            // opens again.
            Close(now, e);
        }
    }

    /// <inheritdoc />
    public void Run(CancellationToken stopping)
    {
        var clock = Stopwatch.StartNew();
        TimeSpan nextRound = TimeSpan.Zero;
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                Step(clock.Elapsed);
            }
            catch (Exception)
            {
                // Step handles the failures of the interface; this is the log failing while the
                // program shuts down. Nothing may leave the thread.
                if (stopping.IsCancellationRequested)
                    return;
            }

            nextRound += FrameInterval;
            TimeSpan wait = nextRound - clock.Elapsed;
            if (wait > TimeSpan.Zero)
                stopping.WaitHandle.WaitOne(wait);
            else
                nextRound = clock.Elapsed;
        }
    }

    /// <summary>Closes the port. Stop the link's thread first.</summary>
    public void Dispose()
    {
        _port?.Dispose();
        _port = null;
    }

    private void Open(TimeSpan now)
    {
        _nextTry = now + RetryInterval;
        if (!_names().Contains(_name, StringComparer.OrdinalIgnoreCase))
        {
            Report(OutputView.Missing, $"{_name} is not there: is the interface plugged in?");
            return;
        }

        IOpenDmxPort port = _portAt(_name);
        try
        {
            port.Open();
        }
        catch
        {
            port.Dispose();
            throw;
        }

        _port = port;
        _lastFailure = null;
        _nextPresence = now + RetryInterval;
        _logger.LogInformation("The Open DMX USB at {Port} is open.", _name);
        SendFrame();
        Report(
            OutputView.Sending,
            "33 frames a second go out. An Open DMX USB does not answer, so only the lights show that DMX comes out.");
    }

    private void Serve(TimeSpan now)
    {
        SendFrame();

        // A port that went away can take its time to fail a write; the list of ports knows at once.
        if (now >= _nextPresence)
        {
            _nextPresence = now + RetryInterval;
            if (!_names().Contains(_name, StringComparer.OrdinalIgnoreCase))
                throw new IOException($"{_name} went away: the interface was pulled out.");
        }
    }

    // One whole frame on the line: the break, the mark after it, the start code and the levels.
    private void SendFrame()
    {
        // Nothing while the desk holds its output; the line stays without DMX, as it was since the desk stopped.
        if (_desk.OutputHeld)
            return;

        IOpenDmxPort port = _port!;
        int universe = _universe;
        byte[] output = _desk.GetOutput();
        ReadOnlySpan<byte> levels = universe >= 1 && universe * Desk.UniverseSize <= output.Length
            ? output.AsSpan((universe - 1) * Desk.UniverseSize, Desk.UniverseSize)
            : [];
        byte[] frame = OpenDmx.Frame(levels);

        port.SetBreak(true);
        _pause(BreakTime);
        port.SetBreak(false);
        port.Write(frame);
    }

    private void Close(TimeSpan now, Exception reason)
    {
        bool wasOpen = _port is not null;
        _port?.Dispose();
        _port = null;
        _nextTry = now + RetryInterval;

        string why = reason switch
        {
            UnauthorizedAccessException => $"{_name} is in use by another program.",
            TimeoutException => $"{_name} does not take the frames.",
            _ => reason.Message,
        };

        if (why != _lastFailure)
        {
            _lastFailure = why;
            Exception? fault = reason is IOException or UnauthorizedAccessException or TimeoutException or InvalidOperationException ? null : reason;
            if (wasOpen)
                _logger.LogWarning(fault, "The Open DMX USB at {Port} is gone: {Reason}", _name, why);
            else
                _logger.LogWarning(fault, "The Open DMX USB at {Port} does not open: {Reason}", _name, why);
        }

        Report(OutputView.Missing, why);
    }

    private void Report(string state, string detail)
    {
        if (_reported is { } reported && reported.State == state && reported.Detail == detail)
            return;

        _reported = (state, detail);
        _report(state, detail);
    }

    // A wait shorter than the system's clock ticks: the thread spins for it.
    private static void Pause(TimeSpan time)
    {
        long end = Stopwatch.GetTimestamp() + (long)(time.TotalSeconds * Stopwatch.Frequency);
        var spinner = default(SpinWait);
        while (Stopwatch.GetTimestamp() < end)
            spinner.SpinOnce(sleep1Threshold: -1);
    }
}
