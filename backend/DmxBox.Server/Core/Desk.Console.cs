namespace DmxBox.Server.Core;

/// <summary>
/// The console of the project (the Console view), see <see cref="ConsolePlan"/>, its clocks that were
/// started and its buttons of the beat that are lit: they are the desk's, so that every page shows the
/// same time and the same lit buttons.
/// </summary>
internal sealed partial class Desk
{
    // The console of the project. A new project, and one without a console, has none.
    private ConsolePlan _console = ConsolePlan.Empty;

    // The clocks of the console that were started, by their numbers: when each would have stood at 0 (in
    // seconds of Now, moved on by its pauses), and how long it had run when it was paused (null while it runs).
    private readonly Dictionary<int, ClockRun> _clocks = [];

    // The buttons of the beat that are lit, by their numbers: they flash on the beats of their Sound to light.
    private readonly HashSet<int> _beatsLit = [];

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

    /// <summary>The clocks of the console that were started, each with how long it has run and whether it is paused.</summary>
    public ConsoleClock[] GetConsoleClocks()
    {
        lock (_lock)
        {
            double now = Now;
            return [.. _clocks.OrderBy(entry => entry.Key).Select(entry =>
                new ConsoleClock(entry.Key, entry.Value.Paused ?? now - entry.Value.Start, entry.Value.Paused is not null))];
        }
    }

    /// <summary>
    /// A click on a clock of the console: one at its start starts, one that runs pauses where it is, one
    /// that is paused goes on from there. A clock whose click is switched off, or that shows the time of
    /// day, stays as it is.
    /// </summary>
    /// <param name="id">The number of the clock.</param>
    /// <returns>True if the clock started, paused or went on.</returns>
    public bool PressConsoleClock(int id)
    {
        lock (_lock)
        {
            if (CountingClock(id) is not { Click: true })
                return false;

            double now = Now;
            _clocks[id] = !_clocks.TryGetValue(id, out ClockRun run) ? new ClockRun(now, null)
                : run.Paused is { } ran ? new ClockRun(now - ran, null)
                : run with { Paused = now - run.Start };
            return true;
        }
    }

    /// <summary>
    /// A clock of the console held down for a second: it goes back to its start (0, or the whole countdown)
    /// and stays there. One whose hold is switched off stays as it is.
    /// </summary>
    /// <param name="id">The number of the clock.</param>
    /// <returns>True if it had been started and is back at its start now.</returns>
    public bool ResetConsoleClock(int id)
    {
        lock (_lock)
        {
            return CountingClock(id) is { Hold: true } && _clocks.Remove(id);
        }
    }

    /// <summary>
    /// Starts again from 0 every clock of the console that a key of this group starts, also one that is
    /// paused: what a button of the group does when it is pressed.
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
                _clocks[clock.Id] = new ClockRun(now, null);
                started = true;
            }

            return started;
        }
    }

    /// <summary>The buttons of the beat that are lit, by their numbers, from the lowest.</summary>
    public int[] GetConsoleBeats()
    {
        lock (_lock)
        {
            return [.. _beatsLit.Order()];
        }
    }

    /// <summary>
    /// Lights a button of the beat, so that it flashes what it drives on the beats of its Sound to light,
    /// or puts it out. Lit, it puts out the other buttons of the beat in its group. It is no part of the
    /// project: a project opened or new has every one out.
    /// </summary>
    /// <param name="id">The number of the button.</param>
    /// <param name="on">True to light it.</param>
    /// <returns>True if a button was lit or put out.</returns>
    public bool SetConsoleBeat(int id, bool on)
    {
        lock (_lock)
        {
            if (_console.Find(id) is not ({ Kind: ConsoleControl.ButtonKind, Mode: ConsoleControl.Beat } button, _))
                return false;
            if (!on)
                return _beatsLit.Remove(id);

            bool changed = _beatsLit.Add(id);
            if (button.Group.Length > 0)
            {
                foreach (ConsoleControl other in _console.Controls.Where(control => control.Id != id
                    && control is { Kind: ConsoleControl.ButtonKind, Mode: ConsoleControl.Beat }
                    && control.Group == button.Group))
                {
                    changed |= _beatsLit.Remove(other.Id);
                }
            }

            return changed;
        }
    }

    // Call with the lock held. The clock of this number that counts (since or down); null when there is none.
    private ConsoleControl? CountingClock(int id)
    {
        return _console.Find(id) is ({ Kind: ConsoleControl.ClockKind, Show: not ConsoleControl.Time } clock, _) ? clock : null;
    }

    // Call with the lock held. No clock of the console started, no button of the beat lit: a project new or opened.
    private void ClearConsoleRun()
    {
        _clocks.Clear();
        _beatsLit.Clear();
    }

    // Call with the lock held. A console takes the place of the desk's; its clocks that are gone, or
    // show the time of day now, stop, and its buttons that are gone, or no more of the beat, go out.
    private void PutConsole(ConsolePlan plan)
    {
        _console = plan;
        foreach (int id in _clocks.Keys.ToArray())
        {
            if (CountingClock(id) is null)
                _clocks.Remove(id);
        }

        _beatsLit.RemoveWhere(id => plan.Find(id) is not ({ Kind: ConsoleControl.ButtonKind, Mode: ConsoleControl.Beat }, _));
    }

    // A clock that was started: the Now at which it would have stood at 0, and how long it had run when it
    // was paused (null while it runs).
    private readonly record struct ClockRun(double Start, double? Paused);
}
