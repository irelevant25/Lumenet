using System.Text.Json;
using System.Text.Json.Serialization;

namespace DmxBox.Server.Timecode;

/// <summary>
/// Where the desk takes a timecode from, which cues of the stack can come at (see
/// <see cref="Stack.SoundTime.Timecode"/>): nowhere, MIDI timecode from the MIDI devices the desk uses,
/// or Art-Net timecode. It belongs to the PC, as MIDI and OSC do (timecode.json).
/// </summary>
/// <param name="Source"><see cref="Off"/>, <see cref="Midi"/> or <see cref="ArtNet"/>.</param>
/// <remarks>Public only because <see cref="IDeskClient"/> has to be.</remarks>
public sealed record TimecodeSetup(string Source)
{
    /// <summary>No timecode: cues at a time of a timecode wait for GO.</summary>
    public const string Off = "off";

    /// <summary>MIDI timecode (quarter frames and full frames) from the MIDI devices the desk uses.</summary>
    public const string Midi = "midi";

    /// <summary>Art-Net timecode (ArtTimeCode) on UDP port 6454, from any sender in the network.</summary>
    public const string ArtNet = "artnet";

    /// <summary>A PC that never chose: no timecode.</summary>
    public static readonly TimecodeSetup None = new(Off);

    /// <summary>The setup, if it is one of the three.</summary>
    /// <exception cref="DeskException">Another source.</exception>
    internal TimecodeSetup Checked()
    {
        return Source is Off or Midi or ArtNet
            ? this
            : throw new DeskException($"The timecode comes from \"{Off}\", \"{Midi}\" or \"{ArtNet}\", not from \"{Source}\".");
    }
}

/// <summary>The timecode as the MIDI tab of Settings shows it.</summary>
/// <param name="Source">"off", "midi" or "artnet".</param>
/// <param name="State">"off", "listening", or "failed" (the port cannot be had: <paramref name="Problem"/>).</param>
/// <param name="Problem">Why it cannot listen, for "failed".</param>
/// <param name="Port">The UDP port the desk listens on for Art-Net timecode: 6454, or another for a test desk.</param>
/// <remarks>Public only because <see cref="IDeskClient"/> has to be.</remarks>
public sealed record TimecodeView(string Source, string State, string? Problem, int Port)
{
    /// <summary>No timecode is taken.</summary>
    public const string Off = "off";

    /// <summary>The desk takes the timecode from its source.</summary>
    public const string Listening = "listening";

    /// <summary>The port cannot be had: <see cref="Problem"/> says why.</summary>
    public const string Failed = "failed";

    /// <summary>Off, before anything was read.</summary>
    public static readonly TimecodeView None = new(TimecodeSetup.Off, Off, null, ArtNetSender.DefaultPort);
}

/// <summary>
/// timecode.json: the timecode setup of the PC, beside midi.json and the LAN password. A file that cannot
/// be read is put aside as timecode.json.bad, and the timecode stays off.
/// </summary>
internal sealed class TimecodeSetupFile
{
    /// <summary>The name of the file, beside the LAN password.</summary>
    public const string FileName = "timecode.json";

    private const string Format = "lumenet-timecode";
    private const int Version = 1;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _path;
    private readonly ILogger _log;

    /// <summary>The file at this path.</summary>
    /// <param name="path">Usually timecode.json beside the LAN password.</param>
    /// <param name="log">Where a file that cannot be read is told about.</param>
    public TimecodeSetupFile(string path, ILogger log)
    {
        _path = path;
        _log = log;
    }

    /// <summary>The path of the file.</summary>
    public string Path => _path;

    /// <summary>The setup in the file; off when there is no file or it cannot be read.</summary>
    public TimecodeSetup Read()
    {
        if (!File.Exists(_path))
            return TimecodeSetup.None;

        try
        {
            FileShape? shape = JsonSerializer.Deserialize<FileShape>(File.ReadAllText(_path), Options);
            if (shape is null || shape.Format != Format)
                throw new DeskException("It is no timecode setup of Lumenet.");

            return new TimecodeSetup(shape.Source ?? TimecodeSetup.Off).Checked();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or DeskException)
        {
            _log.LogWarning("The timecode setup {File} cannot be read ({Reason}): the timecode stays off, and the file is kept as {Bad}.", _path, e.Message, _path + ".bad");
            try
            {
                File.Move(_path, _path + ".bad", overwrite: true);
            }
            catch (Exception moving) when (moving is IOException or UnauthorizedAccessException)
            {
                // It stays where it is; the next start tells of it again.
            }

            return TimecodeSetup.None;
        }
    }

    /// <summary>Writes the setup, written beside the file first and then put in its place.</summary>
    /// <param name="setup">The setup, checked.</param>
    public void Write(TimecodeSetup setup)
    {
        string? folder = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        string written = _path + ".new";
        File.WriteAllText(written, JsonSerializer.Serialize(new FileShape { Format = Format, Version = Version, Source = setup.Source }, Options));
        File.Move(written, _path, overwrite: true);
    }

    // The file as JSON.
    private sealed class FileShape
    {
        [JsonPropertyOrder(-2)]
        public string? Format { get; set; }

        [JsonPropertyOrder(-1)]
        public int Version { get; set; }

        public string? Source { get; set; }
    }
}
