using System.Diagnostics;
using System.Text;

namespace DmxBox.Tests.Import;

/// <summary>Making a project out of a workspace of QLC+ (".qxw").</summary>
public class QlcImportTests
{
    private const char Line = (char)0x2028;

    private static ImportedShow Club(params QlcKind[] kinds)
    {
        return QlcImport.Read("Club night.qxw", QlcWorkspaceFile.Club, kinds.Length > 0 ? kinds : [QlcWorkspaceFile.Spot]);
    }

    [Fact]
    public void FixturesBecomeLightsAtTheirAddressesOfTheKindsTheLibraryHas()
    {
        ImportedShow show = Club();
        StagePlan stage = show.Content.Stage!;

        Assert.Equal("Club night", show.Name);
        Assert.Equal(2, show.Content.Universes);   // the panel is in universe 2; the spot in universe 17 is left out
        FixtureType spot = Assert.Single(stage.Types);
        Assert.Equal((1, "Maker", "Spot", "4 Channel", "PTDX"), (spot.Id, spot.Maker, spot.Model, spot.Mode, spot.Codes));

        Assert.Equal(
            [
                ("Spot left", 1, "PTDX", (int?)1),
                ("Spot right", 5, "PTDX", 1),
                ("Pars 1", 11, "D", null),
                ("Pars 2", 12, "D", null),
                ("Pars 3", 13, "D", null),
                ("Panel", 513, "RGBRGBRGBRGB", null),
                ("Hazer", 21, "XX", null),
            ],
            stage.Lights.Select(light => (light.Name, light.Address, light.Channels, light.Type)));

        // The panel is as wide as its cells; the hazer, which gives no light, has the color of its gel.
        StageLight panel = stage.Lights.Single(light => light.Name == "Panel");
        Assert.Equal((4, StageLight.Square), (panel.Width, panel.Shape));
        Assert.Equal("#00ff00", stage.Lights.Single(light => light.Name == "Hazer").Color);

        // The groups of fixtures, the panel's cells as the panel.
        Assert.Equal([("Spots", new[] { 1, 2 }), ("Panel cells", new[] { 6 })], stage.Groups.Select(group => (group.Name, group.Lights)));

        // The notes under the channel faders say the light and what the channel does.
        Assert.Equal("Spot left" + Line + "Pan", show.Content.ChannelNotes[0]);
        Assert.Equal("Spot right" + Line + "Dimmer", show.Content.ChannelNotes[6]);
        Assert.Equal("Pars 2", show.Content.ChannelNotes[11]);
        Assert.Equal("Hazer" + Line + "Ch 2", show.Content.ChannelNotes[21]);
        Assert.Contains("Lights: 1 kind from QLC+'s fixture library (2 fixtures), 1 pack of dimmers, a light for each channel and 1 RGB panel of QLC+.", show.Report);

        // A kind from a fixture file the user added is told as such.
        QlcKind fromFile = QlcWorkspaceFile.Spot with { Type = QlcWorkspaceFile.Spot.Type with { Source = "qxf:Maker-Spot.qxf" } };
        Assert.Contains(Club(fromFile).Report, line => line.StartsWith("Lights: 1 kind from the fixture files added (2 fixtures)", StringComparison.Ordinal));
    }

    [Fact]
    public void TheMonitorPlacesTheLightsAndTheOthersFindFreeSpotsBesideThem()
    {
        StagePlan stage = Club().Content.Stage!;
        StageLight Light(string name) => stage.Lights.Single(light => light.Name == name);

        Assert.True(stage.Width >= StagePlan.DefaultWidth && stage.Depth >= StagePlan.DefaultDepth);

        // As on the monitor: the spots side by side, left before right, the hazer and the pars in front of them.
        Assert.Equal(Light("Spot left").Y, Light("Spot right").Y);
        Assert.True(Light("Spot left").X < Light("Spot right").X);
        Assert.True(Light("Hazer").Y > Light("Spot left").Y && Light("Hazer").X < Light("Pars 1").X);

        // The heads of the pack that the monitor does not place stand by the first one, on squares of their own.
        foreach (string head in new[] { "Pars 2", "Pars 3" })
        {
            Assert.True(Math.Abs(Light(head).X - Light("Pars 1").X) <= 1.5 && Math.Abs(Light(head).Y - Light("Pars 1").Y) <= 1.5, head);
        }

        var places = stage.Lights.Select(light => (light.X, light.Y)).ToList();
        Assert.Equal(places.Count, places.Distinct().Count());
    }

