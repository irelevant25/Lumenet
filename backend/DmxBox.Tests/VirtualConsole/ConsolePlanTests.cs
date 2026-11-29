namespace DmxBox.Tests.VirtualConsole;

/// <summary>The console: what a plan can hold, the desk that keeps it and its clocks, and the project file.</summary>
public sealed class ConsolePlanTests
{
    private readonly ManualTime _time = new();
    private readonly Desk _desk;

    public ConsolePlanTests()
    {
        _desk = new Desk(_time);
    }

    private static ConsoleControl Button(int id, int x, int y, string label = "", string group = "", ConsoleTarget? target = null) =>
        new(id, ConsoleControl.ButtonKind, x, y, 1, 1)
        {
            Label = label,
            Group = group,
            Targets = [target ?? new ConsoleTarget(ConsoleTarget.MemoryKind, id)],
        };

    private static ConsoleControl Clock(int id, int x, int y, string show, string group = "") =>
        new(id, ConsoleControl.ClockKind, x, y, 3, 1) { Show = show, Group = group };

    private static ConsolePlan Plan(params ConsoleControl[] controls) => new([new ConsolePage("Opener", controls)]);

    [Fact]
    public void ACheckedPlanKeepsItsNamesAndKindsTidy()
    {
        ConsolePlan plan = new ConsolePlan(
        [
            new ConsolePage("  Opener ",
            [
                new ConsoleControl(3, " Button ", 2, 1, 1, 1)
                {
                    Label = " Chorus ",
                    Color = "#FF5247",
                    Mode = " Flash",
                    Group = " Looks ",
                    Targets = [new ConsoleTarget(" Memory ", 3)],
                },
                new ConsoleControl(4, "matrix", 1, 2, 3, 2)
                {
                    Targets = [new ConsoleTarget("group", 1), new ConsoleTarget("fixture", 2)],
                    Colors = [new ConsoleSwatch(" Red ", "#FF3B30"), new ConsoleSwatch("Blue", "#4aa3ff")],
                },
                new ConsoleControl(5, "clock", 4, 2, 3, 1) { Show = "Countdown", Size = "LARGE", Seconds = 90 },
            ]),
        ]).Checked();

        ConsolePage page = Assert.Single(plan.Pages);
        Assert.Equal("Opener", page.Name);
        ConsoleControl button = page.Controls[0];
        Assert.Equal((ConsoleControl.ButtonKind, "Chorus", "#ff5247", ConsoleControl.Flash, "Looks"), (button.Kind, button.Label, button.Color, button.Mode, button.Group));
        Assert.Equal(new ConsoleTarget(ConsoleTarget.MemoryKind, 3), Assert.Single(button.Targets));
        Assert.Equal(new ConsoleSwatch("Red", "#ff3b30"), page.Controls[1].Colors[0]);
        Assert.Equal((ConsoleControl.Countdown, ConsoleControl.Large), (page.Controls[2].Show, page.Controls[2].Size));
        Assert.Equal((page.Controls[1], 1), plan.Find(4));
        Assert.Null(plan.Find(9));
    }

    [Fact]
    public void AClockShowsHoursMinutesOrSecondsAllThreeAtFirst()
    {
        Assert.Equal(ConsoleControl.AllUnits, Clock(1, 1, 1, ConsoleControl.Time).Checked("a clock").Units);
        Assert.Equal("hm", (Clock(1, 1, 1, ConsoleControl.Time) with { Units = " MH " }).Checked("a clock").Units);   // in their order

        var none = Assert.Throws<DeskException>(() => (Clock(1, 1, 1, ConsoleControl.Since) with { Units = "" }).Checked("the clock"));
        Assert.Equal("A clock shows hours (h), minutes (m) or seconds (s), at least one of them; the clock is to show \"\".", none.Message);
        Assert.Throws<DeskException>(() => (Clock(1, 1, 1, ConsoleControl.Since) with { Units = "hx" }).Checked("the clock"));
    }

