using System.Diagnostics;

namespace DmxBox.Tests.Midi;

/// <summary>
/// The MIDI devices of Linux: ALSA's raw MIDI devices, named as a pretend /proc/asound has them (a nanoKONTROL2,
/// a keyboard that only sends, two APC minis); and, on Linux only, one opened on a pipe (FIFO) in place of
/// /dev/snd/midiC1D0, where what is sent to it comes back in.
/// </summary>
public sealed class AlsaMidiPortsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"lumenet-rawmidi-{Guid.NewGuid():N}");
    private readonly string _proc;
    private readonly string _dev;

    public AlsaMidiPortsTests()
    {
        _proc = Path.Combine(_root, "asound");
        _dev = Path.Combine(_root, "snd");
        Directory.CreateDirectory(_dev);
        Card(1, 0, "nanoKONTROL2", sends: true, takes: true);
        Card(2, 0, "Keystation 49", sends: true, takes: false);
        Card(3, 0, "APC mini mk2", sends: true, takes: true);
        Card(4, 0, "APC mini mk2", sends: true, takes: true);
        Directory.CreateDirectory(Path.Combine(_proc, "card0"));   // a sound card without MIDI
        File.WriteAllText(Path.Combine(_proc, "card0", "pcm0p"), "");
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void TheDevicesAreTheirNamesEachOnce()
    {
        var ports = new AlsaMidiPorts(_proc, _dev);
        MidiPortList list = ports.List();
        Assert.Equal(["nanoKONTROL2", "Keystation 49", "APC mini mk2", "APC mini mk2 (2)"], list.Inputs);
        Assert.Equal(["nanoKONTROL2", "APC mini mk2", "APC mini mk2 (2)"], list.Outputs);
        Assert.Equal(Path.Combine(_dev, "midiC3D0"), ports.Devices()[2].Path);

        Assert.Empty(new AlsaMidiPorts(Path.Combine(_root, "nothing"), _dev).List().Inputs);
    }

    [Fact]
    public async Task OnLinuxADeviceSendsAndTakesItsBytes()
    {
        if (!OperatingSystem.IsLinux())
            return;

        // A pipe in place of the device: what goes out comes back in.
        using (Process made = Process.Start("mkfifo", Path.Combine(_dev, "midiC1D0")))
            await made.WaitForExitAsync();

        var ports = new AlsaMidiPorts(_proc, _dev);
        var received = new List<MidiMessage>();
        using IMidiConnection connection = ports.Open("nanoKONTROL2", message => { lock (received) received.Add(message); });
        Assert.True(connection.CanSend);
        Assert.True(connection.Send(new MidiMessage(MidiKind.NoteOn, 1, 41, 127)));
        Assert.True(connection.Send(new MidiMessage(MidiKind.ControlChange, 1, 0, 64)));
        await Wait.UntilAsync(() => { lock (received) return received.Count == 2; }, "The messages did not come back.");
        Assert.Equal([new MidiMessage(MidiKind.NoteOn, 1, 41, 127), new MidiMessage(MidiKind.ControlChange, 1, 0, 64)], received);
        Assert.False(connection.Failed);

        Assert.Throws<MidiPortException>(() => ports.Open("Keystation 49", _ => { }));   // no file there
        Assert.Throws<MidiPortException>(() => ports.Open("Gone", _ => { }));
    }

    // A card with one raw MIDI device, as /proc/asound/cardN/midi0 tells of it.
    private void Card(int card, int device, string name, bool sends, bool takes)
    {
        string folder = Path.Combine(_proc, $"card{card}");
        Directory.CreateDirectory(folder);
        var text = new List<string> { name, "" };
        if (takes)
            text.AddRange(["Output 0", "  Tx bytes     : 0"]);
        if (sends)
            text.AddRange(["Input 0", "  Rx bytes     : 0"]);
        File.WriteAllText(Path.Combine(folder, $"midi{device}"), string.Join('\n', text) + "\n");
    }
}
