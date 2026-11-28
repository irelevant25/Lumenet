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

    /// <summary>The clocks of the console that run, each with how long ago it started.</summary>
    public ConsoleClock[] GetConsoleClocks()
    {
        return _desk.GetConsoleClocks();
    }

    /// <summary>Starts a clock of the console again from 0, as a click on it does. Every UI hears of it.</summary>
    /// <param name="id">The number of the clock.</param>
    public async Task StartConsoleClock(int id)
    {
        if (_desk.StartConsoleClock(id))
            await Clients.All.ConsoleClocksChanged(_desk.GetConsoleClocks());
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