    [Fact]
    public void TheGroupsAreAListWithEveryGroupAControlNames()
    {
        // The list first, tidied and each once; then the groups the controls name that it lacks.
        ConsolePlan plan = (Plan(Button(1, 1, 1, group: "Looks"), Clock(2, 2, 1, ConsoleControl.Since, "Song"), Button(3, 5, 1, group: "Looks"))
            with { Groups = [" Heads ", "", "Heads", "Looks"] }).Checked();
        Assert.Equal(["Heads", "Looks", "Song"], plan.Groups);

        // A group may have no buttons yet; a name has 24 characters at most, and there are 64 groups at most.
        Assert.Equal(["Empty"], (ConsolePlan.Empty with { Groups = ["Empty"] }).Checked().Groups);
        var tooLong = Assert.Throws<DeskException>(() => (ConsolePlan.Empty with { Groups = [new string('x', 25)] }).Checked());
        Assert.Equal("A group of the console has a name of 25 characters; it can have 24.", tooLong.Message);
        var tooMany = Assert.Throws<DeskException>(() => (ConsolePlan.Empty with { Groups = [.. Enumerable.Range(1, 65).Select(number => $"Group {number}")] }).Checked());
        Assert.Equal("The console has 65 groups; it can have 64.", tooMany.Message);
    }

    [Theory]
    [InlineData(17, 1, 1, 1, "The button \"Intro\" on page 1 of the console does not lie on its page: a page is 16 squares across and 10 down.")]
    [InlineData(15, 1, 3, 1, "The button \"Intro\" on page 1 of the console does not lie on its page: a page is 16 squares across and 10 down.")]
    [InlineData(1, 10, 1, 2, "The button \"Intro\" on page 1 of the console does not lie on its page: a page is 16 squares across and 10 down.")]
    [InlineData(0, 1, 1, 1, "The button \"Intro\" on page 1 of the console does not lie on its page: a page is 16 squares across and 10 down.")]
    [InlineData(1, 1, 0, 1, "The button \"Intro\" on page 1 of the console does not lie on its page: a page is 16 squares across and 10 down.")]
    public void AControlMustLieOnItsPage(int x, int y, int width, int height, string message)
    {
        ConsoleControl button = Button(1, x, y, "Intro") with { Width = width, Height = height };
        Assert.Equal(message, Assert.Throws<DeskException>(() => Plan(button).Checked()).Message);
        Assert.NotNull(Plan(Button(1, 16, 10)).Checked());
    }

    [Fact]
    public void ControlsMayNotLieOverEachOtherAndHaveTheirOwnNumbers()
    {
        Assert.Equal(
            "The button \"Intro\" and the slider at 2, 1 on page 1 of the console lie over each other.",
            Assert.Throws<DeskException>(() => Plan(
                Button(1, 3, 2, "Intro"),
                new ConsoleControl(2, ConsoleControl.SliderKind, 2, 1, 2, 4) { Targets = [new ConsoleTarget("master", 0)] }).Checked()).Message);
        Assert.Equal(
            "Two controls of the console have the same number, 1.",
            Assert.Throws<DeskException>(() => new ConsolePlan(
                [new ConsolePage("A", [Button(1, 1, 1)]), new ConsolePage("B", [Button(1, 1, 1)])]).Checked()).Message);
        Assert.Equal(
            "Control 1 of page 1 of the console needs a number of 1 or more.",
            Assert.Throws<DeskException>(() => Plan(Button(0, 1, 1)).Checked()).Message);
        Assert.Equal(
            "The console has 33 pages; there can be 32.",
            Assert.Throws<DeskException>(() => new ConsolePlan([.. Enumerable.Range(1, 33).Select(page => new ConsolePage("", []))]).Checked()).Message);
    }

