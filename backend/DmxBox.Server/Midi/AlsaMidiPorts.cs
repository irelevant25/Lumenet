using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace DmxBox.Server.Midi;

/// <summary>
/// The MIDI devices of Linux: ALSA's raw MIDI devices (/dev/snd/midiC1D0), by the names /proc/asound gives them
/// (the first line of card1/midi0: "nanoKONTROL2"), read and written as files, bytes that
/// <see cref="MidiStreamReader"/> puts together. A device with more than one port is known by its first. The
/// user of the desk has to be in the group "audio", as install.sh puts the service's user.
/// </summary>
internal sealed partial class AlsaMidiPorts : IMidiPorts
{
    private readonly string _proc;
    private readonly string _dev;

    /// <summary>The devices of this system, or of pretend folders (the tests).</summary>
    /// <param name="proc">Where Linux tells of its sound cards.</param>
    /// <param name="dev">Where the devices are.</param>
    public AlsaMidiPorts(string proc = "/proc/asound", string dev = "/dev/snd")
    {
        _proc = proc;
        _dev = dev;
    }

    /// <summary>True on Linux, where the devices are files.</summary>
    public static bool Works => OperatingSystem.IsLinux();

    /// <inheritdoc />
    public MidiPortList List()
    {
        RawMidiDevice[] devices = Devices();
        return new MidiPortList(
            [.. devices.Where(device => device.In).Select(device => device.Name)],
            [.. devices.Where(device => device.Out).Select(device => device.Name)]);
    }

    /// <inheritdoc />
    public IMidiConnection Open(string name, Action<MidiMessage> received)
    {
        if (!Works)
            throw new MidiPortException("Raw MIDI devices are Linux's.");

        RawMidiDevice device = Devices().FirstOrDefault(found => found.Name == name)
            ?? throw new MidiPortException($"There is no MIDI device \"{name}\" now.");
        return new RawMidiConnection(device, received);
    }

    /// <summary>The raw MIDI devices there are now, in the order of the cards, each name once.</summary>
    internal RawMidiDevice[] Devices()
    {
        var devices = new List<RawMidiDevice>();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            if (!Directory.Exists(_proc))
                return [];

            foreach ((int card, string folder) in Numbered(Directory.GetDirectories(_proc), CardFolder()))
            {
                foreach ((int device, string file) in Numbered(Directory.GetFiles(folder), MidiFile()))
                {
                    string text = File.ReadAllText(file);
                    string name = text.Split('\n')[0].Trim();
                    if (name.Length == 0)
                        name = $"MIDI {card}-{device}";
                    string kept = name;
                    for (int more = 2; !taken.Add(kept); more++)
                        kept = $"{name} ({more})";

                    devices.Add(new RawMidiDevice(
                        kept,
                        Path.Combine(_dev, $"midiC{card}D{device}"),
                        In: text.Contains("\nInput ", StringComparison.Ordinal),
                        Out: text.Contains("\nOutput ", StringComparison.Ordinal)));
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // a card that went while it was read: the next look finds it as it is
        }

        return [.. devices];
    }

    // The entries whose names the pattern takes, by their number.
    private static IEnumerable<(int Number, string Path)> Numbered(string[] paths, Regex pattern)
    {
        return paths
            .Select(path => (Match: pattern.Match(System.IO.Path.GetFileName(path)), Path: path))
            .Where(entry => entry.Match.Success)
            .Select(entry => (int.Parse(entry.Match.Groups[1].Value), entry.Path))
            .OrderBy(entry => entry.Item1);
    }

    [GeneratedRegex(@"^card(\d+)$")]
    private static partial Regex CardFolder();

    [GeneratedRegex(@"^midi(\d+)$")]
    private static partial Regex MidiFile();
}

/// <summary>A raw MIDI device of Linux.</summary>
/// <param name="Name">Its name: "nanoKONTROL2".</param>
/// <param name="Path">Its file: /dev/snd/midiC1D0.</param>
/// <param name="In">True when it sends (an input of the desk).</param>
/// <param name="Out">True when it takes messages (its lights, its motors).</param>
internal sealed record RawMidiDevice(string Name, string Path, bool In, bool Out);

/// <summary>
/// One raw MIDI device, open: its input read on a thread of its own (waiting at most 100 ms at a time, so that
/// closing it is quick), its output written to. Through the C library, not blocking.
/// </summary>
internal sealed class RawMidiConnection : IMidiConnection
{
    private const int ReadOnly = 0, WriteOnly = 1, NonBlocking = 0x800, CloseOnExec = 0x80000;
    private const short CanRead = 1, CanWrite = 4, Trouble = 8 | 16 | 32;
    private const int TryAgain = 11;

