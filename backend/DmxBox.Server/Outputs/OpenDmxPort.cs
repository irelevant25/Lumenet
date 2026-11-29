using System.IO.Pipes;
using System.IO.Ports;

namespace DmxBox.Server.Outputs;

/// <summary>
/// The serial port of an Open DMX USB, or of any DMX interface without a processor (see <see cref="OpenDmx"/>),
/// as far as <see cref="OpenDmxLink"/> needs it: the desk makes the line itself, its break and its bytes.
/// Behind an interface so that the tests can put a pretend interface in its place. Every method throws
/// when the interface is gone.
/// </summary>
internal interface IOpenDmxPort : IDisposable
{
    /// <summary>Opens the port, set for DMX: 250,000 baud, 8 bits, no parity, 2 stop bits.</summary>
    /// <exception cref="UnauthorizedAccessException">Another program has the port open.</exception>
    /// <exception cref="IOException">The port is not there, or does not open.</exception>
    void Open();

    /// <summary>Holds the line low (a break), or lets it go high again (the mark after the break).</summary>
    /// <param name="on">True to begin the break, false to end it.</param>
    void SetBreak(bool on);

    /// <summary>Writes bytes to the line.</summary>
    /// <param name="data">The bytes: a frame, its start code first.</param>
    void Write(byte[] data);
}

/// <summary>
/// A real serial port, through System.IO.Ports, which works the same on Windows, Linux and macOS. An
/// interface with an FTDI chip shows a port only while Windows loads FTDI's serial port driver for it
/// ("Load VCP" in the advanced settings of the device's port), as it does for most of them.
/// </summary>
/// <remarks>Not thread-safe: the link uses it from its one thread.</remarks>
internal sealed class SerialOpenDmxPort : IOpenDmxPort
{
    private readonly SerialPort _port;

    /// <summary>Prepares the port. Nothing happens until it is opened.</summary>
    /// <param name="name">"COM3", "/dev/ttyUSB0".</param>
    public SerialOpenDmxPort(string name)
    {
        // RTS and DTR stay off: the Open DMX USB takes an RTS that is off as "send", as the programs
        // that drive it set it.
        _port = new SerialPort(name, OpenDmx.BaudRate, Parity.None, 8, StopBits.Two)
        {
            Handshake = Handshake.None,
            RtsEnable = false,
            DtrEnable = false,
            WriteTimeout = 500,
        };
    }

    /// <inheritdoc />
    public void Open()
    {
        _port.Open();
        _port.DiscardOutBuffer();
    }

    /// <inheritdoc />
    public void SetBreak(bool on)
    {
        _port.BreakState = on;
    }

    /// <inheritdoc />
    public void Write(byte[] data)
    {
        _port.Write(data, 0, data.Length);
    }

    /// <summary>Closes the port.</summary>
    public void Dispose()
    {
        _port.Dispose();
    }
}

/// <summary>
/// The "serial port" of a simulated Open DMX USB (sim.cmd opendmx): a named pipe of the simulator, which
/// the desk lists as a port "SIM2" while the simulator runs. The break and the bytes go into it as
/// messages (see <see cref="OpenDmx"/>), so the simulator sees the line as the desk makes it.
/// </summary>
/// <remarks>Not thread-safe: the link uses it from its one thread.</remarks>
internal sealed class PipeOpenDmxPort : IOpenDmxPort
{
    // How long opening waits for the simulator to take the connection.
    private const int ConnectTimeoutMs = 500;

    private static readonly byte[] BreakOn = [OpenDmx.PipeBreakOn];
    private static readonly byte[] BreakOff = [OpenDmx.PipeBreakOff];

    private readonly string _name;
    private NamedPipeClientStream? _pipe;

    /// <summary>Prepares the port. Nothing happens until it is opened.</summary>
    /// <param name="name">"SIM2".</param>
    public PipeOpenDmxPort(string name)
    {
        _name = name;
    }

    /// <inheritdoc />
    /// <exception cref="UnauthorizedAccessException">The simulator has another program connected already.</exception>
    public void Open()
    {
        var pipe = new NamedPipeClientStream(".", PipeDmxPort.PipeName(_name), PipeDirection.Out);
        try
        {
            pipe.Connect(ConnectTimeoutMs);
        }
        catch (TimeoutException)
        {
            pipe.Dispose();
            throw new UnauthorizedAccessException($"{_name} has another program connected.");
        }

        _pipe = pipe;
    }

    /// <inheritdoc />
    public void SetBreak(bool on)
    {
        Send(on ? BreakOn : BreakOff);
    }

    /// <inheritdoc />
    public void Write(byte[] data)
    {
        Send(OpenDmx.PipeDataMessage(data));
    }

    /// <summary>Closes the pipe.</summary>
    public void Dispose()
    {
        _pipe?.Dispose();
    }

    // A pipe whose simulator was pulled out fails the write: the link takes that as the interface gone.
    private void Send(byte[] message)
    {
        NamedPipeClientStream pipe = _pipe ?? throw new InvalidOperationException($"{_name} is not open.");
        try
        {
            pipe.Write(message);
            pipe.Flush();
        }
        catch (ObjectDisposedException)
        {
            throw new IOException($"{_name} went away: the simulated interface was pulled out.");
        }
    }
}