    [Fact]
    public void EachKindDrivesWhatItCan()
    {
        static string Refusal(ConsoleControl control) => Assert.Throws<DeskException>(() => Plan(control).Checked()).Message;

        Assert.Equal(
            "The button \"Two\" on page 1 of the console drives 2 things; it drives 1 thing.",
            Refusal(Button(1, 1, 1, "Two") with { Targets = [new ConsoleTarget("memory", 1), new ConsoleTarget("memory", 2)] }));
        Assert.Equal(
            "The button \"Master\" on page 1 of the console cannot drive the master.",
            Refusal(Button(1, 1, 1, "Master", target: new ConsoleTarget("master", 0))));
        Assert.Equal(
            "The knob at 1, 1 on page 1 of the console cannot move a key of the desk: a slider or a knob moves faders.",
            Refusal(new ConsoleControl(1, ConsoleControl.KnobKind, 1, 1, 2, 2) { Targets = [new ConsoleTarget("key", 0) { Key = "stack.play" }] }));
        Assert.Equal(
            "The pad at 1, 1 on page 1 of the console plays lights or groups of lights, not a memory.",
            Refusal(new ConsoleControl(1, ConsoleControl.PadKind, 1, 1, 3, 3) { Targets = [new ConsoleTarget("memory", 1)] }));
        Assert.Equal(
            "The clock at 1, 1 on page 1 of the console drives nothing, so it cannot drive a memory.",
            Refusal(Clock(1, 1, 1, ConsoleControl.Time) with { Targets = [new ConsoleTarget("memory", 1)] }));
        Assert.Equal(
            "The matrix at 1, 1 on page 1 of the console is 3 by 1 squares; with 1 rows and 1 colors it is 2 by 1 (a square for each row's name).",
            Refusal(new ConsoleControl(1, ConsoleControl.MatrixKind, 1, 1, 3, 1)
            {
                Targets = [new ConsoleTarget("group", 1)],
                Colors = [new ConsoleSwatch("Red", "#ff3b30")],
            }));
        Assert.Equal(
            "Only a matrix has colors of its own, and the button at 1, 1 on page 1 of the console is none.",
            Refusal(Button(1, 1, 1) with { Colors = [new ConsoleSwatch("Red", "#ff3b30")] }));
        Assert.Equal(
            "The console has a control of a kind it does not know, \"dial\".",
            Refusal(new ConsoleControl(1, "dial", 1, 1, 1, 1)));
    }

    [Fact]
    public void WhatAControlDrivesMustBeThere()
    {
        static string Refusal(ConsoleTarget target) =>
            Assert.Throws<DeskException>(() => Plan(Button(1, 1, 1, "Key", target: target)).Checked()).Message;

        Assert.Equal(
            "The button \"Key\" on page 1 of the console drives a memory numbered 129; they are numbered 1 to 128.",
            Refusal(new ConsoleTarget("memory", 129)));
        Assert.Equal(
            "The button \"Key\" on page 1 of the console drives a channel numbered 4097; they are numbered 1 to 4096.",
            Refusal(new ConsoleTarget("channel", 4097)));
        Assert.Equal(
            "The button \"Key\" on page 1 of the console names a key of the desk that there is none of: \"Stack Play\".",
            Refusal(new ConsoleTarget("key", 0) { Key = "Stack Play" }));
        Assert.Equal(
            "The button \"Key\" on page 1 of the console gives a key of the desk the number 3, and it has none.",
            Refusal(new ConsoleTarget("key", 3) { Key = "stack.play" }));
        Assert.Equal(
            "The button \"Key\" on page 1 of the console puts a channel at 0; it can put it at 1 to 255.",
            Refusal(new ConsoleTarget("channel", 5) { Value = 0 }));
        Assert.Equal(
            "The button \"Key\" on page 1 of the console is to drive \"dimmer\", which the console does not know.",
            Refusal(new ConsoleTarget("dimmer", 1)));

        // A group or a light that the plan does not have (any more) is no fault: it plays nothing.
        Assert.NotNull(Plan(Button(1, 1, 1, target: new ConsoleTarget("group", 0))).Checked());
    }

