namespace DmxBox.Tests.Stack;

/// <summary>
/// Go to cue: straight to a cue of the stack, with what is on there when the stack is gone through from
/// the top, in the cue's own up time, the cues between not played; from a stack that is off it goes live
/// at that cue. The sounds of earlier cues that play on there (Continue) go on when they play, and
/// otherwise start where they were the last time the stack came to that cue, at the cue's own moment of
/// them, or at their start. With a pretend engine and a clock the tests set by hand.
/// </summary>
public sealed class StackGoToTests
{
    private readonly ManualTime _time = new();
    private readonly Desk _desk;
    private readonly PretendSoundPlayer _player = new();

    public StackGoToTests()
    {
        _desk = new Desk(_time);
        _desk.UseSoundPlayer(_player);
        _desk.SetSound(new Sound(1, "Music", "music.wav", new string('a', 32)) { Seconds = 300 });
        _player.Calls.Clear();
    }

    private static Step ChannelStep(int channel, double up = 0, bool add = false) => new(Step.Channel, channel, 255, up, 0, 0) { Add = add };

    private int IdOf(string cue) => _desk.GetStack().Steps.Single(step => step.Cue == cue).Id;

    private int[] OnCues() => [.. _desk.GetPlayback().Stack.On.Select(id => int.Parse(_desk.GetStack().Steps.Single(step => step.Id == id).Cue.Split('.')[0], System.Globalization.CultureInfo.InvariantCulture))];

    [Fact]
    public void WhileLiveItGoesStraightToTheCueInItsUpTimeWithWhatIsOnThere()
    {
        _desk.AddStackStep(ChannelStep(1));
        _desk.AddStackStep(ChannelStep(2, add: true));
        _desk.AddStackStep(ChannelStep(3));
        _desk.AddStackStep(ChannelStep(4, add: true));
        _desk.AddStackStep(ChannelStep(5, up: 2, add: true));
        _desk.SetStackLive(true);
        _desk.Tick();
        Assert.Equal(255, _desk.GetOutput()[0]);

        _desk.StackGoTo(IdOf("5.0"));
        Assert.Equal([3, 4, 5], OnCues());   // from the top: 3 took 1 and 2 down, 4 and 5 add
        Assert.Equal("5.0", _desk.GetStack().Steps.Single(step => step.Id == _desk.GetPlayback().Stack.CurrentId).Cue);

        _time.Pass(1);
        _desk.Tick();
        byte[] output = _desk.GetOutput();
        Assert.Equal(0, output[0]);                     // cue 1 went (no down time)
        Assert.InRange(output[2], 120, 135);            // cue 3 comes back with cue 5: in its up time, 2 s
        Assert.InRange(output[4], 120, 135);            // cue 5 half way up
        Assert.Equal(0, output[1]);                     // cue 2 never played
    }

    [Fact]
    public void FromAStackThatIsOffItGoesLiveAtTheCueWithEveryFaderAtZeroFirst()
    {
        _desk.AddStackStep(ChannelStep(1));
        _desk.AddStackStep(ChannelStep(2));
        _desk.SetChannel(9, 200);   // a fader up by hand: going live takes it down, as Stack does

        _desk.StackGoTo(IdOf("2.0"));
        _desk.Tick();
        Assert.True(_desk.GetPlayback().Stack.Live);
        Assert.Equal([0, 255], _desk.GetOutput()[..2]);
        Assert.Equal(0, _desk.GetOutput()[8]);

        _desk.StackPlay();          // GO goes on from there, round to cue 1
        _desk.Tick();
        Assert.Equal([255, 0], _desk.GetOutput()[..2]);
    }

    [Fact]
    public void ASkippedCueOrOneThatIsGoneIsRefused()
    {
        _desk.AddStackStep(ChannelStep(1));
        _desk.AddStackStep(ChannelStep(2));
        _desk.SetStackStepDisabled(IdOf("2.0"), disabled: true);

        Assert.Contains("skipped", Assert.Throws<DeskException>(() => _desk.StackGoTo(IdOf("2.0"))).Message, StringComparison.Ordinal);
        Assert.Throws<DeskException>(() => _desk.StackGoTo(99));
        Assert.False(_desk.GetPlayback().Stack.Live);
    }

