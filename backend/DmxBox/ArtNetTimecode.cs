namespace DmxBox;

/// <summary>
/// ArtTimeCode (OpTimeCode, Art-Net 4): the time of a timecode that a console, a media server or a
/// show controller sends, usually to everyone (broadcast), once a frame while it runs.
/// </summary>
/// <remarks>
/// After the header: two fillers (the second one is the stream of the time in Art-Net 4), then the
/// frames, the seconds, the minutes and the hours, and the type: 0 film (24), 1 EBU (25), 2 drop-frame
/// (29.97), 3 SMPTE (30). 19 bytes in all.
/// </remarks>
public static class ArtNetTimecode
{
    /// <summary>The length of the packet.</summary>
    public const int Length = 19;

    /// <summary>A time as an ArtTimeCode packet: what a sender puts on the wire (the simulator and the tests).</summary>
    /// <param name="hours">0 to 23.</param>
    /// <param name="minutes">0 to 59.</param>
    /// <param name="seconds">0 to 59.</param>
    /// <param name="frames">0 to 29.</param>
    /// <param name="type">0 film (24), 1 EBU (25), 2 drop-frame (29.97), 3 SMPTE (30).</param>
    public static byte[] Write(int hours, int minutes, int seconds, int frames, int type)
    {
        byte[] packet = new byte[Length];
        ArtNetPacket.WriteHeader(packet, ArtNetPacket.OpTimeCode);
        packet[14] = (byte)frames;
        packet[15] = (byte)seconds;
        packet[16] = (byte)minutes;
        packet[17] = (byte)hours;
        packet[18] = (byte)type;
        return packet;
    }

    /// <summary>Reads an ArtTimeCode packet: its time and type. False for anything else, or a time out of range.</summary>
    /// <param name="datagram">What came in on the Art-Net port.</param>
    /// <param name="hours">0 to 23.</param>
    /// <param name="minutes">0 to 59.</param>
    /// <param name="seconds">0 to 59.</param>
    /// <param name="frames">0 to 29.</param>
    /// <param name="type">0 to 3.</param>
    public static bool TryRead(
        ReadOnlySpan<byte> datagram, out int hours, out int minutes, out int seconds, out int frames, out int type)
    {
        hours = minutes = seconds = frames = type = 0;
        if (datagram.Length < Length || !ArtNetPacket.HasOpCode(datagram, ArtNetPacket.OpTimeCode))
            return false;

        frames = datagram[14];
        seconds = datagram[15];
        minutes = datagram[16];
        hours = datagram[17];
        type = datagram[18];
        return frames <= 29 && seconds <= 59 && minutes <= 59 && hours <= 23 && type <= 3;
    }
}
