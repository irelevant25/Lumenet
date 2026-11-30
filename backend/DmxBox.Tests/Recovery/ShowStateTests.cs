using System.Text.Json;

namespace DmxBox.Tests.Recovery;

/// <summary>
/// The live state of a desk, taken as a show runs and put back into a new desk with the same project
/// after the desk program stopped: the output comes back as it was, the stack stands where it stood with
/// its fade going on from there, effects and clocks go on in their cycles, the sounds start again where
/// they stopped (coming in, or staying off), and the output is held until the show continues. Every
/// state goes through JSON, as it does through its file.
/// </summary>
public sealed class ShowStateTests
{
    private readonly ManualTime _time = new();
    private readonly Desk _desk;
    private readonly PretendSoundPlayer _player = new();

    public ShowStateTests()
    {
        _desk = new Desk(_time);
        _desk.UseSoundPlayer(_player);
    }

    private static Step ChannelStep(int channel, double up = 0, bool add = false) => new(Step.Channel, channel, 255, up, 0, 0) { Add = add };

    // The desk program after the crash: a new desk with the same project, its own clock, some time later.
    private (Desk Desk, ManualTime Time, PretendSoundPlayer Player) Restart()
    {
        var time = new ManualTime();
        time.Pass(500);   // the new program's own seconds: they count from another start
        var desk = new Desk(time);
        var player = new PretendSoundPlayer();
        desk.UseSoundPlayer(player);
        desk.ReplaceProject(_desk.GetProject().Content);
        return (desk, time, player);
    }

    // The state as its file has it, and back.
    private static ShowState ThroughJson(ShowState? state)
    {
        Assert.NotNull(state);
        return JsonSerializer.Deserialize<ShowState>(JsonSerializer.Serialize(state))!;
    }

    private static string CueOf(Desk desk, int? id) => desk.GetStack().Steps.Single(step => step.Id == id).Cue;

    [Fact]
    public void ADeskWithNothingUpAndTheStackOffHasNothingToContinue()
    {
        _desk.AddStackStep(ChannelStep(1));
        Assert.Null(_desk.TakeShowState());

        _desk.SetChannel(4, 1);
        Assert.NotNull(_desk.TakeShowState());
    }

    [Fact]
    public void TheStackComesBackLiveWhereItStoodWithTheFadersAndTheOutputAsTheyWere()
    {
        _desk.SetUniverses(2);
        _desk.AddStackStep(ChannelStep(1));
        _desk.AddStackStep(ChannelStep(2, add: true));
        _desk.AddStackStep(ChannelStep(600, add: true));
        _desk.SetStackLive(true);
        _desk.StackPlay();
        _desk.Tick();
        _desk.StackPlay();
        _desk.Tick();
        _desk.SetChannel(9, 77);   // a hand on a fader too
        _desk.SetMaster(200);
        _desk.SetRate(on: false, 128);
        byte[] before = _desk.GetOutput();
        ShowState state = ThroughJson(_desk.TakeShowState());

        (Desk desk, _, _) = Restart();
        desk.RestoreShowState(state, soundFade: 1);
        Assert.Equal(before, desk.GetOutput());
        Playback playback = desk.GetPlayback();
        Assert.True(playback.Stack.Live);
        Assert.Equal("3.0", CueOf(desk, playback.Stack.CurrentId));
        Assert.Equal(["1.0", "2.0", "3.0"], playback.Stack.On.Select(id => CueOf(desk, id)));
        Assert.Equal((200, 128.0), (desk.GetState().Master, desk.GetState().Bpm));
        Assert.Throws<DeskException>(() => desk.SetChannelNote(1, "x"));   // live: locked again

        desk.StackPlay();          // GO goes on from there: round to cue 1, which takes the rest down
        desk.Tick();
        Assert.Equal([200, 0], desk.GetOutput()[..2]);   // under the master at 200
    }

    [Fact]
    public void AFadeThatRanGoesOnFromWhereItStood()
    {
        _desk.AddStackStep(ChannelStep(1));
        _desk.AddStackStep(ChannelStep(2, up: 4));
        _desk.SetStackLive(true);
        _desk.Tick();
        _desk.StackPlay();
        _time.Pass(1);
        _desk.Tick();
        byte[] before = _desk.GetOutput();
        Assert.InRange(before[1], 60, 70);   // a quarter of the way up
        ShowState state = ThroughJson(_desk.TakeShowState());

        (Desk desk, ManualTime time, _) = Restart();
        desk.RestoreShowState(state, soundFade: 1);
        desk.Tick();
        Assert.Equal(before[..2], desk.GetOutput()[..2]);   // as if no time had passed
        time.Pass(1.5);
        desk.Tick();
        Assert.InRange(desk.GetOutput()[1], 155, 165);       // 2.5 of 4 s
        time.Pass(1.5);
        desk.Tick();
        Assert.Equal([0, 255], desk.GetOutput()[..2]);
        Assert.Equal("holding", desk.GetPlayback().Stack.State);
    }

