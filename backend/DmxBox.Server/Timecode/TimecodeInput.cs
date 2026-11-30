using System.Net;
using System.Net.Sockets;

namespace DmxBox.Server.Timecode;

/// <summary>
/// Takes a timecode in and hands each time to the desk (<see cref="Desk.SetTimecode"/>), where cues of the
/// stack come at it: MIDI timecode from the MIDI devices the desk uses (the MIDI control forwards their
/// quarter frames and full frames), or Art-Net timecode on UDP port 6454 (ArtTimeCode, from a console, a
/// media server or a show controller). Off until a page on the PC chooses a source, kept in timecode.json.
/// </summary>
/// <remarks>
/// The Art-Net port is shared (SO_REUSEADDR): other Art-Net programs on the PC may listen on it too, and a
/// timecode sent to everyone reaches each of them. LTC, timecode as sound on an input, is still to come.
/// </remarks>
internal sealed class TimecodeInput : IHostedService, IDisposable
{
    private readonly Lock _lock = new();
    private readonly Lock _decoding = new();
    private readonly TimecodeSetupFile _file;
    private readonly Desk _desk;
    private readonly MidiControl _midi;
    private readonly IPAddress _bind;
    private readonly int _artNetPort;
    private readonly ILogger _log;
    private readonly MtcDecoder _mtc = new();
    private TimecodeSetup _setup;
    private UdpClient? _udp;
    private CancellationTokenSource? _stop;
    private bool _started;

    /// <summary>Puts the timecode input together; nothing listens until it starts.</summary>
    /// <param name="file">timecode.json.</param>
    /// <param name="desk">The desk the times go to.</param>
    /// <param name="midi">The MIDI, which forwards MIDI timecode and shows the setup in its state.</param>
    /// <param name="bind">The address to listen at for Art-Net: every one of the PC, or 127.0.0.1 for a test desk.</param>
    /// <param name="artNetPort">The UDP port of Art-Net: 6454, or another for a test desk.</param>
    /// <param name="log">The log.</param>
    public TimecodeInput(TimecodeSetupFile file, Desk desk, MidiControl midi, IPAddress bind, int artNetPort, ILogger log)
    {
        _file = file;
        _desk = desk;
        _midi = midi;
        _bind = bind;
        _artNetPort = artNetPort;
        _log = log;
        _setup = file.Read();
        _midi.ForwardTimecode(FromMidi);
        _midi.TakeTimecode(new TimecodeView(_setup.Source, TimecodeView.Off, null, _artNetPort));
    }

    /// <summary>The port it listens on for Art-Net while it does; 0 while it does not (a test that asked for port 0 learns the real one).</summary>
    public int ListeningPort
    {
        get
        {
            lock (_lock)
                return (_udp?.Client.LocalEndPoint as IPEndPoint)?.Port ?? 0;
        }
    }

    /// <summary>Chooses where the timecode comes from, and keeps that in timecode.json.</summary>
    /// <param name="source">"off", "midi" or "artnet".</param>
    /// <returns>The MIDI with the timecode as it is now.</returns>
    /// <exception cref="DeskException">Another source, or the setup cannot be kept.</exception>
    public MidiState Set(string source)
    {
        TimecodeSetup setup = new TimecodeSetup(source).Checked();
        lock (_lock)
        {
            try
            {
                _file.Write(setup);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new DeskException($"The timecode setup cannot be kept in {_file.Path}: {e.Message}");
            }

            _setup = setup;
            if (_started)
                Listen();
            else
                _midi.TakeTimecode(new TimecodeView(setup.Source, TimecodeView.Off, null, _artNetPort));
        }

        return _midi.State;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _started = true;
            Listen();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _started = false;
            Close();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
            Close();
    }

    /// <summary>A datagram on the Art-Net port: an ArtTimeCode goes to the desk, anything else is passed over.</summary>
    /// <param name="datagram">What came in.</param>
    internal void TakeArtNet(ReadOnlySpan<byte> datagram)
    {
        if (ArtNetTimecode.TryRead(datagram, out int hours, out int minutes, out int seconds, out int frames, out int type))
            _desk.SetTimecode(new TimecodeValue(hours, minutes, seconds, frames), type);
    }

    // A message of MIDI timecode from a device the desk uses, on its thread; taken only while MIDI is the source.
    private void FromMidi(MidiMessage message)
    {
        if (_setup.Source != TimecodeSetup.Midi)
            return;

        (TimecodeValue Time, int Rate)? time;
        lock (_decoding)
        {
            time = message.Kind == MidiKind.TimecodeQuarter
                ? _mtc.Quarter(message.Number, message.Value)
                : MtcDecoder.Full([0x7F, 0x7F, 0x01, 0x01, (byte)message.Channel, (byte)message.Number, (byte)(message.Value >> 8), (byte)(message.Value & 0xFF)]);
        }

        if (time is { } now)
            _desk.SetTimecode(now.Time, now.Rate);
    }

    // Opens the Art-Net port while Art-Net is the source, or closes it. Call with the lock held.
    private void Listen()
    {
        Close();
        if (_setup.Source != TimecodeSetup.ArtNet)
        {
            _midi.TakeTimecode(new TimecodeView(
                _setup.Source, _setup.Source == TimecodeSetup.Midi ? TimecodeView.Listening : TimecodeView.Off, null, _artNetPort));
            return;
        }

        var udp = new UdpClient(AddressFamily.InterNetwork);
        try
        {
            // Art-Net programs share the port: a timecode sent to everyone reaches each of them.
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(_bind, _artNetPort));
        }
        catch (SocketException e)
        {
            udp.Dispose();
            string problem = $"UDP port {_artNetPort} of Art-Net cannot be used: {e.Message}";
            _log.LogWarning("Timecode: {Problem}", problem);
            _midi.TakeTimecode(new TimecodeView(_setup.Source, TimecodeView.Failed, problem, _artNetPort));
            return;
        }

        var stop = new CancellationTokenSource();
        _udp = udp;
        _stop = stop;
        _ = Task.Run(() => ReceiveAsync(udp, stop.Token));
        int port = (udp.Client.LocalEndPoint as IPEndPoint)?.Port ?? _artNetPort;   // the real one when any free port was asked for
        _log.LogInformation("Timecode: listening for Art-Net timecode on UDP port {Port}.", port);
        _midi.TakeTimecode(new TimecodeView(_setup.Source, TimecodeView.Listening, null, port));
    }

    // Call with the lock held.
    private void Close()
    {
        _stop?.Cancel();
        _stop?.Dispose();
        _stop = null;
        _udp?.Dispose();
        _udp = null;
    }

    private async Task ReceiveAsync(UdpClient udp, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            UdpReceiveResult received;
            try
            {
                received = await udp.ReceiveAsync(stop);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
            {
                return;   // closed
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset)
            {
                continue;   // Windows tells of an earlier packet that found nobody; nothing to do
            }
            catch (SocketException e)
            {
                _log.LogWarning("Timecode: receiving stopped: {Reason}", e.Message);
                return;
            }

            TakeArtNet(received.Buffer);
        }
    }
}
