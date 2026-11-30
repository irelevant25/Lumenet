namespace DmxBox.Server.Api;

// The start of the desk program and its way back after a crash: the start options, and the show the desk
// program kept when it stopped in the middle of it.
internal sealed partial class DeskHub
{
    /// <summary>
    /// What the desk program does as it starts: whether it opens the project that was open last, what it
    /// does when it stopped in the middle of a show, and how the sounds come back when the show continues.
    /// </summary>
    public StartOptions GetStartOptions()
    {
        return _startOptions.Current;
    }

    /// <summary>
    /// Sets the start options, which the desk program keeps for its next start. Only a page on the PC can:
    /// they belong to the PC, as the autosave does.
    /// </summary>
    /// <param name="options">The options: OpenLastProject, AfterCrash ("ask", "continue" or "clean") and SoundFade.</param>
    /// <returns>The options as they are now.</returns>
    public async Task<StartOptions> SetStartOptions(StartOptions options)
    {
        RequireLocal("What the desk program does as it starts can only be set on the PC.");
        StartOptions set = _startOptions.Set(options ?? throw new DeskException("The start options are missing."));
        await Clients.Group(LanAccess.PcGroup).StartOptionsChanged(set);
        return set;
    }

    /// <summary>
    /// The show the desk program kept when it stopped in the middle of it, while it waits for a page to say
    /// whether it continues: the output is held meanwhile. Null while none waits.
    /// </summary>
    public RecoveryView? GetRecovery()
    {
        return _recovery.Offer;
    }

    /// <summary>
    /// The show continues where it stood: its project opens if another one is open, every fader, the stack,
    /// the effects, the sounds and the console's clocks come back, and the output goes out again. Every page
    /// takes the whole desk anew.
    /// </summary>
    public async Task ContinueShow()
    {
        if (_recovery.Continue())
            _history.Clear();

        await TellRecoveredAsync();
    }

    /// <summary>
    /// The show does not continue: the output goes out from the desk as it is (every fader at zero, the
    /// stack off), and the kept show goes. Every page takes the whole desk anew.
    /// </summary>
    public async Task StartClean()
    {
        _recovery.StartClean();
        await TellRecoveredAsync();
    }

    // After the choice: every page takes the whole desk anew (RecoveryChanged with none).
    private async Task TellRecoveredAsync()
    {
        await TellDeskAsync();
        await TellPlaybackAsync();
        await Clients.All.RecoveryChanged(null);
    }
}