    [Fact]
    public void ASoundThatPlayedStartsAgainWhereItStoppedAndComesInOrStaysOff()
    {
        _desk.SetSound(new Sound(1, "Music", "music.wav", new string('a', 32)) { Seconds = 300 });
        _desk.AddStackStep(new Step(Step.SoundTarget, 1, 200, 0, 0, 0) { Continue = true });
        _desk.SetStackLive(true);
        _desk.Tick();
        _player.Position[0] = 42.5;
        _desk.Tick();
        ShowState state = ThroughJson(_desk.TakeShowState());

        (Desk desk, ManualTime time, PretendSoundPlayer player) = Restart();
        desk.RestoreShowState(state, soundFade: 1);
        time.Pass(0.5);
        desk.Tick();
        Assert.Equal(["start 1", "seek 1 42.5"], player.Calls.Where(call => !call.StartsWith("master", StringComparison.Ordinal)));
        Assert.InRange(desk.GetSoundPlayback(1).Level, 95, 105);   // half way up to 200 in 1 s
        time.Pass(0.6);
        desk.Tick();
        Assert.Equal(200, desk.GetSoundPlayback(1).Level);

        (Desk quiet, _, PretendSoundPlayer quietPlayer) = Restart();
        quiet.RestoreShowState(state, soundFade: StartOptions.SoundsOff);
        quiet.Tick();
        Assert.DoesNotContain(quietPlayer.Calls, call => call.StartsWith("start", StringComparison.Ordinal));
        Assert.Equal(0, quiet.GetSoundPlayback(1).Level);
        Assert.True(quiet.GetPlayback().Stack.Live);
    }

    [Fact]
    public void ASoundTheStackHadPausedStartsPausedAndGoesOnWithGo()
    {
        _desk.SetSound(new Sound(1, "Music", "music.wav", new string('a', 32)) { Seconds = 300 });
        _desk.AddStackStep(new Step(Step.SoundTarget, 1, 255, 0, 0, 0));
        _desk.SetStackLive(true);
        _desk.Tick();
        _player.Position[0] = 10;
        _desk.Tick();
        _desk.StackPause();
        ShowState state = ThroughJson(_desk.TakeShowState());

        (Desk desk, _, PretendSoundPlayer player) = Restart();
        desk.RestoreShowState(state, soundFade: 0);
        desk.Tick();
        Assert.Equal(["start 1", "seek 1 10", "pause 1"], player.Calls.Where(call => !call.StartsWith("master", StringComparison.Ordinal)));
        Assert.True(desk.GetPlayback().Stack.Paused);

        desk.StackPlay();
        Assert.Contains("resume 1", player.Calls);
    }

    [Fact]
    public void EffectsAndClocksGoOnInTheirCyclesFromWhereTheyStood()
    {
        _desk.SetStage(EffectRuleTests.Plan(EffectRuleTests.Par()));
        _desk.SetEffect(new Effect(1, "Pulse", Effect.IntensityKind, "pulse") { Lights = [1], Speed = 60, Spread = 0 });
        _desk.SetEffectControl(1, "level", 100);
        _desk.SetConsole(new ConsolePlan([new ConsolePage("Opener", [new ConsoleControl(1, ConsoleControl.ClockKind, 1, 1, 3, 1) { Show = ConsoleControl.Since }])]));
        _desk.PressConsoleClock(1);
        _time.Pass(0.3);
        _desk.Tick();
        byte[] before = _desk.GetOutput();
        ShowState state = ThroughJson(_desk.TakeShowState());

        (Desk desk, ManualTime time, _) = Restart();
        desk.RestoreShowState(state, soundFade: 1);
        desk.Tick();
        Assert.Equal(before[0], desk.GetOutput()[0]);
        Assert.Equal(0.3, desk.GetConsoleClocks().Single().Seconds, 3);

        _time.Pass(0.2);
        _desk.Tick();
        time.Pass(0.2);
        desk.Tick();
        Assert.Equal(_desk.GetOutput()[0], desk.GetOutput()[0]);   // the same moment of the cycle
        Assert.Equal(0.5, desk.GetConsoleClocks().Single().Seconds, 3);
    }

    [Fact]
    public void AHeldOutputIsReleasedAtOnceOrWithTheLightComingBackIn()
    {
        _desk.SetChannel(1, 200);
        _desk.HoldOutput();
        Assert.True(_desk.OutputHeld);

        _desk.ReleaseOutput(fadeIn: 2);
        Assert.False(_desk.OutputHeld);
        Assert.Equal(0, _desk.GetOutput()[0]);
        _time.Pass(1);
        Assert.InRange(_desk.GetOutput()[0], 99, 101);
        Assert.True(_desk.Animating);
        _time.Pass(1);
        Assert.Equal(200, _desk.GetOutput()[0]);
        Assert.False(_desk.Animating);
    }

    [Fact]
    public void WhatTheProjectHasNoMoreIsLeftOut()
    {
        _desk.AddStackStep(ChannelStep(1));
        _desk.AddStackStep(ChannelStep(2));
        _desk.SetStackLive(true);
        _desk.StackPlay();
        _desk.Tick();
        ShowState state = ThroughJson(_desk.TakeShowState());
        state.Stack.Current = "9.0";
        state.Stack.On = ["9.0"];
        state.Effects.Add(new EffectRunState(5, true, 255, false, 0, 0, 0, 0, 30, 100, 100, 0, 0, 1));

        (Desk desk, _, _) = Restart();
        desk.RestoreShowState(state, soundFade: 1);
        Playback playback = desk.GetPlayback();
        Assert.True(playback.Stack.Live);
        Assert.Null(playback.Stack.CurrentId);
        Assert.Empty(playback.Stack.On);
        Assert.DoesNotContain(desk.GetState().Effects, effect => effect.Number == 5 && effect.Running);
    }
}
