using System.Text.Json;
using System.Text.Json.Serialization;

namespace DmxBox.Server.Recovery;

/// <summary>
/// The places of the sounds at the cues of the stack, which the desk notes every time the stack comes to
/// a cue (see Desk.StackGoTo.cs), kept per project in cue-places.json beside the autosave file: Go to cue
/// starts a sound of an earlier cue where it was then, also after the desk program started again. They
/// are no part of the project (a project file is the same after a rehearsal as before it), so they stay
/// on this PC, by the project's name.
/// </summary>
internal sealed class CuePlaces
{
    /// <summary>The name of the file, beside the autosave file.</summary>
    public const string FileName = "cue-places.json";

    private const string Format = "lumenet-cue-places";
    private const int Version = 1;

    // As many projects as this keeps: the oldest go first.
    private const int MaxProjects = 200;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    private readonly Lock _lock = new();
    private readonly string _path;
    private readonly Desk _desk;
    private readonly ILogger _log;

    // By the project's name, in the order they were kept last (the newest at the end): each cue by its
    // number ("22.0"), each sound by its number with its place in seconds.
    private readonly List<(string Project, Dictionary<string, Dictionary<int, double>> Places)> _projects = [];

    private string _project = "";
    private long _kept = -1;

    /// <summary>Reads what the file holds; a file that cannot be read is left aside, and nothing is known.</summary>
    /// <param name="path">Usually cue-places.json beside the autosave file.</param>
    /// <param name="desk">The desk that notes the places.</param>
    /// <param name="log">Where a file that cannot be read or written is told about.</param>
    public CuePlaces(string path, Desk desk, ILogger log)
    {
        _path = path;
        _desk = desk;
        _log = log;
        Read();
    }

    /// <summary>A project was opened (loaded, an example, brought back, new or imported): the desk gets its places.</summary>
    /// <param name="project">The project's name.</param>
    public void Opened(string project)
    {
        lock (_lock)
        {
            _project = project;
            _desk.SetCuePlaces(_projects.Find(entry => entry.Project == project).Places);
            _kept = _desk.CuePlacesChanges;
        }
    }

    /// <summary>Writes the places of the project that is open, when the desk noted new ones or the project got another name.</summary>
    /// <param name="project">The name of the project that is open now.</param>
    public void Keep(string project)
    {
        lock (_lock)
        {
            long changes = _desk.CuePlacesChanges;
            if (changes == _kept && project == _project)
                return;

            Dictionary<string, Dictionary<int, double>> places = _desk.GetCuePlaces();
            _project = project;
            _kept = changes;
            _projects.RemoveAll(entry => entry.Project == project);
            if (places.Count > 0)
                _projects.Add((project, places));
            while (_projects.Count > MaxProjects)
                _projects.RemoveAt(0);

            Write();
        }
    }

    // Call with the lock held.
    private void Write()
    {
        try
        {
            string? folder = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            var shape = new FileShape
            {
                Format = Format,
                Version = Version,
                Projects = [.. _projects.Select(entry => new ProjectPlaces { Name = entry.Project, Cues = entry.Places })],
            };
            string written = _path + ".new";
            File.WriteAllText(written, JsonSerializer.Serialize(shape, Options));
            File.Move(written, _path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log.LogWarning("The places of the sounds at the cues cannot be kept in {File}: {Reason}", _path, e.Message);
        }
    }

    private void Read()
    {
        if (!File.Exists(_path))
            return;

        try
        {
            FileShape? shape = JsonSerializer.Deserialize<FileShape>(File.ReadAllText(_path), Options);
            if (shape is null || shape.Format != Format)
                throw new JsonException("It is no file of the places of the sounds at the cues.");

            foreach (ProjectPlaces project in shape.Projects ?? [])
            {
                if (project.Name is { Length: > 0 } name && project.Cues is { } cues && !_projects.Any(entry => entry.Project == name))
                    _projects.Add((name, cues));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            _log.LogWarning("The places of the sounds at the cues in {File} cannot be read ({Reason}): Go to cue starts the sounds at the moments of the cues.", _path, e.Message);
        }
    }

    // The file as JSON.
    private sealed class FileShape
    {
        [JsonPropertyOrder(-2)]
        public string? Format { get; set; }

        [JsonPropertyOrder(-1)]
        public int Version { get; set; }

        public ProjectPlaces[]? Projects { get; set; }
    }

    private sealed class ProjectPlaces
    {
        public string? Name { get; set; }

        public Dictionary<string, Dictionary<int, double>>? Cues { get; set; }
    }
}
