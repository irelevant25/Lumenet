using System.Text.Json;
using System.Text.Json.Serialization;

namespace DmxBox.Server.Recovery;

/// <summary>
/// The show the desk program kept when it stopped, as every page shows it while the desk waits for the
/// owner's choice (the start option "ask"): the project, the cue the stack stood at, and when it was kept.
/// </summary>
/// <param name="Project">The name of the project of the show.</param>
/// <param name="Cue">The cue the stack stood at, "22.0"; null while the stack was off.</param>
/// <param name="Kept">When the desk program last kept it, as "2026-11-30T21:43:12+01:00".</param>
/// <param name="Problem">Why the show cannot continue (its project cannot be opened); null while it can.</param>
/// <remarks>Public only because <see cref="IDeskClient"/> has to be.</remarks>
public sealed record RecoveryView(string Project, string? Cue, string Kept, string? Problem);

/// <summary>
/// The way back into a show after the desk program stopped in the middle of it: a crash, a PC that went
/// off, a program ended in the Task Manager. While it runs, the live state of the desk (see
/// <see cref="Desk.TakeShowState"/>) is kept in show-state.json beside the autosave file every second,
/// and at once after every move of the stack; a desk program that is quit as it should be takes the file
/// away. When it starts and finds the file, it opens the show's project (the autosave brings unsaved work
/// back first), holds the output so that the boxes keep the look they held, and, as the start options
/// say, asks every page whether the show continues, continues by itself, or starts clean.
/// </summary>
internal sealed class ShowRecovery
{
    /// <summary>The name of the file, beside the autosave file.</summary>
    public const string FileName = "show-state.json";

    /// <summary>How long the light takes to come back in on a stage that went dark meanwhile (a box that restarted).</summary>
    public const double ComeBackSeconds = 2;

    // How often the state is kept at least while something runs, besides after every move of the stack.
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(1);

    // How long a show that continues by itself waits at the start, with the output held, for the boxes to be
    // found: one that restarted meanwhile is dark, and its light comes back in.
    private static readonly TimeSpan FindBoxes = TimeSpan.FromSeconds(3);

    private const string Format = "lumenet-show-state";
    private const int Version = 1;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    private readonly Lock _lock = new();
    private readonly string _path;
    private readonly Desk _desk;
    private readonly ProjectStore _projects;
    private readonly StartOptionsStore _options;
    private readonly Func<TimeSpan[]> _boxUptimes;
    private readonly ILogger _log;
    private readonly TimeProvider _time;
    private readonly long _started;

    // The show found at the start while the owner has not chosen yet; null otherwise.
    private KeptShow? _pending;

    // Why the pending show cannot continue; null while it can.
    private string? _problem;

    // When a show that continues by itself does (the start options "continue"); null otherwise.
    private TimeSpan? _continueAt;

    // The file holds a state of this run; the stack's count and when it was written.
    private bool _written;
    private long _writtenStack = -1;
    private TimeSpan _writtenAt;
    private bool _writeFailed;

    /// <summary>Puts the recovery together; nothing is read before <see cref="Begin"/>.</summary>
    /// <param name="path">Usually show-state.json beside the autosave file.</param>
    /// <param name="desk">The desk whose state is kept and put back.</param>
    /// <param name="projects">The open project, which the show belongs to.</param>
    /// <param name="options">The start options: what to do after a crash, and how the sounds come back.</param>
    /// <param name="boxUptimes">How long each connected box has had power: a shorter time than since the state was kept means its stage went dark.</param>
    /// <param name="log">The log.</param>
    /// <param name="time">The clock of the times written; the tests pass one of their own.</param>
    public ShowRecovery(
        string path, Desk desk, ProjectStore projects, StartOptionsStore options, Func<TimeSpan[]> boxUptimes, ILogger log, TimeProvider? time = null)
    {
        _path = Path.GetFullPath(path);
        _desk = desk;
        _projects = projects;
        _options = options;
        _boxUptimes = boxUptimes;
        _log = log;
        _time = time ?? TimeProvider.System;
        _started = _time.GetTimestamp();
    }

    // Time since this run of the desk program made the recovery.
    private TimeSpan Elapsed => _time.GetElapsedTime(_started);

    /// <summary>A show continued by itself (the start options "continue"): the pages take the desk anew.</summary>
    public event Action? Continued;

