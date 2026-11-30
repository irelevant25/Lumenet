using Microsoft.Extensions.Logging.Abstractions;

namespace DmxBox.Tests.Recovery;

/// <summary>
/// The places of the sounds at the cues are kept per project beside the autosave file: they come back
/// with their project after the desk program started again, and stay apart from other projects'.
/// </summary>
public sealed class CuePlacesTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("lumenet-test-");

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

    private string PlacesFile => Path.Combine(_folder.FullName, "data", CuePlaces.FileName);

    // A desk program as it starts: its desk, projects and places, wired as Program does it.
    private (Desk Desk, ProjectStore Projects, CuePlaces Places) Start()
    {
        var desk = new Desk();
        var projects = new ProjectStore(desk, Path.Combine(_folder.FullName, "projects"));
        var places = new CuePlaces(PlacesFile, desk, NullLogger.Instance);
        projects.Opened += places.Opened;
        return (desk, projects, places);
    }

    private static readonly Dictionary<string, Dictionary<int, double>> Show = new()
    {
        ["3.0"] = new() { [1] = 40.25 },
        ["7.5"] = new() { [1] = 95, [2] = 3.5 },
    };

    [Fact]
    public void ThePlacesComeBackWithTheirProjectAfterAStart()
    {
        (Desk desk, ProjectStore projects, CuePlaces places) = Start();
        projects.Save("Show");
        desk.SetCuePlaces(Show);    // as the stack notes them
        desk.SetChannelNote(1, "x");
        places.Keep(projects.Current.Name);
        projects.Save("Other show");
        places.Keep(projects.Current.Name);   // the keeper's next round, under the new name
        projects.StartNew();
        Assert.Empty(desk.GetCuePlaces());

        (Desk next, ProjectStore nextProjects, _) = Start();
        nextProjects.Load("Show");
        Assert.Equal(Show, next.GetCuePlaces());
        nextProjects.Load("Other show");   // saved later under another name: it took them along
        Assert.Equal(Show, next.GetCuePlaces());
    }

    [Fact]
    public void AProjectWithoutPlacesHasNoneAndADamagedFileGivesNone()
    {
        (Desk desk, ProjectStore projects, CuePlaces places) = Start();
        projects.Save("Show");
        desk.SetCuePlaces(Show);
        places.Keep("Show");
        projects.StartNew();
        projects.Save("Empty");
        Assert.Empty(desk.GetCuePlaces());

        File.WriteAllText(PlacesFile, "{ broken");
        (Desk next, ProjectStore nextProjects, _) = Start();
        nextProjects.Load("Show");
        Assert.Empty(next.GetCuePlaces());
    }
}
