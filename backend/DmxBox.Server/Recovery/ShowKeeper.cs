namespace DmxBox.Server.Recovery;

/// <summary>
/// Keeps, while the desk program runs, what it needs to find its way back into a show: the live state
/// (see <see cref="ShowRecovery.Keep"/>: at once after a move of the stack, at least every second while
/// something runs), and the places of the sounds at the cues (see <see cref="CuePlaces"/>), every second.
/// A desk program that is quit as it should be takes the live state away.
/// </summary>
internal sealed class ShowKeeper : BackgroundService
{
    // Often enough that a GO is kept a fifth of a second after it; the state is written only when it is due.
    private static readonly TimeSpan Round = TimeSpan.FromMilliseconds(200);
    private const int RoundsPerPlaces = 5;

    private readonly ShowRecovery _recovery;
    private readonly CuePlaces _places;
    private readonly ProjectStore _projects;
    private readonly ILogger<ShowKeeper> _log;
    private int _round;

    /// <summary>Puts the keeper together; the host starts it.</summary>
    /// <param name="recovery">Keeps the live state.</param>
    /// <param name="places">The places of the sounds at the cues.</param>
    /// <param name="projects">The open project, by whose name the places are kept.</param>
    /// <param name="log">Gets a line when a round fails.</param>
    public ShowKeeper(ShowRecovery recovery, CuePlaces places, ProjectStore projects, ILogger<ShowKeeper> log)
    {
        _recovery = recovery;
        _places = places;
        _projects = projects;
        _log = log;
    }

    /// <summary>One round: whatever is due is written. The tests call it by hand.</summary>
    public void Keep()
    {
        _recovery.Keep();
        if (++_round % RoundsPerPlaces == 0)
            _places.Keep(_projects.Current.Name);
    }

    /// <inheritdoc/>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        _places.Keep(_projects.Current.Name);
        _recovery.Forget();
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Round);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    Keep();
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // One failed round must not stop the keeping for good.
                    _log.LogError(e, "A round of keeping the show failed.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The server is shutting down.
        }
    }
}
