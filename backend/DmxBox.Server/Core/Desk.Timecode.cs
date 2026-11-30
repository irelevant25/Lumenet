namespace DmxBox.Server.Core;

// The timecode from outside (MIDI timecode or Art-Net timecode, see TimecodeInput): cues of the stack can
// come at a time of it as at a moment of a sound (SoundTime.Timecode). The stack follows it as it follows a
// sound (FollowSoundTimes): on to the cue whose time has come, back to the cue of the time it jumped to.
internal partial class Desk
{
    // How long a time counts after it came: a timecode that sends nothing for longer has stopped.
    private const double TimecodeLasts = 1.0;

    private TimecodeValue? _timecode;
    private int _timecodeRate;
    private double _timecodeAt = double.NegativeInfinity;

    /// <summary>
    /// A time of the timecode came in (on the thread of its source). While times keep coming, the stack
    /// follows them; a second without one and the timecode counts as stopped.
    /// </summary>
    /// <param name="time">The time.</param>
    /// <param name="rate">Its rate code: 0 film (24), 1 EBU (25), 2 drop-frame (29.97), 3 SMPTE (30).</param>
    public void SetTimecode(TimecodeValue time, int rate)
    {
        lock (_lock)
        {
            _timecode = time;
            _timecodeRate = rate;
            _timecodeAt = Now;
        }
    }

    /// <summary>The timecode while it runs, as "01:02:03:04"; null while none comes.</summary>
    public string? TimecodeText
    {
        get
        {
            lock (_lock)
            {
                return RunningTimecode?.ToString();
            }
        }
    }

    // Call with the lock held. The time of the timecode while one came within the last second.
    private TimecodeValue? RunningTimecode => _timecode is { } time && Now - _timecodeAt <= TimecodeLasts ? time : null;

    // Call with the lock held. The timecode as the UIs show it: its time and its rate, "01:02:03:04 (25)".
    private string? TimecodeForUi()
    {
        return RunningTimecode is { } time ? $"{time} ({TimecodeRate.Name(_timecodeRate)})" : null;
    }
}
