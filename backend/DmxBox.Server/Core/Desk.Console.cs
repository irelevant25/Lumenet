namespace DmxBox.Server.Core;

/// <summary>
/// The console of the project (the Console view), see <see cref="ConsolePlan"/>, and the clocks of it
/// that run: when each was started is the desk's, so that every page shows the same time.
/// </summary>
internal sealed partial class Desk
{
    // The console of the project. A new project, and one without a console, has none.
    private ConsolePlan _console = ConsolePlan.Empty;

    // The clocks of the console that run, by their numbers: when each was started, in seconds of Now.
    private readonly Dictionary<int, double> _clockStarts = [];

    /// <summary>The console of the project.</summary>
    public ConsolePlan ConsolePlan
    {
        get
        {
            lock (_lock)
            {
                return _console;
            }
        }
    }

    /// <summary>
    /// Takes the console as the owner laid it out, whole. It belongs to the project, which then has
    /// something to save; like everything that is stored, it cannot change while the stack is live.
    /// A clock that is gone from it stops.
    /// </summary>
    /// <param name="plan">The whole console as it is to be.</param>
    /// <returns>True if it differs from the console the desk had.</returns>
    /// <exception cref="DeskException">Something in it cannot be used, or the stack is live.</exception>
    public bool SetConsole(ConsolePlan? plan)
    {
        ConsolePlan kept = (plan ?? throw new DeskException("The console is missing.")).Checked();

        lock (_lock)
        {
            RequireUnlocked();
            if (kept.SameAs(_console))
                return false;

            PutConsole(kept);
            _projectChanges++;
            return true;
        }
    }

    /// <summary>The clocks of the console that run, each with how long ago it started.</summary>
    public ConsoleClock[] GetConsoleClocks()
    {
        lock (_lock)
        {
            double now = Now;
            return [.. _clockStarts.OrderBy(entry => entry.Key).Select(entry => new ConsoleClock(entry.Key, now - entry.Value))];
        }
    }

    /// <summary>Starts a clock of the console again from 0, as a click on it does; one that shows the time of day does not start.</summary>
    /// <param name="id">The number of the clock.</param>
    /// <returns>True if such a clock started.</returns>
    public bool StartConsoleClock(int id)
    {
        lock (_lock)
        {
            if (_console.Find(id) is not ({ Kind: ConsoleControl.ClockKind, Show: not ConsoleControl.Time }, _))
                return false;

            _clockStarts[id] = Now;
            return true;
        }
    }

    /// <summary>
    /// Starts again from 0 every clock of the console that a key of this group starts: what a button of
    /// the group does when it is pressed.
    /// </summary>
    /// <param name="group">The name of the group, as the buttons have it.</param>
    /// <returns>True if a clock started.</returns>
    public bool StartConsoleClocks(string group)
    {
        string name = (group ?? "").Trim();
        if (name.Length == 0)
            return false;

        lock (_lock)
        {
            double now = Now;
            bool started = false;
            foreach (ConsoleControl clock in _console.Controls.Where(control =>
                control is { Kind: ConsoleControl.ClockKind, Show: not ConsoleControl.Time } && control.Group == name))
            {
                _clockStarts[clock.Id] = now;
                started = true;
            }

            return started;
        }
    }

    // Call with the lock held. A console takes the place of the desk's; its clocks that are gone, or
    // show the time of day now, stop.
    private void PutConsole(ConsolePlan plan)
    {
        _console = plan;
        foreach (int id in _clockStarts.Keys.ToArray())
        {
            if (plan.Find(id) is not ({ Kind: ConsoleControl.ClockKind, Show: not ConsoleControl.Time }, _))
                _clockStarts.Remove(id);
        }
    }
}