    // Cue 1 starts the music, which plays on (Continue) through cues 2 and 3 (light cues that add).
    private void MusicThroughThreeCues(SoundTime? atCue3 = null)
    {
        _desk.AddStackStep(new Step(Step.SoundTarget, 1, 255, 0, 0, 0) { Continue = true });
        _desk.AddStackStep(ChannelStep(2));
        _desk.AddStackStep(ChannelStep(3, add: true) with { At = atCue3 });
    }

    [Fact]
    public void AMusicThatPlaysGoesOnWhenTheStackGoesToACueItPlaysUnder()
    {
        MusicThroughThreeCues();
        _desk.SetStackLive(true);
        _desk.Tick();
        _player.Position[0] = 12;
        _desk.Tick();

        _desk.StackGoTo(IdOf("3.0"));
        _desk.Tick();
        Assert.Equal(["start 1"], _player.Calls);   // no new start, no jump
        Assert.Equal([1, 2, 3], OnCues());
    }

    [Fact]
    public void AMusicThatDoesNotPlayStartsWhereItWasTheLastTimeTheStackCameToThatCue()
    {
        MusicThroughThreeCues(atCue3: new SoundTime(1, 83));
        _desk.SetStackLive(true);
        _desk.Tick();
        _player.Position[0] = 31.5;
        _desk.Tick();
        _desk.StackPlay();          // cue 2 at 31.5 s of the music
        _desk.Tick();
        _player.Position[0] = 40.25;
        _desk.Tick();
        _desk.StackPlay();          // cue 3 at 40.25 s: noted, rather than its moment 83 s
        _desk.Tick();
        Assert.Equal(new Dictionary<int, double> { [1] = 31.5 }, _desk.GetCuePlaces()["2.0"]);
        Assert.Equal(new Dictionary<int, double> { [1] = 40.25 }, _desk.GetCuePlaces()["3.0"]);

        _desk.SetStackLive(false);  // the music stops with the stack
        _desk.Tick();
        _player.Calls.Clear();
        _desk.StackGoTo(IdOf("3.0"));
        _desk.Tick();
        Assert.Equal(["start 1", "seek 1 40.25"], _player.Calls);
        Assert.Equal([1, 2, 3], OnCues());   // the music plays on (Continue) under cue 2, and 3 adds
    }

    [Fact]
    public void WithoutAPlaceItStartsAtTheCuesOwnMomentOfItOrAtItsStart()
    {
        MusicThroughThreeCues(atCue3: new SoundTime(1, 83));
        _desk.StackGoTo(IdOf("3.0"));
        _desk.Tick();
        Assert.Equal(["start 1", "seek 1 83"], _player.Calls);

        _desk.SetStackLive(false);
        _desk.Tick();
        _player.Calls.Clear();
        _desk.StackGoTo(IdOf("2.0"));     // cue 2 has no moment of it, and the stack never came to it
        _desk.Tick();
        Assert.Equal(["start 1"], _player.Calls);
    }

    [Fact]
    public void ThePlacesAreKeptByCueNumberAndGoWithAnotherProject()
    {
        _desk.SetCuePlaces(new Dictionary<string, Dictionary<int, double>>
        {
            ["3"] = new() { [1] = 40.25, [600] = 1 },   // no sound 600: left out
            ["oops"] = new() { [1] = 2 },                // no cue number: left out
            ["4.1"] = new() { [2] = -1 },                // no place: left out
        });
        Assert.Equal(["3.0"], _desk.GetCuePlaces().Keys);
        Assert.Equal(40.25, _desk.GetCuePlaces()["3.0"][1]);

        _desk.ReplaceProject(new Desk().GetProject().Content);
        Assert.Empty(_desk.GetCuePlaces());
    }
}