    [Fact]
    public void LabelsColorsAndSettingsAreChecked()
    {
        static string Refusal(ConsoleControl control) => Assert.Throws<DeskException>(() => Plan(control).Checked()).Message;

        Assert.Equal(
            "The label of the button \"abcdefghijklmnopqrstuvwxy\" on page 1 of the console has 25 characters; it can have 24.",
            Refusal(Button(1, 1, 1, "abcdefghijklmnopqrstuvwxy")));
        Assert.Equal(
            "The color of the button at 1, 1 on page 1 of the console is no color like #3ddc84: \"red\".",
            Refusal(Button(1, 1, 1) with { Color = "red" }));
        Assert.Equal(
            "A button switches on and off, flashes, solos or flashes on the beat; the button at 1, 1 on page 1 of the console is to \"blink\".",
            Refusal(Button(1, 1, 1) with { Mode = "blink" }));
        Assert.Equal(
            "A clock shows the time, the time since a key, or a countdown; the clock at 1, 1 on page 1 of the console is to show \"date\".",
            Refusal(Clock(1, 1, 1, "date")));
        Assert.Equal(
            "A countdown runs 1 second to a day; the clock at 1, 1 on page 1 of the console is to run 0 seconds.",
            Refusal(Clock(1, 1, 1, ConsoleControl.Countdown) with { Seconds = 0 }));
        Assert.Equal(
            "The lettering of the label at 1, 1 on page 1 of the console can be small, medium or large, not \"huge\".",
            Refusal(new ConsoleControl(1, ConsoleControl.LabelKind, 1, 1, 3, 1) { Size = "huge" }));
        Assert.Equal(
            "Page 1 of the console has a name of 25 characters; it can have 24.",
            Assert.Throws<DeskException>(() => new ConsolePlan([new ConsolePage(new string('x', 25), [])]).Checked()).Message);
    }

    [Fact]
    public void TheDeskKeepsTheConsoleWithTheProject()
    {
        long before = _desk.ProjectChanges;
        Assert.Same(ConsolePlan.Empty, _desk.ConsolePlan);

        Assert.True(_desk.SetConsole(Plan(Button(1, 1, 1, " Intro "))));
        Assert.Equal("Intro", _desk.ConsolePlan.Pages[0].Controls[0].Label);
        Assert.Equal(before + 1, _desk.ProjectChanges);
        Assert.False(_desk.SetConsole(Plan(Button(1, 1, 1, "Intro"))));   // the same: no change
        Assert.Equal(before + 1, _desk.ProjectChanges);
        Assert.Same(_desk.ConsolePlan, _desk.GetProject().Content.Console);

        Assert.Equal("The console is missing.", Assert.Throws<DeskException>(() => _desk.SetConsole(null)).Message);

        _desk.StartNewProject();
        Assert.Empty(_desk.ConsolePlan.Pages);

        ProjectContent project = _desk.GetProject().Content with { Console = Plan(Button(7, 2, 2)).Checked() };
        _desk.ReplaceProject(project);
        Assert.Equal(7, _desk.ConsolePlan.Pages[0].Controls[0].Id);
        _desk.ReplaceProject(project with { Console = null });
        Assert.Empty(_desk.ConsolePlan.Pages);
    }

    [Fact]
    public void TheConsoleIsLockedWhileTheStackIsLive()
    {
        _desk.AddStackStep(new Step("channel", 1, 255, 0, 0, 0));
        _desk.SetStackLive(true);

        var error = Assert.Throws<DeskException>(() => _desk.SetConsole(Plan(Button(1, 1, 1))));
        Assert.Equal("The stack is live, so nothing that is stored can be changed. Switch Stack off first.", error.Message);
    }

    [Fact]
    public void ClocksRunFromWhenTheyWereStarted()
    {
        _desk.SetConsole(Plan(
            Button(1, 1, 1, "Chorus", "Looks"),
            Clock(2, 2, 1, ConsoleControl.Since, "Looks"),
            Clock(3, 5, 1, ConsoleControl.Countdown, "Looks"),
            Clock(4, 8, 1, ConsoleControl.Time, "Looks"),
            Clock(5, 11, 1, ConsoleControl.Since, "Songs")));
        Assert.Empty(_desk.GetConsoleClocks());

        _time.Pass(10);
        Assert.True(_desk.StartConsoleClocks(" Looks "));
        _time.Pass(2.5);
        Assert.Equal([new ConsoleClock(2, 2.5, false), new ConsoleClock(3, 2.5, false)], _desk.GetConsoleClocks());

        // A click starts a clock at its start; the time of day and what is no clock do not start.
        Assert.True(_desk.PressConsoleClock(5));
        Assert.False(_desk.PressConsoleClock(4));
        Assert.False(_desk.PressConsoleClock(1));
        Assert.False(_desk.StartConsoleClocks("Nobody"));
        _time.Pass(1);
        Assert.Equal([new ConsoleClock(2, 3.5, false), new ConsoleClock(3, 3.5, false), new ConsoleClock(5, 1, false)], _desk.GetConsoleClocks());

        // A clock that goes, or shows the time of day now, stops; one that stays runs on.
        _desk.SetConsole(Plan(Clock(2, 2, 1, ConsoleControl.Since, "Looks"), Clock(3, 5, 1, ConsoleControl.Time)));
        Assert.Equal([new ConsoleClock(2, 3.5, false)], _desk.GetConsoleClocks());

        _desk.StartNewProject();
        Assert.Empty(_desk.GetConsoleClocks());
    }