    private readonly Action<MidiMessage> _received;
    private readonly Lock _sending = new();
    private readonly Thread? _thread;
    private int _in = -1;
    private int _out = -1;
    private volatile bool _stop;
    private volatile bool _failed;

    /// <summary>Opens the device: its input, and its output when it has one.</summary>
    /// <param name="device">The device.</param>
    /// <param name="received">Called with each message it sends, on the thread that reads it.</param>
    /// <exception cref="MidiPortException">It cannot be opened (another program has it, or it is gone).</exception>
    public RawMidiConnection(RawMidiDevice device, Action<MidiMessage> received)
    {
        _received = received;
        if (device.In)
            _in = OpenFile(device.Path, ReadOnly);
        try
        {
            if (device.Out)
                _out = OpenFile(device.Path, WriteOnly);
        }
        catch
        {
            Close();
            throw;
        }

        if (_in >= 0)
        {
            _thread = new Thread(Read) { IsBackground = true, Name = $"MIDI {device.Name}" };
            _thread.Start();
        }
    }

    /// <inheritdoc />
    public bool CanSend => _out >= 0 && !_failed;

    /// <inheritdoc />
    public bool Failed => _failed;

    /// <inheritdoc />
    public bool Send(MidiMessage message)
    {
        if (!CanSend)
            return false;

        byte[] bytes = message.ToBytes();
        lock (_sending)
        {
            int done = 0;
            for (int tries = 0; done < bytes.Length && tries < 20 && !_failed; tries++)
            {
                nint written = write(_out, bytes[done..], bytes.Length - done);
                if (written > 0)
                {
                    done += (int)written;
                    continue;
                }

                if (Marshal.GetLastPInvokeError() != TryAgain)
                {
                    _failed = true;   // pulled out
                    break;
                }

                Wait(_out, CanWrite, 5);
            }

            return done == bytes.Length;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _stop = true;
        _thread?.Join(TimeSpan.FromSeconds(1));
        Close();
    }

    private void Read()
    {
        var reader = new MidiStreamReader();
        byte[] buffer = new byte[256];
        while (!_stop)
        {
            short ready = Wait(_in, CanRead, 100);
            if (ready == 0)
                continue;
            if ((ready & Trouble) != 0 && (ready & CanRead) == 0)
            {
                _failed = true;   // pulled out
                return;
            }

            nint count = read(_in, buffer, buffer.Length);
            if (count > 0)
            {
                reader.Take(buffer.AsSpan(0, (int)count), _received);
            }
            else if (count < 0 && Marshal.GetLastPInvokeError() != TryAgain)
            {
                _failed = true;
                return;
            }
        }
    }

    // What the file is ready for within the time, as poll says it: 0 for nothing.
    private static short Wait(int file, short events, int milliseconds)
    {
        PollFile[] files = [new PollFile { File = file, Events = events }];
        return poll(files, 1, milliseconds) > 0 ? files[0].Returned : (short)0;
    }

    private static int OpenFile(string path, int mode)
    {
        int file = open(path, mode | NonBlocking | CloseOnExec);
        if (file < 0)
        {
            int error = Marshal.GetLastPInvokeError();
            throw new MidiPortException(error switch
            {
                16 => $"{path} is open in another program.",
                13 => $"{path} may not be opened: the user of the desk has to be in the group \"audio\".",
                2 or 19 => $"{path} is not there now.",
                _ => $"{path} cannot be opened (error {error}).",
            });
        }

        return file;
    }

    private void Close()
    {
        if (_in >= 0)
            close(_in);
        if (_out >= 0)
            close(_out);
        _in = -1;
        _out = -1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PollFile
    {
        public int File;
        public short Events;
        public short Returned;
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

    [DllImport("libc", SetLastError = true)]
    private static extern nint read(int file, byte[] buffer, nint count);

    [DllImport("libc", SetLastError = true)]
    private static extern nint write(int file, byte[] buffer, nint count);

    [DllImport("libc", SetLastError = true)]
    private static extern int poll([In, Out] PollFile[] files, nuint count, int timeout);

    [DllImport("libc")]
    private static extern int close(int file);
}
