using System.Net;
using System.Net.Sockets;
using DmxBox.Tests.Midi;
using Microsoft.Extensions.Logging.Abstractions;

namespace DmxBox.Tests.Timecode;

/// <summary>
/// The timecode from outside: its times as they are written, MIDI timecode (quarter frames and full frames,
/// from DryWetMIDI's events and from a stream of bytes), Art-Net timecode, the stack that follows it as it
/// follows a sound, Learn, the project file, and the input with its setup.
/// </summary>
public sealed class TimecodeTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("lumenet-timecode-");
    private readonly ManualTime _time = new();
    private readonly Desk _desk;

    public TimecodeTests()
    {
        _desk = new Desk(_time);
    }

    public void Dispose()
    {
        _folder.Delete(recursive: true);
    }

    private static Step Channel(int channel) => new(Step.Channel, channel, 255, 0, 0, 0);

    private static SoundTime At(string time) => new(SoundTime.Timecode, TimecodeValue.Parse(time)!.Value.LabelSeconds);

    private int? Current => _desk.GetPlayback().Stack.CurrentId;

    // The timecode is at "time" (at 25 frames a second), and a moment passes for the desk.
    private void TimecodeAt(string time)
    {
        _desk.SetTimecode(TimecodeValue.Parse(time)!.Value, 1);
        _time.Pass(0.04);
        _desk.Tick();
    }

    [Fact]
    public void ATimeIsWrittenAsHoursMinutesSecondsAndFramesAndKeptOnAClockEveryRateShares()
    {
        Assert.Equal(new TimecodeValue(1, 2, 3, 4), TimecodeValue.Parse("01:02:03:04"));
        Assert.Equal(new TimecodeValue(1, 2, 3, 4), TimecodeValue.Parse(" 1:2:3.4 "));
        Assert.Equal(new TimecodeValue(23, 59, 59, 29), TimecodeValue.Parse("23:59:59;29"));
        foreach (string wrong in new[] { "", "1:2:3", "24:00:00:00", "00:60:00:00", "00:00:00:30", "a:b:c:d", "001:00:00:00" })
            Assert.Null(TimecodeValue.Parse(wrong));

        Assert.Equal("01:02:03:04", new TimecodeValue(1, 2, 3, 4).ToString());
        Assert.Equal(3600.12, new TimecodeValue(1, 0, 0, 12).LabelSeconds, 6);
        Assert.Equal(new TimecodeValue(1, 0, 0, 12), TimecodeValue.FromLabelSeconds(3600.12));
        Assert.Null(TimecodeValue.FromLabelSeconds(3600.5));   // frame 50: no time
        Assert.Null(TimecodeValue.FromLabelSeconds(-1));

        // Frames go on with the rate's whole frames a second, and round the day.
        Assert.Equal(new TimecodeValue(0, 0, 1, 1), new TimecodeValue(0, 0, 0, 24).Plus(2, 25));
        Assert.Equal(new TimecodeValue(0, 0, 0, 1), new TimecodeValue(23, 59, 59, 29).Plus(2, 30));
    }

    [Fact]
    public void MidiTimecodeComesInEightQuarterFramesTwoFramesOnAndAsAFullFrame()
    {
        var mtc = new MtcDecoder();
        // 01:02:03:04 at 25 frames a second: frames 4, seconds 3, minutes 2, hours 1 with the rate (1) in bits 1 and 2
        int[] halves = [4, 0, 3, 0, 2, 0, 1, (1 << 1) | 0];
        for (int piece = 0; piece < 7; piece++)
            Assert.Null(mtc.Quarter(piece, halves[piece]));
        Assert.Equal((new TimecodeValue(1, 2, 3, 6), 1), mtc.Quarter(7, halves[7]));

        // Out of turn (a lost message, a timecode that runs backwards): nothing until piece 0 begins again.
        Assert.Null(mtc.Quarter(3, 0));
        Assert.Null(mtc.Quarter(7, halves[7]));

        Assert.Equal((new TimecodeValue(1, 2, 3, 4), 3), MtcDecoder.Full([0x7F, 0x7F, 0x01, 0x01, (3 << 5) | 1, 2, 3, 4, 0xF7]));
        Assert.Null(MtcDecoder.Full([0x7E, 0x7F, 0x09, 0x01, 0xF7]));   // a SysEx of another kind
    }

    [Fact]
    public void AStreamOfBytesGivesTheQuarterFramesAndTheFullFramesOfMidiTimecode()
    {
        var reader = new MidiStreamReader();
        var got = new List<MidiMessage>();
        reader.Take([0xF1, 0x05, 0xF1, 0x7A, 0xF0, 0x7F, 0x7F, 0x01, 0x01, 0x61, 0x02, 0x03, 0x04, 0xF7, 0x90, 60, 100], got.Add);

        Assert.Equal(
            [
                new MidiMessage(MidiKind.TimecodeQuarter, 1, 0, 5),
                new MidiMessage(MidiKind.TimecodeQuarter, 1, 7, 10),
                new MidiMessage(MidiKind.TimecodeFull, 0x61, 2, (3 << 8) | 4),
                new MidiMessage(MidiKind.NoteOn, 1, 60, 100),
            ],
            got);
        Assert.Equal("MTC full frame 01:02:03:04", got[2].ToString());
    }

    [Fact]
    public void ArtNetTimecodeIsReadAndAnythingElseIsPassedOver()
    {
        byte[] packet = ArtNetTimecode.Write(1, 2, 3, 4, 1);
        Assert.Equal(ArtNetTimecode.Length, packet.Length);
        Assert.True(ArtNetTimecode.TryRead(packet, out int hours, out int minutes, out int seconds, out int frames, out int type));
        Assert.Equal((1, 2, 3, 4, 1), (hours, minutes, seconds, frames, type));

        Assert.False(ArtNetTimecode.TryRead(packet.AsSpan(0, 18), out _, out _, out _, out _, out _));
        Assert.False(ArtNetTimecode.TryRead(ArtNetTimecode.Write(24, 0, 0, 0, 1), out _, out _, out _, out _, out _));
        packet[9] = 0x50;   // another opcode: ArtDmx
        Assert.False(ArtNetTimecode.TryRead(packet, out _, out _, out _, out _, out _));
    }

    [Fact]
    public void TheStackFollowsTheTimecodeAsItFollowsASound()
    {
        int a = _desk.AddStackStep(Channel(1));
        int b = _desk.AddStackStep(Channel(2) with { At = At("00:00:10:00") });
        int c = _desk.AddStackStep(Channel(3) with { At = At("00:00:20:00") });
        int d = _desk.AddStackStep(Channel(4) with { At = At("00:00:30:00") });
        _desk.SetStackLive(true);
        Assert.Equal(a, Current);

        TimecodeAt("00:00:09:24");
        Assert.Equal(a, Current);
        TimecodeAt("00:00:10:00");
        Assert.Equal(b, Current);
        Assert.Equal("00:00:10:00 (25)", _desk.GetPlayback().Timecode);
        Assert.True(_desk.Animating);   // the UIs hear of it on every round of the clock

        // Past two times at once: straight to the second.
        TimecodeAt("00:00:31:00");
        Assert.Equal(d, Current);

        // Sent back: to the cue of the time it is at now.
        TimecodeAt("00:00:21:00");
        Assert.Equal(c, Current);

        // A second without a time: the timecode has stopped, and the stack stays where it is.
        _time.Pass(1.5);
        _desk.Tick();
        Assert.Null(_desk.GetPlayback().Timecode);
        Assert.Equal(c, Current);
    }

    [Fact]
    public void LearnStoresTheTimeOfTheTimecodeWhileItRuns()
    {
        _desk.AddStackStep(Channel(1));
        int b = _desk.AddStackStep(Channel(2));
        _desk.SetStackLive(true);
        _desk.SetStackLearning(true);

        TimecodeAt("01:00:05:12");
        _desk.StackPlay();
        Assert.Equal(At("01:00:05:12"), _desk.GetStack().Steps.Single(step => step.Id == b).At);
    }

    [Fact]
    public void ACueAtATimeOfTheTimecodeIsKeptInTheProjectFileAsItsTimeAndSaysVersion14()
    {
        ProjectContent project = ProjectWith(Channel(1) with { At = At("00:01:00:12") });

        string text = ProjectFormat.WriteText(project);
        Assert.Contains("\"timecode\": \"00:01:00:12\"", text, StringComparison.Ordinal);
        Assert.Contains("\"version\": 14", text, StringComparison.Ordinal);
        Assert.Equal(At("00:01:00:12"), ProjectFormat.ReadText(text).Stack[0].Step.At);

        // A plain project stays as it was; one of more universes or memories says 14 as well.
        Assert.DoesNotContain("\"version\": 14", ProjectFormat.WriteText(ProjectWith(Channel(1))), StringComparison.Ordinal);
        Assert.Contains("\"version\": 14", ProjectFormat.WriteText(ProjectWith(Channel(1)) with { Universes = 9, Looks = new byte[]?[Desk.MemoryCount], ChannelNotes = Enumerable.Repeat("", 9 * 512).ToArray() }), StringComparison.Ordinal);

        string bad = text.Replace("00:01:00:12", "00:01:00:40", StringComparison.Ordinal);
        Assert.Contains("no time of a timecode", Assert.Throws<InvalidDataException>(() => ProjectFormat.ReadText(bad)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ArtNetTimecodeReachesTheDeskWhileArtNetIsTheSource()
    {
        using var midi = new MidiControl(new PretendMidiPorts(), new MidiSetupFile(Path.Combine(_folder.FullName, MidiSetupFile.FileName), NullLogger.Instance), new PretendMidiDesk(), new PretendMidiPages(), NullLogger.Instance, () => 0);
        using TimecodeInput input = Input(midi);
        await input.StartAsync(CancellationToken.None);
        Assert.Equal(new TimecodeView("off", "off", null, 0), midi.State.Timecode);

        // the page is told the port really listened on (this test asked for any free one)
        TimecodeView listening = input.Set("artnet").Timecode;
        Assert.Equal(new TimecodeView("artnet", "listening", null, input.ListeningPort), listening);
        Assert.NotEqual(0, listening.Port);
        using var sender = new UdpClient(AddressFamily.InterNetwork);   // open until the time came: closed at once, Windows may drop what it sent
        await sender.SendAsync(ArtNetTimecode.Write(0, 0, 12, 5, 1), new IPEndPoint(IPAddress.Loopback, input.ListeningPort));
        await Wait.UntilAsync(() => _desk.TimecodeText == "00:00:12:05", "The Art-Net timecode did not reach the desk.");

        // Kept for the next start; another source is refused.
        Assert.Equal(new TimecodeSetup("artnet"), new TimecodeSetupFile(Path.Combine(_folder.FullName, TimecodeSetupFile.FileName), NullLogger.Instance).Read());
        Assert.Throws<DeskException>(() => input.Set("ltc"));
        await input.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void MidiTimecodeOfADeviceTheDeskUsesReachesTheDeskWhileMidiIsTheSource()
    {
        var ports = new PretendMidiPorts();
        using var midi = new MidiControl(ports, new MidiSetupFile(Path.Combine(_folder.FullName, MidiSetupFile.FileName), NullLogger.Instance), new PretendMidiDesk(), new PretendMidiPages(), NullLogger.Instance, () => 0);
        using TimecodeInput input = Input(midi);
        PretendMidiDevice device = ports.Plug("Show controller");
        midi.Use("Show controller", use: true);

        int[] halves = [0, 0, 10, 0, 0, 0, 0, 1 << 1];   // 00:00:10:00 at 25
        void PlayQuarters()
        {
            for (int piece = 0; piece < 8; piece++)
                device.Play(new MidiMessage(MidiKind.TimecodeQuarter, 1, piece, halves[piece]));
        }

        PlayQuarters();
        Assert.Null(_desk.TimecodeText);   // the timecode is off: MIDI timecode is passed over

        input.Set("midi");
        PlayQuarters();
        Assert.Equal("00:00:10:02", _desk.TimecodeText);
        device.Play(MidiMessage.FullFrame([0x7F, 0x7F, 0x01, 0x01, 0x21, 0x00, 0x00, 0x00])!.Value);
        Assert.Equal("01:00:00:00", _desk.TimecodeText);

        // MIDI timecode is no key and no fader: the list of incoming messages does not show it.
        Assert.Empty(midi.Watch("page", on: true));
    }

    private TimecodeInput Input(MidiControl midi) =>
        new(new TimecodeSetupFile(Path.Combine(_folder.FullName, TimecodeSetupFile.FileName), NullLogger.Instance), _desk, midi, IPAddress.Loopback, 0, NullLogger.Instance);


    private static ProjectContent ProjectWith(Step step) =>
        new(new byte[]?[Desk.MemoryCount], Enumerable.Repeat("", 512).ToArray(), Enumerable.Repeat("", Desk.MemoryCount).ToArray(), Desk.DefaultIndependents())
        {
            Stack = [new ProjectStep(CueNumber.Parse("1"), step)],
        };
}
