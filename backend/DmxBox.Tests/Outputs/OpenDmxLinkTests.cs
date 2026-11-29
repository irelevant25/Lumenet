using Microsoft.Extensions.Logging.Abstractions;

namespace DmxBox.Tests.Outputs;

/// <summary>
/// The link to an Open DMX USB, with a pretend interface that keeps what the link did to its line. The
/// tests do the link's rounds themselves and name the time of each, and the break's wait does not wait,
/// so nothing here waits for a real clock.
/// </summary>
public sealed class OpenDmxLinkTests : IDisposable
{
    private readonly Desk _desk = new();
    private readonly FakeOpenDmxDevice _device = new();
    private readonly List<(string State, string Detail)> _reports = [];
    private readonly List<TimeSpan> _pauses = [];
    private readonly OpenDmxLink _link;

    public OpenDmxLinkTests()
    {
        _link = new OpenDmxLink(
            _desk, _device.Name, universe: 1, _device.PortAt, _device.Names,
            (state, detail) => _reports.Add((state, detail)), NullLogger.Instance, _pauses.Add);
    }

    private (string State, string Detail) State => _reports[^1];

    public void Dispose()
    {
        _link.Dispose();
    }

    [Fact]
    public void EveryFrameIsABreakAMarkAndTheStartCodeWithTheLevels()
    {
        _desk.SetChannel(1, 200);
        _desk.SetMaster(128);

        _link.Step(At(0));

        Assert.Equal(["break", "mark", "frame"], _device.Line.Select(change => change.What));
        byte[] frame = _device.Frames[0];
        Assert.Equal(513, frame.Length);
        Assert.Equal(0, frame[0]);       // the start code of levels
        Assert.Equal(100, frame[1]);     // channel 1, the desk's master in it as for a box
        Assert.Equal([OpenDmxLink.BreakTime], _pauses);   // the line stays low for the break, at the least
        Assert.True(OpenDmxLink.BreakTime >= TimeSpan.FromMicroseconds(92));
    }

    [Fact]
    public void FramesGoOutEveryRoundAlsoWhenNothingChanges()
    {
        _link.Step(At(0));
        _link.Step(At(30));
        _link.Step(At(60));

        // The interface repeats nothing: without frames the lights would take the line as gone.
        Assert.Equal(3, _device.Frames.Length);
        Assert.Equal(
            ["break", "mark", "frame", "break", "mark", "frame", "break", "mark", "frame"],
            _device.Line.Select(change => change.What));
        Assert.True(OpenDmxLink.FrameInterval >= TimeSpan.FromMilliseconds(23));   // a frame takes 22.6 ms on the line
    }

    [Fact]
    public void AChangeOfTheDeskIsInTheNextFrame()
    {
        _link.Step(At(0));
        _desk.SetChannel(512, 77);

        _link.Step(At(30));

        Assert.Equal(0, _device.Frames[0][512]);
        Assert.Equal(77, _device.Frames[1][512]);
    }

    [Fact]
    public void AnotherUniverseIsSentAtOnceAndNoneMakesTheFramesDark()
    {
        _desk.SetUniverses(2);
        _desk.SetChannel(1, 10);
        _desk.SetChannel(513, 20);
        _link.Step(At(0));
        Assert.Equal(10, _device.Frames[^1][1]);

        _link.Universe = 2;
        _link.Step(At(30));
        Assert.Equal(20, _device.Frames[^1][1]);

        _link.Universe = 0;
        _link.Step(At(60));
        Assert.All(_device.Frames[^1], level => Assert.Equal(0, level));
    }

    [Fact]
    public void AnOpenInterfaceIsSendingAndSaysThatItCannotAnswer()
    {
        _link.Step(At(0));

        Assert.Equal(OutputView.Sending, State.State);
        Assert.Contains("does not answer", State.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void InterfaceThatIsNotPluggedInIsMissingAndLookedForOnceASecond()
    {
        _device.PullOut();

        _link.Step(At(0));
        Assert.Equal((OutputView.Missing, "COM8 is not there: is the interface plugged in?"), State);

        _device.PlugIn();
        _link.Step(At(990));
        Assert.Equal(0, _device.Opens);

        _link.Step(At(1000));
        Assert.Equal(1, _device.Opens);
        Assert.Equal(OutputView.Sending, State.State);
    }

    [Fact]
    public void InterfacePulledOutIsMissingAndSendsAgainWhenItIsBack()
    {
        _link.Step(At(0));
        _device.PullOut();

        _link.Step(At(30));
        Assert.Equal(OutputView.Missing, State.State);

        _device.PlugIn();
        _desk.SetChannel(1, 33);
        _link.Step(At(1030));

        Assert.Equal(2, _device.Opens);
        Assert.Equal(OutputView.Sending, State.State);
        Assert.Equal(33, _device.Frames[^1][1]);   // the desk's look at once
    }

    [Fact]
    public void PortHeldByAnotherProgramIsMissingWithTheReason()
    {
        _device.Hold(true);

        _link.Step(At(0));

        Assert.Equal((OutputView.Missing, "COM8 is in use by another program."), State);
        Assert.Empty(_device.Line);

        _device.Hold(false);
        _link.Step(At(1000));
        Assert.Single(_device.Frames);
    }

    private static TimeSpan At(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);
}