    [Fact]
    public void AClickPausesAClockAndLetsItGoOnAndHoldingItPutsItBack()
    {
        _desk.SetConsole(Plan(
            Button(1, 1, 1, "Chorus", "Looks"),
            Clock(2, 2, 1, ConsoleControl.Countdown, "Looks") with { Seconds = 1200 },
            Clock(3, 5, 1, ConsoleControl.Since)));

        // Started, then paused where it is: the time stands still; a click lets it go on from there.
        Assert.True(_desk.PressConsoleClock(2));
        _time.Pass(4);
        Assert.True(_desk.PressConsoleClock(2));
        _time.Pass(60);
        Assert.Equal([new ConsoleClock(2, 4, true)], _desk.GetConsoleClocks());
        Assert.True(_desk.PressConsoleClock(2));
        _time.Pass(1);
        Assert.Equal([new ConsoleClock(2, 5, false)], _desk.GetConsoleClocks());

        // A key of its group starts it from 0 again, also while it is paused.
        Assert.True(_desk.PressConsoleClock(2));
        Assert.True(_desk.StartConsoleClocks("Looks"));
        _time.Pass(2);
        Assert.Equal([new ConsoleClock(2, 2, false)], _desk.GetConsoleClocks());

        // Held, it goes back to its start and stays there; one never started has nothing to put back.
        Assert.True(_desk.ResetConsoleClock(2));
        Assert.False(_desk.ResetConsoleClock(2));
        Assert.False(_desk.ResetConsoleClock(3));
        Assert.False(_desk.ResetConsoleClock(1));
        _time.Pass(5);
        Assert.Empty(_desk.GetConsoleClocks());
    }

    [Fact]
    public void AClockWhoseClickOrHoldIsOffDoesNotTakeIt()
    {
        _desk.SetConsole(Plan(
            Clock(2, 1, 1, ConsoleControl.Countdown, "Looks") with { Click = false },
            Clock(3, 4, 1, ConsoleControl.Since) with { Hold = false }));

        // Without its click, only a key of its group starts it, and a hold still puts it back.
        Assert.False(_desk.PressConsoleClock(2));
        Assert.True(_desk.StartConsoleClocks("Looks"));
        Assert.True(_desk.ResetConsoleClock(2));

        // Without its hold, a click starts and pauses it, and nothing puts it back.
        Assert.True(_desk.PressConsoleClock(3));
        Assert.False(_desk.ResetConsoleClock(3));
        Assert.True(_desk.PressConsoleClock(3));
        Assert.Equal([new ConsoleClock(3, 0, true)], _desk.GetConsoleClocks());
    }

    [Fact]
    public void ButtonsOfTheBeatAreLitOneOfAGroupAtATime()
    {
        static ConsoleControl BeatButton(int id, int x, string group = "") => Button(id, x, 1, group: group) with { Mode = ConsoleControl.Beat };
        _desk.SetConsole(Plan(
            BeatButton(1, 1, "Strobes"),
            BeatButton(2, 2, "Strobes"),
            BeatButton(3, 3),
            Button(4, 4, 1, group: "Strobes")));
        Assert.Empty(_desk.GetConsoleBeats());

        Assert.True(_desk.SetConsoleBeat(1, true));
        Assert.True(_desk.SetConsoleBeat(3, true));
        Assert.False(_desk.SetConsoleBeat(3, true));
        Assert.False(_desk.SetConsoleBeat(4, true));   // no button of the beat
        Assert.False(_desk.SetConsoleBeat(9, true));
        Assert.Equal([1, 3], _desk.GetConsoleBeats());

        // Lit, one puts out the other of its group; out is out.
        Assert.True(_desk.SetConsoleBeat(2, true));
        Assert.Equal([2, 3], _desk.GetConsoleBeats());
        Assert.True(_desk.SetConsoleBeat(3, false));
        Assert.False(_desk.SetConsoleBeat(3, false));

        // One that is gone, or no more of the beat, goes out; a project new or opened has none lit.
        _desk.SetConsole(Plan(BeatButton(1, 1, "Strobes"), Button(2, 2, 1, group: "Strobes")));
        Assert.Empty(_desk.GetConsoleBeats());
        Assert.True(_desk.SetConsoleBeat(1, true));
        _desk.StartNewProject();
        Assert.Empty(_desk.GetConsoleBeats());
    }

