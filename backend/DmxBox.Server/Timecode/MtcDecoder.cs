namespace DmxBox.Server.Timecode;

/// <summary>
/// Reads MIDI timecode (MTC): the quarter frames a running timecode sends, four a frame, and the full
/// frame a stopped one sends when it is moved (a SysEx message, F0 7F dev 01 01 hr mn sc fr F7).
/// </summary>
/// <remarks>
/// A quarter frame (F1, then a byte 0ppp nnnn) carries one of eight pieces of the time: the frames, the
/// seconds, the minutes and the hours, each in two halves, the last half with the rate. Eight in turn,
/// piece 0 to 7, take two frames; the time they make is that of piece 0, so with piece 7 the timecode
/// stands two frames further. Pieces out of turn (a timecode that runs backwards, a lost message) are
/// passed over until piece 0 begins again. Not thread-safe: the MIDI thread of one device feeds it.
/// </remarks>
internal sealed class MtcDecoder
{
    private readonly int[] _pieces = new int[8];
    private int _next;   // the piece that comes next in turn; 0 while waiting for a beginning

    /// <summary>
    /// Takes a quarter frame. With the last piece of a whole time: the time the timecode stands at now,
    /// and its rate code (0 to 3); otherwise null.
    /// </summary>
    /// <param name="piece">Which piece, 0 to 7.</param>
    /// <param name="half">Its four bits, 0 to 15.</param>
    public (TimecodeValue Time, int Rate)? Quarter(int piece, int half)
    {
        if (piece is < 0 or > 7 || half is < 0 or > 15)
            return null;
        if (piece == 0)
            _next = 0;
        if (piece != _next)
        {
            _next = 0;
            return null;
        }

        _pieces[piece] = half;
        _next = piece + 1;
        if (piece < 7)
            return null;

        _next = 0;
        int rate = (_pieces[7] >> 1) & 3;
        var time = new TimecodeValue(
            _pieces[6] | ((_pieces[7] & 1) << 4),
            _pieces[4] | ((_pieces[5] & 3) << 4),
            _pieces[2] | ((_pieces[3] & 3) << 4),
            _pieces[0] | ((_pieces[1] & 1) << 4));
        return time.IsValid ? (time.Plus(2, TimecodeRate.FramesPerSecond(rate)), rate) : null;
    }

    /// <summary>
    /// A full frame: the bytes of a SysEx message after F0 (7F dev 01 01 hr mn sc fr F7, the F7 may be
    /// missing). The time and its rate code; null for any other SysEx.
    /// </summary>
    /// <param name="data">The bytes after F0.</param>
    public static (TimecodeValue Time, int Rate)? Full(ReadOnlySpan<byte> data)
    {
        if (data.Length < 8 || data[0] != 0x7F || data[2] != 0x01 || data[3] != 0x01)
            return null;
        int rate = (data[4] >> 5) & 3;
        var time = new TimecodeValue(data[4] & 0x1F, data[5] & 0x3F, data[6] & 0x3F, data[7] & 0x1F);
        return time.IsValid ? (time, rate) : null;
    }
}
