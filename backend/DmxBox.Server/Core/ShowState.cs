namespace DmxBox.Server.Core;

/// <summary>
/// The live state of the desk at one moment, for a show to continue after the desk program stopped
/// (see Desk.ShowState.cs and Recovery/ShowRecovery.cs): the levels of every fader, the master, blackout,
/// the rate, the stack with its fades and waits, the sequences, the effects and the sounds as they run,
/// the clocks and the lit beat buttons of the console. Nothing a project holds: the project is opened
/// from its file or the autosave. Times are the desk seconds of the program that took it; <see cref="Now"/>
/// is the moment it was taken, and every time is moved on by the gap when it comes back, so that the
/// show goes on from where it stood.
/// </summary>
internal sealed class ShowState
{
    /// <summary>The desk seconds of the moment it was taken.</summary>
    public double Now { get; set; }

    /// <summary>The level of every channel fader of the project's universes, as Base64.</summary>
    public string Channels { get; set; } = "";

    /// <summary>The level of every memory fader, as Base64.</summary>
    public string MemoryLevels { get; set; } = "";

    public int Master { get; set; } = Desk.MaxLevel;

    public bool Blackout { get; set; }

    public double Bpm { get; set; }

    public bool RateOn { get; set; }

    public double SoundDecibels { get; set; }

    public bool SoundMute { get; set; }

    /// <summary>The count of the claims of the attributes, and the channels and memories that hold one (latest takes precedence).</summary>
    public long Claims { get; set; }

    public Dictionary<int, long> ChannelClaims { get; set; } = [];

    public Dictionary<int, long> MemoryClaims { get; set; } = [];

    public List<SequenceRunState> Sequences { get; set; } = [];

    public long EffectStarts { get; set; }

    public List<EffectRunState> Effects { get; set; } = [];

    public long SoundStarts { get; set; }

    public List<SoundRunState> Sounds { get; set; } = [];

    public StackRunState Stack { get; set; } = new();

    public List<ClockState> Clocks { get; set; } = [];

    public int[] BeatsLit { get; set; } = [];
}

/// <summary>A sequence that runs: its memory, when it started (desk seconds), its seed, and the step of a sound it saw last.</summary>
internal sealed record SequenceRunState(int Memory, double Start, int Seed, long SeenRound, int SeenStep);

/// <summary>An effect as it plays: its fader and the move of it, its live values and where its cycle stands.</summary>
internal sealed record EffectRunState(
    int Number,
    bool Running,
    byte Level,
    bool Moving,
    double MoveFrom,
    byte MoveTo,
    double MoveStart,
    double MoveTime,
    double Speed,
    int Size,
    int Spread,
    double PhaseBase,
    double PhaseAt,
    long Claim);

/// <summary>
/// A sound as it plays: its fader and the move of it, whether it plays and where in its file, and whether
/// Pause of the stack or of the Sounds view holds it (the latter missing from an older state: false).
/// </summary>
internal sealed record SoundRunState(
    int Number,
    byte Level,
    bool Moving,
    double MoveFrom,
    byte MoveTo,
    double MoveStart,
    double MoveTime,
    bool Voice,
    bool Ended,
    double Position,
    long StartOrder,
    double Length,
    bool EndFading,
    bool Paused,
    bool Unheard,
    bool HandPaused = false);

/// <summary>A fader the stack holds or moves: "channel", "memory", "effect" or "sound", and its number.</summary>
internal sealed record FaderState(string Kind, int Number);

/// <summary>A move of a fader by the stack: from when (desk seconds), how long, from where to where.</summary>
internal sealed record MoveState(FaderState Fader, double Start, double Seconds, int From, int To);

/// <summary>A crossfade of the stack as it runs: its faders, its looks at the start and the end, Base64; its times.</summary>
internal sealed record CrossfadeState(
    double Start,
    double Up,
    double Elapsed,
    List<CrossfadeFaderState> Faders,
    string From,
    string To,
    double[] DownOf);

/// <summary>A fader that takes part in a crossfade, with the levels it goes from and to.</summary>
internal sealed record CrossfadeFaderState(FaderState Fader, byte From, byte To);

/// <summary>
/// The stack as it plays: live or not, the cue that is on and the cues that are on (by their numbers,
/// "22.0"), its phase and when that ends, a pause, and the faders it moves.
/// </summary>
internal sealed class StackRunState
{
    public bool Live { get; set; }

    public string? Current { get; set; }

    public List<string> On { get; set; } = [];

    public string Phase { get; set; } = Desk.Idle;

    public double PhaseEnd { get; set; }

    public bool Paused { get; set; }

    public double PausedAt { get; set; }

    public List<MoveState> Moves { get; set; } = [];

    public CrossfadeState? Crossfade { get; set; }
}

/// <summary>A clock of the console that was started: when it stood at 0 (desk seconds), and how long it had run when paused.</summary>
internal sealed record ClockState(int Id, double Start, double? Paused);