    [Fact]
    public void TheProjectFileHoldsTheConsoleWithLightsAndGroupsByTheirPlaces()
    {
        // Lights 4 and 9 and groups 7 and 8 stand second and first in the plan's lists.
        StagePlan stage = new StagePlan(16, 10, [new StageLight(9, "Head", 1, "PT", null, 1, 1, 0), new StageLight(4, "Wash", 3, "RGB", null, 2, 1, 0)])
        {
            Groups = [new LightGroup(8, "Washes", [4]), new LightGroup(7, "Heads", [9])],
        }.Checked();
        ConsolePlan console = new ConsolePlan(
        [
            new ConsolePage("Opener",
            [
                Button(1, 1, 1, "Intro", "Looks") with { Color = "#ff5247", Mode = ConsoleControl.Flash },
                Button(2, 2, 1, "GO", target: new ConsoleTarget("key", 0) { Key = "stack.play" }),
                Button(3, 3, 1, "Half", target: new ConsoleTarget("channel", 5) { Value = 128 }),
                new ConsoleControl(4, ConsoleControl.MatrixKind, 1, 2, 3, 3)
                {
                    Targets = [new ConsoleTarget("group", 7), new ConsoleTarget("group", 8), new ConsoleTarget("group", 99)],
                    Colors = [new ConsoleSwatch("Red", "#ff3b30"), new ConsoleSwatch("Blue", "#4aa3ff")],
                },
                new ConsoleControl(5, ConsoleControl.PadKind, 5, 2, 3, 3) { Targets = [new ConsoleTarget("fixture", 9)] },
                new ConsoleControl(6, ConsoleControl.SliderKind, 9, 2, 2, 4)
                {
                    Targets = [new ConsoleTarget("master", 0), new ConsoleTarget("effect-speed", 3)],
                },
                Clock(7, 1, 10, ConsoleControl.Countdown, "Looks") with { Seconds = 600, Size = ConsoleControl.Large, Units = "ms" },
            ]),
            new ConsolePage("", []),
        ]) { Groups = ["Heads"] }.Checked();
        ProjectContent project = _desk.GetProject().Content with { Stage = stage, Console = console };

        string text = ProjectFormat.WriteText(project);
        Assert.Contains("\"version\": 12", text);
        Assert.Contains("\"console\":", text);

        ProjectContent read = ProjectFormat.ReadText(text);
        ConsoleControl[] controls = read.Console!.Pages[0].Controls;
        Assert.Equal(2, read.Console.Pages.Length);
        Assert.Equal(["Heads", "Looks"], read.Console.Groups);   // a group without buttons yet too
        Assert.Equal([new ConsoleTarget("group", 2), new ConsoleTarget("group", 1), new ConsoleTarget("group", 0)], controls[3].Targets);
        Assert.Equal(new ConsoleTarget("fixture", 1), controls[4].Targets[0]);

        // Apart from the lights and groups, which are numbered by their places now, it is the same console.
        ConsoleControl[] written = console.Pages[0].Controls;
        Assert.Equal(written[..3].Select(Describe), controls[..3].Select(Describe));
        Assert.Equal(written[5..].Select(Describe), controls[5..].Select(Describe));
        Assert.Equal(written[3] with { Targets = [] }, controls[3] with { Targets = [] }, new SameControl());

        // A project without a console says the version it said before, and has no console in its file.
        string without = ProjectFormat.WriteText(project with { Console = ConsolePlan.Empty });
        Assert.DoesNotContain("console", without);
        Assert.DoesNotContain("\"version\": 12", without);
        Assert.Empty(ProjectFormat.ReadText(without).Console?.Pages ?? []);
    }

