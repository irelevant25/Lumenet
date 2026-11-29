using System.IO.Pipes;
using System.IO.Ports;
using System.Runtime.InteropServices;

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
/// <remarks>
/// Not thread-safe: the link uses it from its one thread. On Linux System.IO.Ports has no break that holds
/// (BreakState sends one of a quarter of a second, 3 frames a second at most): there the break is set and
/// ended by the C library (<see cref="LinuxSerialBreak"/>) on a second handle of the same device.
/// </remarks>
internal sealed class SerialOpenDmxPort : IOpenDmxPort
{
    private readonly SerialPort _port;
    private int _breakHandle = -1;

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
    /// <remarks>On Linux the handle of the break first: System.IO.Ports opens the device for itself alone (TIOCEXCL).</remarks>
    public void Open()
    {
        if (OperatingSystem.IsLinux())
            _breakHandle = LinuxSerialBreak.Open(_port.PortName);
        try
        {
            _port.Open();
            _port.DiscardOutBuffer();
        }
        catch
        {
            LinuxSerialBreak.Close(_breakHandle);
            _breakHandle = -1;
            throw;
        }
    }

    /// <inheritdoc />
    public void SetBreak(bool on)
    {
        if (_breakHandle >= 0)
            LinuxSerialBreak.Set(_breakHandle, on);
        else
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
        LinuxSerialBreak.Close(_breakHandle);
        _breakHandle = -1;
        _port.Dispose();
    }
}

/// <summary>
/// The break of a serial line on Linux, held as long as it is wanted: the C library's ioctl (TIOCSBRK to begin
/// it, TIOCCBRK to end it) on a handle of the device of its own, beside the one System.IO.Ports has.
/// </summary>
internal static class LinuxSerialBreak
{
    private const int ReadWrite = 2, NoControllingTerminal = 0x100, NonBlocking = 0x800, CloseOnExec = 0x80000;
    private const nuint BeginBreak = 0x5427, EndBreak = 0x5428;

    /// <summary>A handle of the device, for its break.</summary>
    /// <param name="path">"/dev/ttyUSB0".</param>
    /// <exception cref="IOException">It cannot be opened.</exception>
    public static int Open(string path)
    {
        int handle = open(path, ReadWrite | NoControllingTerminal | NonBlocking | CloseOnExec);
        return handle >= 0
            ? handle
            : throw new IOException($"{path} cannot be opened for its break (error {Marshal.GetLastPInvokeError()}).");
    }

    /// <summary>Begins the break, or ends it.</summary>
    /// <param name="handle">The handle <see cref="Open"/> gave.</param>
    /// <param name="on">True to begin it.</param>
    /// <exception cref="IOException">The device is gone.</exception>
    public static void Set(int handle, bool on)
    {
        if (ioctl(handle, on ? BeginBreak : EndBreak, 0) < 0)
            throw new IOException($"The break cannot be set (error {Marshal.GetLastPInvokeError()}): the interface is gone.");
    }

    /// <summary>Lets the handle go; nothing for -1.</summary>
    public static void Close(int handle)
    {
        if (handle >= 0)
            close(handle);
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

    [DllImport("libc", SetLastError = true)]
    private static extern int ioctl(int handle, nuint request, nint argument);

    [DllImport("libc")]
    private static extern int close(int handle);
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
