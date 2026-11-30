using Microsoft.Extensions.Logging.Abstractions;

namespace DmxBox.Tests.Recovery;

/// <summary>
/// The way back into a show: while it runs the live state is kept in its file (after every move of the
/// stack, every second while something runs, gone once nothing runs or the program is quit as it should
/// be); a desk program that starts and finds it holds the output and asks, continues by itself once the
/// boxes had their time, or starts clean, as the start options say. Continue opens the show's project
/// when another one is open, and brings the light back in where a box went dark. Every test has folders
/// of its own; one desk program runs the show, another one starts after it.
/// </summary>
public sealed class ShowRecoveryTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("lumenet-test-");
    private TimeSpan[] _uptimes = [];

    /// <summary>Deletes the test's folder.</summary>
    public void Dispose()
    {
        try
        {
            _folder.Delete(recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A leftover folder in the temp directory is harmless. It must not fail a test.
        }
    }

    private string StateFile => Path.Combine(_folder.FullName, "data", ShowRecovery.FileName);

    private sealed record Program(Desk Desk, ManualTime Time, ProjectStore Projects, StartOptionsStore Options, ShowRecovery Recovery);

    // A desk program as it starts, on the test's folders.
    private Program Start()
    {
        var time = new ManualTime();
        var desk = new Desk(time);
        var projects = new ProjectStore(desk, Path.Combine(_folder.FullName, "projects"));
        var options = new StartOptionsStore(Path.Combine(_folder.FullName, "data", StartOptionsStore.FileName), NullLogger.Instance);
        var recovery = new ShowRecovery(StateFile, desk, projects, options, () => _uptimes, NullLogger.Instance, time);
        return new Program(desk, time, projects, options, recovery);
    }

    private static Step ChannelStep(int channel) => new(Step.Channel, channel, 255, 0, 0, 0);

    // The show of the first desk program: saved as "Show", the stack live at cue 2, a fader up by hand, kept.
    private (Program Program, byte[] Output) RunTheShow()
    {
        Program run = Start();
        run.Desk.AddStackStep(ChannelStep(1));
        run.Desk.AddStackStep(ChannelStep(2));
        run.Projects.Save("Show");
        run.Desk.SetStackLive(true);
        run.Desk.StackPlay();
        run.Desk.Tick();
        run.Desk.SetChannel(7, 99);
        run.Recovery.Keep();
        Assert.True(File.Exists(StateFile));
        return (run, run.Desk.GetOutput());
    }

    [Fact]
    public void ItAsksWithTheOutputHeldAndTheShowContinuesWhereItStood()
    {
        (_, byte[] output) = RunTheShow();

        Program next = Start();
        next.Projects.Load("Show");   // the last project, as the start opens it
        next.Recovery.Begin();
        Assert.True(next.Desk.OutputHeld);
        Assert.Equal(("Show", "2.0", (string?)null), (next.Recovery.Offer?.Project, next.Recovery.Offer?.Cue, next.Recovery.Offer?.Problem));
        next.Recovery.Keep();         // nothing is written over the show while it waits
        Assert.Contains("\"live\": true", File.ReadAllText(StateFile).Replace("\":true", "\": true", StringComparison.Ordinal), StringComparison.Ordinal);

        Assert.False(next.Recovery.Continue());   // its project was open already
        Assert.False(next.Desk.OutputHeld);
        Assert.Null(next.Recovery.Offer);
        Assert.Equal(output, next.Desk.GetOutput());
        Assert.True(next.Desk.GetPlayback().Stack.Live);
        Assert.Throws<DeskException>(() => next.Recovery.Continue());
    }

    [Fact]
    public void ContinueOpensTheShowsProjectWhenAnotherIsOpenAndSaysWhenItIsGone()
    {
        (_, byte[] output) = RunTheShow();

        Program next = Start();   // "Untitled": the start opened no project
        next.Recovery.Begin();
        Assert.True(next.Recovery.Continue());
        Assert.Equal("Show", next.Projects.Current.Name);
        Assert.Equal(output, next.Desk.GetOutput());

        // the same once more, with the project's file gone: Start clean is the way out
        RunTheShow();
        File.Delete(Path.Combine(_folder.FullName, "projects", "Show.json"));
        Program gone = Start();
        gone.Recovery.Begin();
        Assert.Contains("cannot be opened", Assert.Throws<DeskException>(() => gone.Recovery.Continue()).Message, StringComparison.Ordinal);
        Assert.True(gone.Desk.OutputHeld);
        gone.Recovery.StartClean();
        Assert.False(gone.Desk.OutputHeld);
        Assert.False(File.Exists(StateFile));
        Assert.Null(gone.Recovery.Offer);
    }

    [Fact]
    public void TheStartOptionsLetItStartCleanOrContinueByItselfOnceTheBoxesHadTheirTime()
    {
        RunTheShow();
        Program clean = Start();
        clean.Options.Set(StartOptions.Default with { AfterCrash = StartOptions.Clean });
        clean.Recovery.Begin();
        Assert.False(clean.Desk.OutputHeld);
        Assert.Null(clean.Recovery.Offer);
        Assert.False(File.Exists(StateFile));

        (_, byte[] output) = RunTheShow();
        Program itself = Start();
        itself.Options.Set(StartOptions.Default with { AfterCrash = StartOptions.Continue });
        itself.Projects.Load("Show");
        int continued = 0;
        itself.Recovery.Continued += () => continued++;
        itself.Recovery.Begin();
        Assert.True(itself.Desk.OutputHeld);
        itself.Time.Pass(2);
        itself.Recovery.Keep();
        Assert.True(itself.Desk.OutputHeld);   // the boxes may not be found yet
        itself.Time.Pass(1.1);
        itself.Recovery.Keep();
        Assert.False(itself.Desk.OutputHeld);
        Assert.Equal(1, continued);
        Assert.Equal(output, itself.Desk.GetOutput());
    }

    [Fact]
    public void WhereABoxRestartedTheLightComesBackInElseItGoesOutAsItWas()
    {
        RunTheShow();
        _uptimes = [TimeSpan.FromHours(1)];   // power all along: it held the look
        Program held = Start();
        held.Projects.Load("Show");
        held.Recovery.Begin();
        held.Recovery.Continue();
        Assert.Equal(255, held.Desk.GetOutput()[1]);

        RunTheShow();
        _uptimes = [TimeSpan.FromHours(1), TimeSpan.Zero];   // one box just came on: dark
        Program dark = Start();
        dark.Projects.Load("Show");
        dark.Recovery.Begin();
        dark.Recovery.Continue();
        Assert.Equal(0, dark.Desk.GetOutput()[1]);
        dark.Time.Pass(ShowRecovery.ComeBackSeconds / 2);
        Assert.InRange(dark.Desk.GetOutput()[1], 125, 130);
        dark.Time.Pass(ShowRecovery.ComeBackSeconds / 2);
        Assert.Equal(255, dark.Desk.GetOutput()[1]);
    }

    [Fact]
    public void TheStateIsKeptWhileSomethingRunsAndGoesWhenNothingDoesOrTheProgramIsQuit()
    {
        Program run = Start();
        run.Desk.AddStackStep(ChannelStep(1));
        run.Recovery.Keep();
        Assert.False(File.Exists(StateFile));   // nothing up, the stack off

        run.Desk.SetChannel(3, 50);
        run.Recovery.Keep();
        Assert.True(File.Exists(StateFile));
        DateTime first = File.GetLastWriteTimeUtc(StateFile);

        run.Desk.SetChannel(3, 0);
        run.Recovery.Keep();   // not yet due: a second has not passed and the stack did not move
        Assert.True(File.Exists(StateFile));
        run.Time.Pass(1);
        run.Recovery.Keep();
        Assert.False(File.Exists(StateFile));

        run.Desk.SetStackLive(true);   // a move of the stack: kept at once
        run.Recovery.Keep();
        Assert.True(File.Exists(StateFile));
        Assert.True(File.GetLastWriteTimeUtc(StateFile) >= first);

        run.Recovery.Forget();         // quit as it should be
        Assert.False(File.Exists(StateFile));
    }

    [Fact]
    public void AStateFileThatCannotBeUsedIsPutAsideAndTheDeskStartsClean()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!);
        File.WriteAllText(StateFile, "{ \"format\": \"lumenet-show-state\", \"version\": 1, \"state\": 12 }");
        Program next = Start();
        next.Recovery.Begin();
        Assert.False(next.Desk.OutputHeld);
        Assert.Null(next.Recovery.Offer);
        Assert.True(File.Exists(Path.ChangeExtension(StateFile, ".damaged.json")));
    }
}
