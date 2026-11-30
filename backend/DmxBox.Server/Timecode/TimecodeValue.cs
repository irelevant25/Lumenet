using System.Globalization;

namespace DmxBox.Server.Timecode;

/// <summary>
/// A time of a timecode, as it is written: hours, minutes, seconds and frames, "01:02:03:04". Its frames
/// go up to 29: 30 frames a second at most (24, 25 and 29.97 have fewer).
/// </summary>
/// <param name="Hours">0 to 23.</param>
/// <param name="Minutes">0 to 59.</param>
/// <param name="Seconds">0 to 59.</param>
/// <param name="Frames">0 to 29.</param>
internal readonly record struct TimecodeValue(int Hours, int Minutes, int Seconds, int Frames)
{
    /// <summary>The highest frame there is: 30 frames a second at most.</summary>
    public const int MaxFrames = 29;

    /// <summary>
    /// The time on a clock that every rate shares: its seconds, and its frames as hundredths. 01:00:00:12
    /// is 3600.12. A later time is more, whatever the rate, and a cue keeps its time so (see
    /// <see cref="Stack.SoundTime.Timecode"/>); it is not the time in real seconds.
    /// </summary>
    public double LabelSeconds => ((Hours * 60) + Minutes) * 60 + Seconds + (Frames / 100.0);

    /// <summary>True for a time that can be written: hours below 24, frames up to 29.</summary>
    public bool IsValid => Hours is >= 0 and < 24 && Minutes is >= 0 and < 60 && Seconds is >= 0 and < 60
        && Frames is >= 0 and <= MaxFrames;

    /// <summary>The time a label clock stands for (see <see cref="LabelSeconds"/>); null for none that can be written.</summary>
    /// <param name="seconds">The seconds, with the frames as hundredths.</param>
    public static TimecodeValue? FromLabelSeconds(double seconds)
    {
        if (!(seconds >= 0 && seconds < 24 * 3600))
            return null;
        long hundredths = (long)Math.Round(seconds * 100);
        var value = new TimecodeValue(
            (int)(hundredths / 360_000),
            (int)(hundredths / 6_000 % 60),
            (int)(hundredths / 100 % 60),
            (int)(hundredths % 100));
        return value.IsValid ? value : null;
    }

    /// <summary>
    /// A time as it is typed: "01:02:03:04", or with a dot or a semicolon before the frames
    /// ("01:02:03.04", "01:02:03;04"); null for anything else.
    /// </summary>
    /// <param name="text">The text.</param>
    public static TimecodeValue? Parse(string? text)
    {
        string[] parts = (text ?? "").Trim().Split(':', '.', ';');
        if (parts.Length != 4)
            return null;
        int[] numbers = new int[4];
        for (int index = 0; index < 4; index++)
        {
            if (parts[index].Length is < 1 or > 2
                || !int.TryParse(parts[index], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[index]))
            {
                return null;
            }
        }

        var value = new TimecodeValue(numbers[0], numbers[1], numbers[2], numbers[3]);
        return value.IsValid ? value : null;
    }

    /// <summary>The time some frames later, at a rate of so many frames a second; after 23:59:59 it begins at 00:00:00 again.</summary>
    /// <param name="frames">How many frames on.</param>
    /// <param name="perSecond">Whole frames a second: 24, 25 or 30.</param>
    public TimecodeValue Plus(int frames, int perSecond)
    {
        long all = (((((long)Hours * 60) + Minutes) * 60) + Seconds) * perSecond + Frames + frames;
        long day = 24L * 3600 * perSecond;
        all = ((all % day) + day) % day;
        return new TimecodeValue(
            (int)(all / perSecond / 3600),
            (int)(all / perSecond / 60 % 60),
            (int)(all / perSecond % 60),
            (int)(all % perSecond));
    }

    /// <summary>"01:02:03:04".</summary>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{Hours:00}:{Minutes:00}:{Seconds:00}:{Frames:00}");
    }
}

/// <summary>
/// The rates of a timecode, as MIDI timecode and Art-Net write them (0 to 3), and the whole frames of
/// each second (29.97 drop-frame counts 30 frames to the second, leaving some numbers out).
/// </summary>
internal static class TimecodeRate
{
    /// <summary>The whole frames a second of a rate code: 24, 25, 30 (29.97 drop-frame) and 30.</summary>
    /// <param name="code">The code: 0 film, 1 EBU, 2 drop-frame, 3 SMPTE.</param>
    public static int FramesPerSecond(int code)
    {
        return code switch
        {
            0 => 24,
            1 => 25,
            _ => 30,
        };
    }

    /// <summary>The rate as Settings shows it: "24", "25", "29.97 drop" or "30".</summary>
    /// <param name="code">The code: 0 film, 1 EBU, 2 drop-frame, 3 SMPTE.</param>
    public static string Name(int code)
    {
        return code switch
        {
            0 => "24",
            1 => "25",
            2 => "29.97 drop",
            _ => "30",
        };
    }
}
