namespace DmxBox.Server.Midi;

/// <summary>Where a fader of the console stands, as the page that moves it says: 0-255.</summary>
/// <param name="Fader">Its name, "fader.console.12.3".</param>
/// <param name="Position">Where it stands, 0-255.</param>
/// <remarks>Public only because the hub takes it.</remarks>
public sealed record MidiFaderPosition(string Fader, int Position);

/// <summary>
/// The desk's faders for MIDI and OSC, with the faders of the console that only the page can move
/// (<see cref="FaderKind.Console"/>: one of a group of lights or a light, an axis of a pad): the page
/// on the PC that presses the keys moves them (<paramref name="moveOnPage"/>), and says where they
/// stand (<see cref="Report"/>), for the pickup and the motors. Every other fader is the desk's own.
/// </summary>
/// <param name="desk">The desk's own faders.</param>
/// <param name="moveOnPage">Moves a fader of the console by its name on the page; false when no page can.</param>
/// <remarks>Not thread-safe: <see cref="MidiControl"/> holds its lock around it.</remarks>
internal sealed class MidiPageFaders(IMidiDesk desk, Func<string, int, bool> moveOnPage) : IMidiDesk
{
    // Where the page says the faders of the console stand, by their names.
    private readonly Dictionary<string, int> _positions = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public MidiPages Pages
    {
        get => desk.Pages;
        set => desk.Pages = value;
    }

    /// <inheritdoc />
    public int ChannelCount => desk.ChannelCount;

    /// <inheritdoc />
    public void Refresh()
    {
        desk.Refresh();
    }

    /// <inheritdoc />
    public DeskFader? ConsoleFader(int control, int part)
    {
        return desk.ConsoleFader(control, part);
    }

    /// <inheritdoc />
    /// <remarks>A fader of the console the page has not told of yet stands at zero.</remarks>
    public int? PositionOf(DeskFader fader)
    {
        return fader.Kind == FaderKind.Console ? _positions.GetValueOrDefault(NameOf(fader)) : desk.PositionOf(fader);
    }

    /// <inheritdoc />
    public FaderMove Move(DeskFader fader, int position)
    {
        if (fader.Kind != FaderKind.Console)
            return desk.Move(fader, position);

        string name = NameOf(fader);
        if (!moveOnPage(name, position))
            return new FaderMove(null, "No page of the desk is open on the PC to move it.");

        _positions[name] = position;
        return new FaderMove(position, null);
    }

    /// <summary>The page tells where faders of the console stand.</summary>
    /// <param name="faders">Those that changed, or all of them.</param>
    public void Report(IEnumerable<MidiFaderPosition?> faders)
    {
        foreach (MidiFaderPosition? fader in faders)
        {
            if (fader?.Fader is { } name && ControlTarget.Parse(name) is { Fader: FaderKind.Console })
                _positions[name] = Math.Clamp(fader.Position, 0, FaderScale.Top);
        }
    }

    private static string NameOf(DeskFader fader)
    {
        return ControlTarget.ConsoleName(fader.Number, fader.Part);
    }
}