    [Fact]
    public void WithoutAMonitorTheLightsStandInRows()
    {
        string text = QlcWorkspaceFile.Club[..QlcWorkspaceFile.Club.IndexOf("<Monitor", StringComparison.Ordinal)]
            + QlcWorkspaceFile.Club[(QlcWorkspaceFile.Club.IndexOf("</Monitor>", StringComparison.Ordinal) + "</Monitor>".Length)..];
        ImportedShow show = QlcImport.Read("Club.qxw", text, [QlcWorkspaceFile.Spot]);
        StagePlan stage = show.Content.Stage!;

        Assert.Equal((StagePlan.DefaultWidth, StagePlan.DefaultDepth), (stage.Width, stage.Depth));
        Assert.Equal([1.5, 3.5, 5.5, 7.5, 9.5, 13, 1.5], stage.Lights.Select(light => light.X));
        Assert.Equal([1.5, 1.5, 1.5, 1.5, 1.5, 1.5, 3.5], stage.Lights.Select(light => light.Y));
        Assert.Contains("The stage has 7 lights at the addresses of the fixtures, in rows.", show.Report);
    }

    [Fact]
    public void AFixtureOfAKindNotFoundKeepsItsChannelsWithoutAKind()
    {
        // No kind from the page, and one whose mode has another number of channels: both are not used.
        QlcKind other = QlcWorkspaceFile.Spot with { Type = QlcWorkspaceFile.Spot.Type with { Channels = [new FixtureChannel("Dimmer", "D")] } };
        ImportedShow show = QlcImport.Read("Club.qxw", QlcWorkspaceFile.Club, [other]);

        Assert.Empty(show.Content.Stage!.Types);
        Assert.Equal("XXXX", show.Content.Stage.Lights[0].Channels);
        Assert.Null(show.Content.Stage.Lights[0].Type);
        Assert.Contains(show.Report, line => line.StartsWith("Kinds of lights that were not found in the library: \"Maker Spot\" and \"Other Hazer\".", StringComparison.Ordinal));
    }

    [Fact]
    public void ScenesBecomeMemoriesWithTheirLevelsThroughThePatch()
    {
        ImportedShow show = Club();
        byte[] warm = show.Content.Looks[0]!;
        byte[] blue = show.Content.Looks[1]!;

        Assert.Equal(1024, warm.Length);
        Assert.Equal([(1, 128), (3, 255), (11, 200), (13, 100)], Levels(warm));
        Assert.Equal([(515, 255), (518, 255)], Levels(blue));   // the level of the spot in universe 17 is lost
        Assert.Equal("Warm wash", show.Content.MemoryNotes[0]);
        Assert.Equal("Blue panel", show.Content.MemoryNotes[1]);

        // A collection of scenes: one memory with all of them.
        Assert.Equal("Both looks", show.Content.MemoryNotes[3]);
        Assert.Equal([(1, 128), (3, 255), (11, 200), (13, 100), (515, 255), (518, 255)], Levels(show.Content.Looks[3]!));
        Assert.Contains("Levels of fixtures that are left out: 1.", show.Report);
    }

    [Fact]
    public void AChaserBecomesASequenceWithTheTimesOfItsSpeedModes()
    {
        ImportedShow show = Club();
        Sequence chase = show.Content.Sequences[2]!;

        // Fade in common (0.5 s), fade out per step, duration common (2 s: 0.5 up, 1.5 wait); there and
        // back again (ping-pong); the third step plays the EFX, effect 1.
        Assert.Equal("Chase", show.Content.MemoryNotes[2]);
        Assert.True(chase.Loop);
        Assert.Equal(
            [
                (Step.Memory, 1, 0.5, 1.5, 0.3),
                (Step.Memory, 2, 0.5, 1.5, 0.4),
                (Step.EffectTarget, 1, 0.5, 1.5, 0.0),
                (Step.Memory, 2, 0.5, 1.5, 0.4),
            ],
            chase.Steps.Select(step => (step.Target, step.Number, step.Up, step.Wait, step.Down)));
    }

