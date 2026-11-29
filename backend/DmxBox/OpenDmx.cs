namespace DmxBox;

/// <summary>
/// A DMX USB interface without a processor of its own, of the kind of the Enttec Open DMX USB: a USB
/// serial chip (an FTDI FT232R, or a CH340 or CP2102 in cheaper ones) with an RS-485 driver behind it.
/// The computer makes the DMX itself: a break, a mark after it, then the start code and 512 levels as
/// bytes at 250,000 baud, 8 bits, 2 stop bits, frame after frame; the interface repeats nothing.
/// </summary>
/// <remarks>
/// A simulated interface (sim.cmd opendmx) is reached through a named pipe, as no serial port can be made
/// without a driver, and a pipe carries no break: the desk writes each change of the line as a message
/// of its own. <see cref="PipeBreakOn"/> and <see cref="PipeBreakOff"/> are one byte each;
/// <see cref="PipeData"/> is followed by the length of the bytes, low byte first, and the bytes.
/// </remarks>
public static class OpenDmx
{
    /// <summary>The speed of the DMX line, in bits a second.</summary>
    public const int BaudRate = 250_000;

    /// <summary>The bytes of a frame: the start code and the 512 levels.</summary>
    public const int FrameLength = 513;

    /// <summary>The start code of a frame of levels.</summary>
    public const byte StartCode = 0;

    /// <summary>The pipe's message: the line goes low, a break begins.</summary>
    public const byte PipeBreakOn = (byte)'B';

    /// <summary>The pipe's message: the break ends, the mark after it begins.</summary>
    public const byte PipeBreakOff = (byte)'b';

    /// <summary>The pipe's message: bytes go out on the line.</summary>
    public const byte PipeData = (byte)'D';

    /// <summary>The longest bytes a <see cref="PipeData"/> message carries.</summary>
    public const int MaxPipeData = 4096;

    /// <summary>A frame of levels as it goes out on the line: the start code, then the 512 levels.</summary>
    /// <param name="levels">The levels of a universe, channel 1 first; missing ones are 0, more than 512 are left out.</param>
    public static byte[] Frame(ReadOnlySpan<byte> levels)
    {
        byte[] frame = new byte[FrameLength];
        frame[0] = StartCode;
        levels[..Math.Min(levels.Length, FrameLength - 1)].CopyTo(frame.AsSpan(1));
        return frame;
    }

    /// <summary>The pipe's message for bytes that go out on the line.</summary>
    /// <param name="data">The bytes, at most <see cref="MaxPipeData"/>.</param>
    public static byte[] PipeDataMessage(ReadOnlySpan<byte> data)
    {
        if (data.Length > MaxPipeData)
            throw new ArgumentException($"A message carries at most {MaxPipeData} bytes, not {data.Length}.", nameof(data));

        byte[] message = new byte[3 + data.Length];
        message[0] = PipeData;
        message[1] = (byte)(data.Length & 0xFF);
        message[2] = (byte)(data.Length >> 8);
        data.CopyTo(message.AsSpan(3));
        return message;
    }

    /// <summary>
    /// Takes the first whole message of the pipe from the bytes received, and removes it from them.
    /// A byte that begins no message is dropped, as garbage.
    /// </summary>
    /// <param name="received">The bytes received so far; what is taken is removed.</param>
    /// <param name="kind"><see cref="PipeBreakOn"/>, <see cref="PipeBreakOff"/> or <see cref="PipeData"/>.</param>
    /// <param name="data">The bytes of a <see cref="PipeData"/> message; empty for the others.</param>
    /// <returns>False until a whole message has come.</returns>
    public static bool TryTake(List<byte> received, out byte kind, out byte[] data)
    {
        kind = 0;
        data = [];
        while (received.Count > 0)
        {
            byte first = received[0];
            if (first is PipeBreakOn or PipeBreakOff)
            {
                received.RemoveAt(0);
                kind = first;
                return true;
            }

            if (first != PipeData)
            {
                received.RemoveAt(0);
                continue;
            }

            if (received.Count < 3)
                return false;

            int length = received[1] | (received[2] << 8);
            if (length > MaxPipeData)
            {
                received.RemoveAt(0);
                continue;
            }

            if (received.Count < 3 + length)
                return false;

            data = [.. received.GetRange(3, length)];
            received.RemoveRange(0, 3 + length);
            kind = PipeData;
            return true;
        }

        return false;
    }
}