    [Fact]
    public void AConsoleInAFileIsCheckedAsOneOfTheUi()
    {
        const string start = """{ "format": "lumenet-project", "version": 12, "memories": [] """;
        var error = Assert.Throws<InvalidDataException>(() => ProjectFormat.ReadText(start + """
            , "console": { "pages": [ { "name": "A", "controls": [
                { "id": 1, "kind": "button", "x": 1, "y": 1, "width": 1, "height": 1, "targets": [ { "kind": "memory", "number": 200 } ] } ] } ] } }
            """));
        Assert.Equal(
            "The console in the file cannot be used. The button at 1, 1 on page 1 of the console drives a memory numbered 200; they are numbered 1 to 128.",
            error.Message);

        // What a file leaves out is what a new control has.
        ConsoleControl clock = ProjectFormat.ReadText(start + """
            , "console": { "pages": [ { "controls": [ { "id": 3, "kind": "clock", "x": 2, "y": 2, "width": 3 } ] } ] } }
            """).Console!.Pages[0].Controls[0];
        Assert.Equal(new ConsoleControl(3, ConsoleControl.ClockKind, 2, 2, 3, 1).Checked("a clock"), clock, new SameControl());
    }

    [Fact]
    public void SoundToLightIsAControlThatDrivesNothingAndItsProjectSaysVersion13()
    {
        ConsoleControl music = new ConsoleControl(9, " MUSIC ", 1, 1, 3, 2).Checked("a control");
        Assert.Equal(ConsoleControl.MusicKind, music.Kind);

        DeskException refusal = Assert.Throws<DeskException>(
            () => (new ConsoleControl(9, ConsoleControl.MusicKind, 1, 1, 3, 2) { Targets = [new ConsoleTarget("memory", 1)] }).Checked("the sound to light"));
        Assert.Contains("drives nothing", refusal.Message, StringComparison.Ordinal);

        // An older program cannot read the kind: a project with one says version 13; without, as before.
        ProjectContent project = _desk.GetProject().Content with { Console = Plan(music).Checked() };
        Assert.Contains("\"version\": 13", ProjectFormat.WriteText(project), StringComparison.Ordinal);
        Assert.Equal(ConsoleControl.MusicKind, ProjectFormat.ReadText(ProjectFormat.WriteText(project)).Console!.Pages[0].Controls[0].Kind);
        Assert.Contains("\"version\": 12", ProjectFormat.WriteText(project with { Console = Plan(Button(1, 1, 1)).Checked() }), StringComparison.Ordinal);
    }

    [Fact]
    public void ASoundToLightHasItsInputAndItsTempoAndAButtonOfTheBeatFollowsOne()
    {
        ConsoleControl music = new ConsoleControl(9, ConsoleControl.MusicKind, 1, 1, 3, 2) { Input = "  Line In (USB Audio)  ", Tempo = false }.Checked("a control");
        Assert.Equal(("Line In (USB Audio)", false), (music.Input, music.Tempo));

        ConsoleControl beat = Button(10, 5, 1) with { Mode = " BEAT ", Every = 4, Music = 9 };
        ConsoleControl strobe = Button(11, 6, 1) with { Mode = ConsoleControl.Beat };
        ConsolePlan plan = Plan(music, beat, strobe).Checked();
        Assert.Equal(ConsoleControl.Beat, plan.Pages[0].Controls[1].Mode);
        Assert.Same(plan.Pages[0].Controls[0], plan.SoundToLightOf(plan.Pages[0].Controls[1]));
        Assert.Same(plan.Pages[0].Controls[0], plan.SoundToLightOf(plan.Pages[0].Controls[2]));   // 0: the first of the console
        Assert.Null(Plan(strobe).Checked().SoundToLightOf(strobe));

        Assert.Contains("every beat, every 2nd or every 4th", Assert.Throws<DeskException>(() => (beat with { Every = 3 }).Checked("a button")).Message, StringComparison.Ordinal);
        Assert.Contains("0 or more", Assert.Throws<DeskException>(() => (beat with { Music = -1 }).Checked("a button")).Message, StringComparison.Ordinal);
        Assert.Contains("cannot show a page", Assert.Throws<DeskException>(() => (beat with { Targets = [new ConsoleTarget(ConsoleTarget.PageKind, 2)] }).Checked("the button")).Message, StringComparison.Ordinal);
        Assert.Contains("it can have 128", Assert.Throws<DeskException>(() => (music with { Input = new string('x', 129) }).Checked("the sound to light")).Message, StringComparison.Ordinal);

        // An output, what the PC plays on it: its name after the mark, which the 128 characters do not count.
        string output = SoundSource.OutputMark + new string('x', 128);
        Assert.Equal(output, (music with { Input = output }).Checked("the sound to light").Input);
        Assert.Contains("it can have 128", Assert.Throws<DeskException>(() => (music with { Input = output + "x" }).Checked("the sound to light")).Message, StringComparison.Ordinal);
        Assert.Equal(new SoundSource(true, ""), SoundSource.Of((music with { Input = "output:" }).Checked("the sound to light").Input));

        // In the file: only what is not as at first, and back as it was.
        ProjectContent project = _desk.GetProject().Content with { Console = plan };
        string text = ProjectFormat.WriteText(project);
        Assert.Contains("\"input\": \"Line In (USB Audio)\"", text, StringComparison.Ordinal);
        Assert.Contains("\"tempo\": false", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"bars\"", text, StringComparison.Ordinal);   // 3, as at first
        Assert.Contains("\"every\": 4", text, StringComparison.Ordinal);
        Assert.Contains("\"music\": 9", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"click\"", text, StringComparison.Ordinal);
        ConsolePlan read = ProjectFormat.ReadText(text).Console!;
        Assert.Equal(plan.Pages[0].Controls, read.Pages[0].Controls, new SameControl());
    }