    [Fact]
    public void ASequenceOfQlcGetsAMemoryForEachLookOfItsStepsThatNoMemoryHas()
    {
        ImportedShow show = Club();
        Sequence fades = show.Content.Sequences[4]!;

        // Backward and once. Its first step has the look of "Warm wash" and plays that memory; it waits
        // for a press in QLC+, so it waits as long as a step can here. The second one has a memory of its own.
        Assert.Equal("Fades", show.Content.MemoryNotes[4]);
        Assert.False(fades.Loop);
        Assert.Equal(
            [(Step.Memory, 6, 0.0, 0.5, 0.0), (Step.Memory, 1, 0.1, Step.MaxSeconds, 0.0)],
            fades.Steps.Select(step => (step.Target, step.Number, step.Up, step.Wait, step.Down)));
        Assert.Equal("Fades" + Line + "Step 2", show.Content.MemoryNotes[5]);
        Assert.Equal([(12, 77)], Levels(show.Content.Looks[5]!));
        Assert.Equal("Fades bound", show.Content.MemoryNotes[6]);
        Assert.Contains("Steps of chasers that wait for a press: 1. In a sequence they wait 999.9 seconds.", show.Report);
    }

    [Fact]
    public void ACollectionWithMoreThanScenesBringsThemUpTogether()
    {
        ImportedShow show = Club();
        Sequence motion = show.Content.Sequences[7]!;

        // The scene and the EFX; the chaser in it is left out, as a sequence does not play a sequence.
        Assert.Equal("Look with" + Line + "motion", show.Content.MemoryNotes[7]);
        Assert.False(motion.Loop);
        Assert.Equal(
            [(Step.Memory, 1, false, 0.0), (Step.EffectTarget, 1, true, 0.0)],
            motion.Steps.Select(step => (step.Target, step.Number, step.Add, step.Wait)));
        Assert.Contains("Steps that play a chaser or a sequence: 1. They are left out: a sequence does not play a sequence.", show.Report);
        Assert.Null(show.Content.Looks[8]);   // memories 1 to 8, nothing after them
    }

    [Fact]
    public void EfxBecomeMovementsAndRgbMatricesTheNearestEffect()
    {
        Effect?[] effects = Club().Content.Effects;

        Effect circle = effects[0]!;
        Assert.Equal(
            ("Circle", Effect.MovementKind, "circle", 15.0, 100, 100, 49.8, 25.1, 1.5),
            (circle.Name, circle.Kind, circle.Shape, circle.Speed, circle.Size, circle.Spread, circle.CenterPan, circle.CenterTilt, circle.FadeOut));
        Assert.Equal([1, 2], circle.Lights);
        Assert.Equal((100, 50), (circle.Width, circle.Height));   // half as high as wide, as in QLC+
        Assert.Equal((3, 2), (circle.PanSwings, circle.TiltSwings));   // a circle keeps the swings it does not use as they are

        // A line across alone is a pan; relative, it moves around where the head points.
        Effect sweep = effects[1]!;
        Assert.Equal(("pan", 79, 0, Effect.Back, 3.0), (sweep.Shape, sweep.Size, sweep.Spread, sweep.Direction, sweep.Speed));
        Assert.Null(sweep.CenterPan);
        Assert.Equal([2], sweep.Lights);

        // A plain color on a group fades in its color; a script of colors, a pattern in its colors.
        Effect red = effects[2]!;
        Assert.Equal((Effect.ColorKind, "fade", (int?)2, 30.0), (red.Kind, red.Shape, red.Group, red.Speed));
        Assert.Equal(["#ff0000"], red.Colors);
        Effect plasma = effects[3]!;
        Assert.Equal((Effect.PixelKind, "plasma", 120.0), (plasma.Kind, plasma.Shape, plasma.Speed));
        Assert.Equal(["#00ff00", "#0000ff"], plasma.Colors);
        Assert.Null(effects[4]);
    }

    [Fact]
    public void TheFirstCueListIsTheStack()
    {
        ImportedShow show = Club();

        // A step that waits for a press waits for GO; one with a hold follows on after it.
        Assert.Equal(
            [("1.0", Step.Memory, 1, 0.0, 0.0, 0.0), ("2.0", Step.Memory, 2, 1.0, 2.0, 0.5)],
            show.Content.Stack.Select(cue => (cue.Cue.ToString(), cue.Step.Target, cue.Step.Number, cue.Step.Up, cue.Step.Wait, cue.Step.Down)));

        // Its chaser takes no memory: nothing else plays it.
        Assert.DoesNotContain("Cues", show.Content.MemoryNotes);
        Assert.Contains(
            "The stack has 2 cues, the steps of the chaser \"Cues\" of the cue list \"Show\". A step that waits for a press waits for GO.",
            show.Report);
    }

