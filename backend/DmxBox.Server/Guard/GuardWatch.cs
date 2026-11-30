namespace DmxBox.Server.Guard;

/// <summary>
/// What the guard knows of the desk program it watches, and when it restarts it (see <see cref="DeskGuard"/>):
/// the desk answers; it has not answered for a moment; it has not answered for <see cref="Patience"/>, and a
/// countdown of <see cref="Countdown"/> runs, which Keep waiting moves on by <see cref="MoreTime"/> and Restart
/// now ends; or it is being restarted. Times are those of a clock the guard runs (the tests set it by hand).
/// </summary>
internal sealed class GuardWatch
{
    /// <summary>How long the desk program may not answer before the countdown starts (the page shows it then).</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    /// <summary>How long the countdown runs before the desk program is restarted.</summary>
    public static readonly TimeSpan Countdown = TimeSpan.FromSeconds(7);

    /// <summary>What Keep waiting adds to the countdown, every time it is pressed.</summary>
    public static readonly TimeSpan MoreTime = TimeSpan.FromSeconds(10);

    private readonly Lock _lock = new();
    private TimeSpan? _silentSince;
    private TimeSpan? _restartAt;
    private bool _restarting;
    private bool _byHand;

    /// <summary>True when the restart was asked for by hand (Restart now): it is not one of a crash loop.</summary>
    public bool ByHand
    {
        get
        {
            lock (_lock)
                return _byHand;
        }
    }

    /// <summary>The desk program answered: whatever ran, ends.</summary>
    public void Answered()
    {
        lock (_lock)
        {
            if (_restarting)
                return;

            _silentSince = null;
            _restartAt = null;
        }
    }

    /// <summary>The desk program did not answer at "now": from <see cref="Patience"/> on, the countdown runs.</summary>
    /// <param name="now">The guard's clock.</param>
    public void Silent(TimeSpan now)
    {
        lock (_lock)
        {
            _silentSince ??= now;
            if (_restartAt is null && now - _silentSince.Value >= Patience)
                _restartAt = _silentSince.Value + Patience + Countdown;
        }
    }

    /// <summary>Keep waiting: the countdown gets <see cref="MoreTime"/> more. Nothing while none runs.</summary>
    /// <returns>True if the countdown was moved on.</returns>
    public bool KeepWaiting()
    {
        lock (_lock)
        {
            if (_restartAt is not { } at || _restarting)
                return false;

            _restartAt = at + MoreTime;
            return true;
        }
    }

    /// <summary>Restart now: the restart is due at once. Nothing while the desk program answers.</summary>
    /// <param name="now">The guard's clock.</param>
    /// <returns>True if a restart is due now.</returns>
    public bool RestartNow(TimeSpan now)
    {
        lock (_lock)
        {
            if (_silentSince is null || _restarting)
                return false;

            _restartAt = now;
            _byHand = true;
            return true;
        }
    }

    /// <summary>True once the countdown is over: the guard restarts the desk program, and from then on this says "restarting".</summary>
    /// <param name="now">The guard's clock.</param>
    public bool TakeRestart(TimeSpan now)
    {
        lock (_lock)
        {
            if (_restarting || _restartAt is not { } at || now < at)
                return false;

            _restarting = true;
            return true;
        }
    }

    /// <summary>What the guard says to the page.</summary>
    /// <param name="now">The guard's clock.</param>
    public GuardState StateAt(TimeSpan now)
    {
        lock (_lock)
        {
            if (_restarting)
                return new GuardState(GuardState.Restarting, null);
            if (_restartAt is { } at)
                return new GuardState(GuardState.Countdown, Math.Max(0, (int)Math.Ceiling((at - now).TotalSeconds)));

            return new GuardState(_silentSince is null ? GuardState.Answering : GuardState.Silent, null);
        }
    }
}

/// <summary>What the guard says of the desk program it watches.</summary>
/// <param name="State"><see cref="Answering"/>, <see cref="Silent"/>, <see cref="Countdown"/> or <see cref="Restarting"/>.</param>
/// <param name="SecondsLeft">While the countdown runs: whole seconds until the restart.</param>
internal sealed record GuardState(string State, int? SecondsLeft)
{
    /// <summary>The desk program answers.</summary>
    public const string Answering = "answering";

    /// <summary>It has not answered for a moment.</summary>
    public const string Silent = "silent";

    /// <summary>It has not answered for <see cref="GuardWatch.Patience"/>: the countdown to its restart runs.</summary>
    public const string Countdown = "countdown";

    /// <summary>It is being restarted.</summary>
    public const string Restarting = "restarting";
}