    [Fact]
    public void ASoundToLightShows3816Or32BarsAndItsFileSaysSoWhenNot3()
    {
        ConsoleControl music = new ConsoleControl(9, ConsoleControl.MusicKind, 1, 1, 3, 2) { Bars = 16 }.Checked("a control");
        Assert.Equal(16, music.Bars);
        Assert.Contains("3, 8, 16 or 32 bars", Assert.Throws<DeskException>(() => (music with { Bars = 12 }).Checked("the sound to light")).Message, StringComparison.Ordinal);

        ProjectContent project = _desk.GetProject().Content with { Console = Plan(music).Checked() };
        string text = ProjectFormat.WriteText(project);
        Assert.Contains("\"bars\": 16", text, StringComparison.Ordinal);
        Assert.Equal(16, ProjectFormat.ReadText(text).Console!.Pages[0].Controls[0].Bars);
    }

    [Fact]
    public void AClockWithoutItsClickOrHoldSaysVersion13()
    {
        ConsoleControl clock = Clock(2, 1, 1, ConsoleControl.Countdown) with { Seconds = 600, Click = false, Hold = false };
        ProjectContent project = _desk.GetProject().Content with { Console = Plan(clock).Checked() };
        string text = ProjectFormat.WriteText(project);
        Assert.Contains("\"version\": 13", text, StringComparison.Ordinal);
        Assert.Contains("\"click\": false", text, StringComparison.Ordinal);
        Assert.Contains("\"hold\": false", text, StringComparison.Ordinal);
        ConsoleControl read = ProjectFormat.ReadText(text).Console!.Pages[0].Controls[0];
        Assert.Equal((false, false), (read.Click, read.Hold));

        // With them, and as the time of day, a clock stays in version 12.
        Assert.Contains("\"version\": 12", ProjectFormat.WriteText(project with { Console = Plan(clock with { Click = true, Hold = true }).Checked() }), StringComparison.Ordinal);
        Assert.Contains("\"version\": 12", ProjectFormat.WriteText(project with { Console = Plan(clock with { Show = ConsoleControl.Time }).Checked() }), StringComparison.Ordinal);
    }

    // A control as text, what it drives included: records with lists compare their lists by reference.
    private static string Describe(ConsoleControl control) => System.Text.Json.JsonSerializer.Serialize(control);

    private sealed class SameControl : IEqualityComparer<ConsoleControl>
    {
        public bool Equals(ConsoleControl? x, ConsoleControl? y) => x is not null && y is not null && Describe(x) == Describe(y);

        public int GetHashCode(ConsoleControl obj) => Describe(obj).GetHashCode(StringComparison.Ordinal);
    }
}
