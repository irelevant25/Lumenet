namespace DmxBox.Server.Api;

// The hub's part for the console: its pages and controls, and its clocks.
internal partial class DeskHub
{
    /// <summary>The console of the project: its pages and their controls.</summary>
    public ConsolePlan GetConsole()
    {
        return _desk.ConsolePlan;
    }

    /// <summary>
    /// Takes the console as the owner laid it out, whole: a control added, moved, changed or taken
    /// away, a page added or renamed. Every UI gets the console as the desk keeps it. Changes in quick
    /// succession, as while a control is dragged, are one step of the history.
    /// </summary>
    /// <param name="plan">The console as it is to be.</param>
    public async Task SetConsole(ConsolePlan plan)
    {
        bool changed;
        using (_history.Change("the console", "console"))
            changed = _desk.SetConsole(plan);

        if (changed)
            await Clients.All.ConsoleChanged(_desk.ConsolePlan);

        await TellProjectAsync();
    }

    /// <summary>The clocks of the console that were started, each with how long it has run and whether it is paused.</summary>
    public ConsoleClock[] GetConsoleClocks()
    {
        return _desk.GetConsoleClocks();
    }

    /// <summary>
    /// A click on a clock of the console: it starts, pauses or goes on (see <see cref="Desk.PressConsoleClock"/>).
    /// Every UI hears of it.
    /// </summary>
    /// <param name="id">The number of the clock.</param>
    public async Task PressConsoleClock(int id)
    {
        if (_desk.PressConsoleClock(id))
            await Clients.All.ConsoleClocksChanged(_desk.GetConsoleClocks());
    }

    /// <summary>A clock of the console held down for a second: it goes back to its start and stays there. Every UI hears of it.</summary>
    /// <param name="id">The number of the clock.</param>
    public async Task ResetConsoleClock(int id)
    {
        if (_desk.ResetConsoleClock(id))
            await Clients.All.ConsoleClocksChanged(_desk.GetConsoleClocks());
    }

    /// <summary>The buttons of the beat that are lit, by their numbers.</summary>
    public int[] GetConsoleBeats()
    {
        return _desk.GetConsoleBeats();
    }

    /// <summary>
    /// Lights a button of the beat or puts it out (see <see cref="Desk.SetConsoleBeat"/>). Every UI hears
    /// of it.
    /// </summary>
    /// <param name="id">The number of the button.</param>
    /// <param name="on">True to light it.</param>
    public async Task SetConsoleBeat(int id, bool on)
    {
        if (_desk.SetConsoleBeat(id, on))
            await Clients.All.ConsoleBeatsChanged(_desk.GetConsoleBeats());
    }

    /// <summary>
    /// A button of a group was pressed on the console: every clock that the keys of the group start
    /// begins again from 0. Every UI hears of it.
    /// </summary>
    /// <param name="group">The name of the group.</param>
    public async Task StartConsoleClocks(string group)
    {
        if (_desk.StartConsoleClocks(group))
            await Clients.All.ConsoleClocksChanged(_desk.GetConsoleClocks());
    }
}