    /// <summary>The show waiting for the owner's choice; null while none waits.</summary>
    public RecoveryView? Offer
    {
        get
        {
            lock (_lock)
                return _pending is { } show ? new RecoveryView(show.Name, show.State.Stack.Live ? show.State.Stack.Current : null, show.Kept.ToString("yyyy-MM-ddTHH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture), _problem) : null;
        }
    }

    /// <summary>
    /// At the start of the desk program, once the project of the autosave or the last one is open: the
    /// show it kept when it stopped, if there is one. As the start options say, it waits for the owner
    /// with the output held, continues by itself, or starts clean.
    /// </summary>
    public void Begin()
    {
        lock (_lock)
        {
            if (Read() is not { } show)
                return;

            switch (_options.Current.AfterCrash)
            {
                case StartOptions.Clean:
                    _log.LogInformation("The desk program stopped in a show of {Project} ({Kept:HH:mm:ss}); it starts clean, as the start options say.", show.Name, show.Kept);
                    TryDelete();
                    return;

                case StartOptions.Continue:
                    _pending = show;
                    _desk.HoldOutput();
                    _continueAt = Elapsed + FindBoxes;
                    _log.LogInformation("The desk program stopped in a show of {Project} ({Kept:HH:mm:ss}); it continues by itself once the boxes are found.", show.Name, show.Kept);
                    return;

                default:
                    _pending = show;
                    _desk.HoldOutput();
                    _log.LogInformation("The desk program stopped in a show of {Project} ({Kept:HH:mm:ss}); the output is held until a page says whether it continues.", show.Name, show.Kept);
                    return;
            }
        }
    }

    /// <summary>
    /// The show continues: its project opens if another one is open, the desk takes the state it had, and
    /// the output goes out again (coming back in over <see cref="ComeBackSeconds"/> where a box restarted).
    /// </summary>
    /// <returns>True if the project was opened for it (the pages then take the whole project anew).</returns>
    /// <exception cref="DeskException">No show waits, or its project cannot be opened.</exception>
    public bool Continue()
    {
        lock (_lock)
        {
            if (_pending is null)
                throw new DeskException("No show waits to continue.");

            return ContinueNow();
        }
    }

    /// <summary>The show does not continue: the output goes out again from the desk as it is, and the kept state goes.</summary>
    /// <exception cref="DeskException">No show waits.</exception>
    public void StartClean()
    {
        lock (_lock)
        {
            if (_pending is null)
                throw new DeskException("No show waits.");

            _pending = null;
            _problem = null;
            _continueAt = null;
            TryDelete();
            _desk.ReleaseOutput();
        }
    }

    /// <summary>
    /// Keeps the live state in the file: after every move of the stack, and every second while something
    /// runs; takes the file away once nothing runs. Nothing while a show waits for the owner's choice.
    /// </summary>
    public void Keep()
    {
        if (ContinueByItself())
            Continued?.Invoke();

        lock (_lock)
        {
            if (_pending is not null)
                return;

            long stack = _desk.StackChanges;
            TimeSpan now = Elapsed;
            if (_written && stack == _writtenStack && now - _writtenAt < Every)
                return;

            ShowState? state = _desk.TakeShowState();
            if (state is null)
            {
                if (_written)
                    TryDelete();
                _written = false;
                return;
            }

            ProjectInfo project = _projects.Current;
            Write(new FileShape { Format = Format, Version = Version, Kept = _time.GetLocalNow(), Project = project.Name, Path = project.Path, State = state });
            _written = true;
            _writtenStack = stack;
            _writtenAt = now;
        }
    }

    /// <summary>The desk program is quit as it should be: the file goes, unless a show still waits for the owner's choice.</summary>
    public void Forget()
    {
        lock (_lock)
        {
            if (_pending is null)
                TryDelete();
        }
    }

    // A show that continues by itself, once the boxes had their time to be found; true when it did.
    private bool ContinueByItself()
    {
        lock (_lock)
        {
            if (_pending is not { } show || _continueAt is not { } at || Elapsed < at)
                return false;

            _continueAt = null;
            try
            {
                ContinueNow();
                _log.LogInformation("The show of {Project} continued by itself, as it stood at {Kept:HH:mm:ss}.", show.Name, show.Kept);
                return true;
            }
            catch (DeskException e)
            {
                _problem = e.Message;
                _log.LogWarning("The show of {Project} could not continue by itself: {Reason} The pages ask what to do.", show.Name, e.Message);
                return false;
            }
        }
    }

    // Call with the lock held.
    private bool ContinueNow()
    {
        KeptShow show = _pending!;
        bool opened = OpenProjectOf(show);
        _desk.RestoreShowState(show.State, _options.Current.SoundFade);

        // A box with power all along held the look: it gets the same levels again, and nothing changes.
        // One that restarted since (a PC that went off) is dark: the light comes back in.
        TimeSpan since = _time.GetLocalNow() - show.Kept;
        bool dark = _boxUptimes().Any(uptime => uptime < since);
        _desk.ReleaseOutput(dark ? ComeBackSeconds : 0);
        _pending = null;
        _problem = null;
        _continueAt = null;
        _written = false;
        return opened;
    }

    // Call with the lock held. The show's project, unless it is open: from its file in the projects folder,
    // or the example of its name. One the autosave brought back is open already.
    private bool OpenProjectOf(KeptShow show)
    {
        ProjectInfo current = _projects.Current;
        bool sameFile = show.Path is not null && current.Path is not null && string.Equals(Path.GetFullPath(show.Path), Path.GetFullPath(current.Path), StringComparison.OrdinalIgnoreCase);
        if (sameFile || (show.Path is null && current.Path is null && current.Name == show.Name))
            return false;

        if (_desk.GetPlayback().Stack.Live)
            _desk.SetStackLive(false);

        if (show.Path is { } path
            && string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), _projects.Folder, StringComparison.OrdinalIgnoreCase)
            && File.Exists(path))
        {
            _projects.Load(Path.GetFileNameWithoutExtension(path));
            return true;
        }

        if (show.Path is null && _projects.List().Examples.Contains(show.Name, StringComparer.Ordinal))
        {
            _projects.OpenExample(show.Name);
            return true;
        }

        throw new DeskException($"The project of the show, \"{show.Name}\", cannot be opened: its file is not in the projects folder any more. Start clean, and load the project.");
    }

