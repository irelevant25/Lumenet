using Microsoft.Extensions.Logging.Abstractions;

namespace DmxBox.Tests.Recovery;

/// <summary>
/// The start of the desk program: the project that was open last opens again (when the start options
/// say so and no autosave brought work back), and the start options are kept in their file. Every test
/// has folders of its own.
/// </summary>
public sealed class StartTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("lumenet-test-");
    private readonly DirectoryInfo _examples = Directory.CreateTempSubdirectory("lumenet-test-examples-");

    /// <summary>Deletes the test's folders.</summary>
    public void Dispose()
    {
        foreach (DirectoryInfo folder in new[] { _folder, _examples })
        {
            try
            {
                folder.Delete(recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A leftover folder in the temp directory is harmless. It must not fail a test.
            }
        }
    }

    private string LastFile => Path.Combine(_folder.FullName, "data", "last-project.json");

    private string ProjectsFolder => Path.Combine(_folder.FullName, "projects");

    // A desk program as it starts: a new desk with the projects folder and the note of the last project.
    private (Desk Desk, ProjectStore Projects) Start()
    {
        var desk = new Desk();
        return (desk, new ProjectStore(desk, ProjectsFolder, _examples.FullName, soundFiles: null, LastFile));
    }

    [Fact]
    public void TheProjectSavedOrLoadedLastOpensAtTheNextStart()
    {
        (Desk desk, ProjectStore projects) = Start();
        desk.SetChannelNote(7, "Spot");
        projects.Save("Opening night");
        desk.SetChannelNote(8, "Wash");
        projects.Save("Second show");
        projects.Load("Opening night");

        (Desk next, ProjectStore nextProjects) = Start();
        Assert.Equal("Opening night", nextProjects.OpenLast()?.Name);
        Assert.Equal(new ProjectInfo("Opening night", Path.Combine(ProjectsFolder, "Opening night.json"), Unsaved: false), nextProjects.Current);
        Assert.Equal("Spot", next.GetState().ChannelNotes[6]);
        Assert.Equal("", next.GetState().ChannelNotes[7]);
    }

    [Fact]
    public void AnExampleOpensAgainAsTheExample()
    {
        File.WriteAllText(Path.Combine(_examples.FullName, "1 Looks and cues.json"), ProjectFormat.WriteText(new Desk().GetProject().Content));
        (_, ProjectStore projects) = Start();
        projects.OpenExample("1 Looks and cues");

        (_, ProjectStore nextProjects) = Start();
        Assert.Equal(new ProjectInfo("1 Looks and cues", Path: null, Unsaved: false), nextProjects.OpenLast());
    }

    [Fact]
    public void NothingOpensAfterANewProjectAWholeImportOrAFileThatIsGone()
    {
        (Desk desk, ProjectStore projects) = Start();
        projects.Save("Show");
        projects.StartNew();
        Assert.Null(Start().Projects.OpenLast());

        projects.Load("Show");
        Assert.Equal("Show", Start().Projects.OpenLast()?.Name);
        projects.Import("From the other desk", desk.GetProject().Content);
        Assert.Null(Start().Projects.OpenLast());   // no file yet: the autosave brings it back, not this

        projects.Load("Show");
        File.Delete(Path.Combine(ProjectsFolder, "Show.json"));
        (_, ProjectStore nextProjects) = Start();
        Assert.Null(nextProjects.OpenLast());
        Assert.Equal("Untitled", nextProjects.Current.Name);
    }

    [Fact]
    public void ANoteThatPointsOutOfTheProjectsFolderOrIsDamagedOpensNothing()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LastFile)!);
        string elsewhere = Path.Combine(_folder.FullName, "Elsewhere.json");
        File.WriteAllText(elsewhere, ProjectFormat.WriteText(new Desk().GetProject().Content));
        File.WriteAllText(LastFile, $$"""{ "format": "lumenet-last-project", "version": 1, "path": {{System.Text.Json.JsonSerializer.Serialize(elsewhere)}} }""");
        Assert.Null(Start().Projects.OpenLast());

        File.WriteAllText(LastFile, "{ not json");
        Assert.Null(Start().Projects.OpenLast());
    }

    [Fact]
    public void AProjectFileThatCannotBeUsedIsTold()
    {
        (_, ProjectStore projects) = Start();
        projects.Save("Show");
        File.WriteAllText(Path.Combine(ProjectsFolder, "Show.json"), "{ broken");

        (Desk next, ProjectStore nextProjects) = Start();
        Assert.Throws<DeskException>(() => nextProjects.OpenLast());
        Assert.Equal("Untitled", nextProjects.Current.Name);
        Assert.Equal(1, next.Universes);
    }

    [Fact]
    public void WhereTheDeskProgramsOwnFilesShareTheProjectsFolderTheyAreNoProjects()
    {
        // a test desk keeps its projects and its own files in one folder
        string folder = Path.Combine(_folder.FullName, "one");
        var desk = new Desk();
        var projects = new ProjectStore(desk, folder, examples: null, soundFiles: null, Path.Combine(folder, "last-project.json"));
        projects.OwnFiles.Add(Path.Combine(folder, StartOptionsStore.FileName));
        new StartOptionsStore(Path.Combine(folder, StartOptionsStore.FileName), NullLogger.Instance).Set(StartOptions.Default);
        projects.Save("Show");

        Assert.Equal(["Show"], projects.List().Projects.Select(project => project.Name));
        Assert.Contains("taken by a file of the desk program", Assert.Throws<DeskException>(() => projects.Save("last-project")).Message, StringComparison.Ordinal);
        Assert.Throws<DeskException>(() => projects.Save("start-options"));
    }

    [Fact]
    public void TheStartOptionsAreKeptAndCheckedAndABadFileGivesTheUsualOnes()
    {
        string file = Path.Combine(_folder.FullName, "data", StartOptionsStore.FileName);
        var store = new StartOptionsStore(file, NullLogger.Instance);
        Assert.Equal(new StartOptions(OpenLastProject: true, StartOptions.Ask, SoundFade: 1), store.Current);

        var options = new StartOptions(OpenLastProject: false, StartOptions.Continue, SoundFade: StartOptions.SoundsOff);
        Assert.Equal(options, store.Set(options));
        Assert.Equal(options, new StartOptionsStore(file, NullLogger.Instance).Current);

        Assert.Throws<DeskException>(() => store.Set(options with { AfterCrash = "pray" }));
        Assert.Throws<DeskException>(() => store.Set(options with { SoundFade = 4 }));
        Assert.Equal(options, store.Current);

        File.WriteAllText(file, "{ not json");
        Assert.Equal(StartOptions.Default, new StartOptionsStore(file, NullLogger.Instance).Current);
        Assert.True(File.Exists(file + ".bad"));
    }
}
