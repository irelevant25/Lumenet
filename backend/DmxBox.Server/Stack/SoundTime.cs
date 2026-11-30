namespace DmxBox.Server.Stack;

/// <summary>
/// A moment of a sound, which a cue of the stack can come at instead of GO (<see cref="Step.At"/>):
/// when the sound plays and reaches it, the stack goes to the cue. With <see cref="Timecode"/> for the
/// sound it is a time of the timecode from outside instead, which the stack follows the same way.
/// </summary>
/// <param name="Sound">The sound, 1-512; or <see cref="Timecode"/>.</param>
/// <param name="Seconds">
/// Where in its file (of a track: in the track), in seconds from its start. For the timecode its time as
/// <see cref="TimecodeValue.LabelSeconds"/> has it: 01:00:00:12 is 3600.12.
/// </param>
/// <remarks>Public only because <see cref="IDeskClient"/> has to be.</remarks>
public sealed record SoundTime(int Sound, double Seconds)
{
    /// <summary>The latest moment there can be: more than a day of music.</summary>
    public const double MaxSeconds = 99_999.99;

    /// <summary>
    /// The "sound" of a cue that comes at a time of the timecode from outside (MIDI timecode or Art-Net
    /// timecode, see <see cref="TimecodeInput"/>), "01:00:00:12", rather than at a moment of a sound.
    /// </summary>
    public const int Timecode = 0;

    /// <summary>Checks a moment from a UI or a file, and rounds it to hundredths of a second.</summary>
    /// <exception cref="DeskException">The sound or the seconds are out of range.</exception>
    internal SoundTime Checked()
    {
        if (Sound == Timecode)
        {
            if (TimecodeValue.FromLabelSeconds(Seconds) is null)
                throw new DeskException("A time of the timecode is from 00:00:00:00 to 23:59:59:29.");
            return this with { Seconds = Math.Round(Seconds, 2) };
        }

        if (Sound < 1 || Sound > Sounds.Sound.MaxSounds)
            throw new DeskException($"A cue comes at a moment of a sound from 1 to {Sounds.Sound.MaxSounds}, not of sound {Sound}.");
        // "Not a number" fails both comparisons, so it is refused as well.
        if (!(Seconds >= 0 && Seconds <= MaxSeconds))
            throw new DeskException(FormattableString.Invariant($"A moment of a sound is from 0 to {MaxSeconds} seconds."));

        return this with { Seconds = Math.Round(Seconds, 2) };
    }
}