    [Fact]
    public void TheVirtualConsoleBecomesTheConsole()
    {
        ConsolePlan console = Club().Content.Console!;

        Assert.Equal(["Console", "Looks", "Moves Pads", "Moves p2"], console.Pages.Select(page => page.Name));
        Assert.Equal(["Pick one"], console.Groups);

        // Outside frames: blackout, the keys of the stack where the cue list was, and the speed dial;
        // the empty space between them shrinks to a square. The audio triggers are left out.
        Assert.Equal(
            [
                ("Blackout", ConsoleControl.ButtonKind, 1, 1, "key", "master.blackout"),
                ("Stack", ConsoleControl.ButtonKind, 3, 1, "key", "stack.live"),
                ("Back", ConsoleControl.ButtonKind, 4, 1, "key", "stack.previous"),
                ("GO Show", ConsoleControl.ButtonKind, 5, 1, "key", "stack.play"),
                ("Rate", ConsoleControl.KnobKind, 10, 1, "rate", ""),
            ],
            console.Pages[0].Controls.Select(control => (control.Label, control.Kind, control.X, control.Y, control.Targets[0].Kind, control.Targets[0].Key)));

        // A frame: 50 pixels a square. The button of a function left out is not there; the buttons of
        // the solo frame are a group; a knob that took the place of a slider pushes it aside.
        Assert.Equal(
            [
                ("Warm", ConsoleControl.ButtonKind, 1, 1, 1, 1, "memory", 1, ConsoleControl.Toggle, ""),
                ("Blue", ConsoleControl.ButtonKind, 2, 1, 1, 1, "memory", 2, ConsoleControl.Flash, ""),
                ("Chase", ConsoleControl.SliderKind, 5, 1, 1, 4, "memory", 3, ConsoleControl.Toggle, ""),
                ("Par 1", ConsoleControl.KnobKind, 6, 1, 2, 2, "channel", 11, ConsoleControl.Toggle, ""),
                ("Spots", ConsoleControl.SliderKind, 8, 1, 1, 4, "group", 1, ConsoleControl.Toggle, ""),
                ("Chase", ConsoleControl.ButtonKind, 1, 3, 1, 1, "memory", 3, ConsoleControl.Toggle, "Pick one"),
                ("Both", ConsoleControl.ButtonKind, 2, 3, 1, 1, "memory", 4, ConsoleControl.Toggle, "Pick one"),
                ("Grand", ConsoleControl.SliderKind, 5, 5, 1, 2, "master", 0, ConsoleControl.Toggle, ""),
            ],
            console.Pages[1].Controls.Select(control => (
                control.Label, control.Kind, control.X, control.Y, control.Width, control.Height,
                control.Targets[0].Kind, control.Targets[0].Number, control.Mode, control.Group)));
        Assert.Equal("#0000ff", console.Pages[1].Controls[1].Color);

        // A frame with pages: a page of the console for each, named after its page.
        ConsoleControl pad = Assert.Single(console.Pages[2].Controls);
        Assert.Equal((ConsoleControl.PadKind, 4, 4, ConsoleTarget.GroupKind, 1), (pad.Kind, pad.Width, pad.Height, pad.Targets[0].Kind, pad.Targets[0].Number));
        Assert.Equal(
            [(ConsoleControl.ClockKind, "Set", 1, 1, ConsoleControl.Countdown, 330), (ConsoleControl.LabelKind, "Second page", 1, 3, ConsoleControl.Time, ConsoleControl.DefaultSeconds)],
            console.Pages[3].Controls.Select(control => (control.Kind, control.Label, control.X, control.Y, control.Show, control.Seconds)));

        // Every control has a number of its own.
        int[] ids = [.. console.Pages.SelectMany(page => page.Controls).Select(control => control.Id)];
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    [Fact]
    public void OutputsToArtNetAndSacnComeAlongAndAUsbInterfaceIsOnlyTold()
    {
        ImportedShow show = Club();

        Assert.Equal(
            [(OutputPlan.ArtNet, "192.0.2.50", 1, 3), (OutputPlan.Sacn, OutputPlan.Multicast, 2, 2)],
            show.Content.Outputs.Select(output => (output.Kind, output.Target, output.Ports.Single().Universe, output.Ports.Single().Address)));
        Assert.Contains("Outputs: Art-Net to 192.0.2.50 (universe 1) and sACN by multicast (universe 2). They send once the project is open.", show.Report);
        Assert.Contains("Outputs to a DMX USB interface: 1. The workspace does not say its port: add it in Settings, Outputs.", show.Report);
    }

    [Fact]
    public void TheReportSaysWhatTheFileHeldWhereItWentAndWhatWasLeftOut()
    {
        ImportedShow show = Club();

        Assert.Equal(
            "Club night.qxw, from QLC+ 4.12.7: 6 fixtures, 3 scenes, 2 chasers, 1 sequence, 2 collections, 2 EFX, " +
            "3 RGB matrices, 1 show, 1 audio function and a virtual console of 17 widgets.",
            show.Report[0]);
        Assert.Contains("Left out, as Lumenet has universes 1 to 16: 1 fixture.", show.Report);
        Assert.Contains("Left out: 1 group of channels; Lumenet has groups of lights.", show.Report);
        Assert.Contains(
            "Memories 1 to 8 hold 3 scenes, 1 chaser, 1 sequence, 1 look of steps of sequences and 2 collections, first what the virtual " +
            "console plays. The note under a memory has the name; a chaser, a sequence and a collection of more than scenes are sequences.",
            show.Report);
        Assert.Contains("Effects 1 to 4 are 2 EFX and 2 RGB matrices as the nearest color or pixel effect.", show.Report);
        Assert.Contains("Left out, as Lumenet has no effect like them: RGB matrices of Text (1).", show.Report);
        Assert.Contains("Left out, as Lumenet has nothing like them: 1 audio function and 1 show.", show.Report);
        Assert.Contains(
            "Left out of the console: audio triggers (1), buttons without a function (1) and sliders in Submaster mode (1).",
            show.Report);
        Assert.Contains(
            "Widgets played by a key of the keyboard or a MIDI control: 2. Those keys and controls are not taken: Lumenet keeps them " +
            "for each device, in Settings.",
            show.Report);
        Assert.Equal("Nothing is saved yet: Save keeps the project.", show.Report[^1]);
    }

    [Fact]
    public void TheProjectIsOneTheDeskTakes()
    {
        ImportedShow show = Club();
        var desk = new Desk();

        desk.ReplaceProject(show.Content);

        ProjectContent taken = desk.GetProject().Content;
        Assert.Equal(show.Content.Stage!.Lights.Length, desk.Stage.Lights.Length);
        Assert.Equal(4, taken.Console!.Pages.Length);
        Assert.Equal(show.Content.Stack.Length, taken.Stack.Length);
    }

    [Fact]
    public void LevelsOfQlc3AndWorkspacesWithoutNamespaceAreRead()
    {
        const string text = """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE Workspace>
            <Workspace CurrentWindow="FunctionManager">
             <Creator>
              <Name>Q Light Controller</Name>
              <Version>3.2.0</Version>
             </Creator>
             <Engine>
              <Fixture>
               <Manufacturer>Generic</Manufacturer>
               <Model>Generic</Model>
               <Mode>Generic</Mode>
               <ID>7</ID>
               <Name>Dimmer</Name>
               <Universe>0</Universe>
               <Address>99</Address>
               <Channels>2</Channels>
              </Fixture>
              <Function Type="Scene" Name="Half" ID="3">
               <Bus Role="Fade">0</Bus>
               <Value Fixture="7" Channel="1">128</Value>
              </Function>
             </Engine>
            </Workspace>
            """;

        ImportedShow show = QlcImport.Read("old.qxw", text, []);

        Assert.Equal([(101, 128)], Levels(show.Content.Looks[0]!));
        Assert.Equal(["Dimmer 1", "Dimmer 2"], show.Content.Stage!.Lights.Select(light => light.Name));
        Assert.Equal("old.qxw, from Q Light Controller 3.2.0: 1 fixture and 1 scene.", show.Report[0]);
        Assert.Empty(show.Content.Console!.Pages);
    }

    [Fact]
    public void WhenTheMemoriesDoNotDoScenesWithTheSameLevelsShareOne()
    {
        // 1000 scenes, two of each look: all would need 1000 memories, 500 do.
        ImportedShow show = QlcImport.Read("many.qxw", Scenes(1000), []);

        Assert.Equal(500, show.Content.Looks.Count(look => look is not null));
        Assert.Contains(
            "Scenes with the same levels as a scene before them: 500. As the memories do not do for all scenes, they play that scene's memory.",
            show.Report);
        Assert.DoesNotContain(show.Report, line => line.StartsWith("Left out, as Lumenet has 512 memories", StringComparison.Ordinal));

        // With memories enough, every scene has its own, the same levels or not.
        Assert.Equal(120, QlcImport.Read("few.qxw", Scenes(120), []).Content.Looks.Count(look => look is not null));

        // A workspace with a pack of two dimmers and scenes of it, two of each look.
        static string Scenes(int count)
        {
            var text = new StringBuilder("""
                <Workspace><Engine>
                <Fixture><Manufacturer>Generic</Manufacturer><Model>Generic</Model><Mode>2</Mode><ID>0</ID><Name>D</Name><Universe>0</Universe><Address>0</Address><Channels>2</Channels></Fixture>
                """);
            for (int scene = 0; scene < count; scene++)
                text.Append($"<Function ID=\"{scene}\" Type=\"Scene\" Name=\"S{scene}\"><FixtureVal ID=\"0\">0,{scene / 2 % 256},1,{scene / 2 / 256}</FixtureVal></Function>");
            return text.Append("</Engine></Workspace>").ToString();
        }
    }

    [Theory]
    [InlineData("<Show/>", "cannot be read as a workspace of QLC+. The file is no workspace of QLC+.")]
    [InlineData("not XML at all", "cannot be read as a workspace of QLC+.")]
    [InlineData("<Workspace><Engine/></Workspace>", "is a workspace of QLC+ without fixtures and functions: there is nothing to import.")]
    public void AFileThatIsNoWorkspaceOrHasNothingIsRefused(string text, string message)
    {
        DeskException refused = Assert.Throws<DeskException>(() => QlcImport.Read("odd.qxw", text, []));

        Assert.StartsWith("\"odd.qxw\" " + message, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADoctypeWithEntitiesReadsNothingFromOutside()
    {
        string text = """
            <?xml version="1.0"?>
            <!DOCTYPE Workspace [ <!ENTITY secret SYSTEM "file:///etc/passwd"> ]>
            <Workspace><Engine><Function ID="0" Type="Scene" Name="&secret;"/></Engine></Workspace>
            """;

        Assert.Throws<DeskException>(() => QlcImport.Read("evil.qxw", text, []));
    }

    [Theory]
    [InlineData(200_000, "It has elements in elements more than 256 deep.")]
    [InlineData(20, "Its virtual console has frames in frames more than 16 deep.")]
    public void FramesInFramesTooDeepAreRefusedAndDoNotOverflowTheStack(int depth, string message)
    {
        // As many frames in frames as an 8 MB file holds would overflow the stack of a reader that recurses,
        // and so would the text of a name with as many elements in it.
        var text = new StringBuilder("<Workspace><Engine><Function ID=\"0\" Type=\"Scene\" Name=\"S\"/></Engine><VirtualConsole>");
        text.Insert(text.Length, "<Frame>", depth).Insert(text.Length, "</Frame>", depth).Append("</VirtualConsole></Workspace>");

        DeskException refused = Assert.Throws<DeskException>(() => QlcImport.Read("deep.qxw", text.ToString(), []));

        Assert.EndsWith(message, refused.Message, StringComparison.Ordinal);

        var name = new StringBuilder("<Workspace><Engine><Fixture><ID>0</ID><Name>");
        name.Insert(name.Length, "<b>", 200_000).Insert(name.Length, "</b>", 200_000).Append("</Name></Fixture></Engine></Workspace>");
        Assert.Throws<DeskException>(() => QlcImport.Read("deep.qxw", name.ToString(), []));
    }

    [Fact]
    public void NumbersBeyondAllMeasureCostNoTimeAndNoMemory()
    {
        const string text = """
            <Workspace><Engine>
            <Fixture><Manufacturer>Generic</Manufacturer><Model>Generic</Model><Mode>1</Mode><ID>0</ID><Name>Huge</Name><Universe>0</Universe><Address>10</Address><Channels>2147483647</Channels></Fixture>
            <Fixture><Manufacturer>Maker</Manufacturer><Model>Spot</Model><Mode>4 Channel</Mode><ID>1</ID><Name>Wrapped</Name><Universe>0</Universe><Address>2147483000</Address><Channels>4</Channels></Fixture>
            <Fixture><Manufacturer>Generic</Manufacturer><Model>Generic</Model><Mode>1</Mode><ID>2</ID><Name>Par</Name><Universe>0</Universe><Address>0</Address><Channels>1</Channels></Fixture>
            <Function ID="0" Type="Scene" Name="On"><FixtureVal ID="2">0,255</FixtureVal></Function>
            </Engine><VirtualConsole><Frame>
             <Frame Caption="Many pages"><WindowState X="2000000000" Y="-2000000000" Width="2147483647" Height="2147483647"/>
              <Multipage PagesNum="2000000000" CurrentPage="0"/>
              <Button Caption="On" Page="0"><WindowState X="2147483647" Y="2147483647" Width="2147483647" Height="50"/><Function ID="0"/></Button>
              <Button Caption="On too" Page="5"><WindowState X="10" Y="10" Width="50" Height="50"/><Function ID="0"/></Button>
             </Frame>
            </Frame></VirtualConsole></Workspace>
            """;
        var clock = Stopwatch.StartNew();

        ImportedShow show = QlcImport.Read("huge.qxw", text, []);

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"Importing took {clock.Elapsed}.");
        Assert.Equal(["Par"], show.Content.Stage!.Lights.Select(light => light.Name));
        Assert.Contains("Left out, as Lumenet has universes 1 to 16: 2 fixtures.", show.Report);

        // Pages are counted up to as many as the console can have; a place far beyond is a place at the edge.
        Assert.Equal(["Many pages p1", "Many pages p6"], show.Content.Console!.Pages.Select(page => page.Name));
        Assert.All(show.Content.Console.Pages, page => Assert.Equal((1, 1), (page.Controls[0].X, page.Controls[0].Y)));
    }

    [Fact]
    public void AChaserOfManyStepsIsWorkedOutOnlyAsFarAsASequenceGoes()
    {
        var text = new StringBuilder("""
            <Workspace><Engine>
            <Fixture><Manufacturer>Generic</Manufacturer><Model>Generic</Model><Mode>1</Mode><ID>0</ID><Name>D</Name><Universe>0</Universe><Address>0</Address><Channels>1</Channels></Fixture>
            <Function ID="0" Type="Sequence" Name="Long" BoundScene="1"><SpeedModes FadeIn="PerStep" FadeOut="PerStep" Duration="PerStep"/>
            """);
        for (int step = 0; step < 100_000; step++)
            text.Append($"<Step Number=\"{step}\" Hold=\"100\" Values=\"1\">0:0,{step % 250}</Step>");
        text.Append("</Function></Engine></Workspace>");
        var clock = Stopwatch.StartNew();

        ImportedShow show = QlcImport.Read("long.qxw", text.ToString(), []);

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Importing took {clock.Elapsed}.");
        Assert.Equal(Sequence.MaxSteps, show.Content.Sequences[0]!.Steps.Length);
        Assert.Contains("Steps beyond the 99 a sequence can have: 99901. They are left out.", show.Report);
    }

    [Fact]
    public void ThePlanTakesAsManyLightsAsItCanHave()
    {
        // Sixteen packs of 512 dimmers fill every universe: a seventeenth one finds no room on the plan.
        var text = new StringBuilder("<Workspace><Engine>");
        for (int pack = 0; pack < 17; pack++)
        {
            text.Append($"<Fixture><Manufacturer>Generic</Manufacturer><Model>Generic</Model><Mode>512</Mode><ID>{pack}</ID><Name>Pack {pack}</Name>")
                .Append($"<Universe>{pack % 16}</Universe><Address>0</Address><Channels>512</Channels></Fixture>");
        }

        text.Append("</Engine></Workspace>");
        var clock = Stopwatch.StartNew();

        ImportedShow show = QlcImport.Read("full.qxw", text.ToString(), []);

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Importing took {clock.Elapsed}.");
        Assert.Equal(StagePlan.MaxLights, show.Content.Stage!.Lights.Length);
        Assert.Contains("Left out, as a stage has 8192 lights at most: 1 fixture.", show.Report);
    }

    // The channels (from 1) and levels of a look that are not 0.
    private static (int, int)[] Levels(byte[] look)
    {
        return [.. look.Select((level, index) => (index + 1, (int)level)).Where(entry => entry.Item2 > 0)];
    }
}