    // Call with the lock held. The kept show; null when there is none, or its file cannot be used (then it is put aside).
    private KeptShow? Read()
    {
        if (!File.Exists(_path))
            return null;

        try
        {
            FileShape? shape = JsonSerializer.Deserialize<FileShape>(File.ReadAllText(_path), Options);
            if (shape is not { Format: Format, Version: Version, State: { } state, Project: { Length: > 0 } project, Kept: { } kept })
                throw new JsonException("It is no kept show of Lumenet.");

            return new KeptShow(project, shape.Path, kept, state);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            string aside = Path.ChangeExtension(_path, ".damaged.json");
            _log.LogWarning("The kept show {File} cannot be used ({Reason}): the desk starts clean. It is kept as {Aside}.", _path, e.Message, aside);
            try
            {
                File.Move(_path, aside, overwrite: true);
            }
            catch (Exception moving) when (moving is IOException or UnauthorizedAccessException)
            {
                // It stays; the next start tells of it again.
            }

            return null;
        }
    }

    // Call with the lock held. Writes a temporary file first and then moves it over the real one: the file
    // is always whole, the old state or the new one.
    private void Write(FileShape shape)
    {
        try
        {
            string? folder = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            string temporary = _path + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, shape, Options);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, _path, overwrite: true);
            _writeFailed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Tried again at the next round; told once, not every second.
            if (!_writeFailed)
                _log.LogWarning("The live show cannot be kept in {File}: {Reason}", _path, e.Message);
            _writeFailed = true;
        }
    }

    private void TryDelete()
    {
        try
        {
            File.Delete(_path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log.LogWarning("The kept show {File} cannot be deleted: {Reason}", _path, e.Message);
        }
    }

    // A show kept by an earlier run of the desk program.
    private sealed record KeptShow(string Name, string? Path, DateTimeOffset Kept, ShowState State);

    // The file as JSON.
    private sealed class FileShape
    {
        [JsonPropertyOrder(-2)]
        public string? Format { get; set; }

        [JsonPropertyOrder(-1)]
        public int Version { get; set; }

        public DateTimeOffset? Kept { get; set; }

        public string? Project { get; set; }

        public string? Path { get; set; }

        public ShowState? State { get; set; }
    }
}
