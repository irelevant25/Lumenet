using System.Text.RegularExpressions;

namespace DmxBox.Server.Sounds;

/// <summary>A sound device of ALSA, as the desk lists it.</summary>
/// <param name="Id">
/// ALSA's name of it, to open: "sysdefault:CARD=Headphones" for the first device of a card (with the card's
/// own setup, such as the format a Raspberry Pi's HDMI wants), "plughw:CARD=Device,DEV=1" for another one.
/// </param>
/// <param name="Name">Its name as people know it: "bcm2835 Headphones", "USB Audio Device: USB Audio #1".</param>
/// <param name="Plays">True when it plays: an output.</param>
/// <param name="Hears">True when it hears: an input.</param>
internal sealed record AlsaDevice(string Id, string Name, bool Plays, bool Hears);

/// <summary>
/// The sound devices of ALSA, read from /proc/asound: the cards (their ids and names) and their devices
/// (what each plays or hears). Without the files (not Linux), none.
/// </summary>
internal static partial class AlsaDevices
{
    /// <summary>Where Linux tells of its sound cards.</summary>
    public const string Proc = "/proc/asound";

    /// <summary>The devices there are now, in the order of the cards.</summary>
    /// <param name="root">The folder to read; the tests give one of their own.</param>
    public static AlsaDevice[] List(string root = Proc)
    {
        string? cards = ReadText(Path.Combine(root, "cards"));
        string? pcms = ReadText(Path.Combine(root, "pcm"));
        if (cards is null || pcms is null)
            return [];

        // " 0 [Headphones     ]: bcm2835_headpho - bcm2835 Headphones": the number, the id and the name.
        var cardOf = new Dictionary<int, (string Id, string Name)>();
        foreach (Match card in CardLine().Matches(cards))
            cardOf[int.Parse(card.Groups[1].Value)] = (card.Groups[2].Value.Trim(), card.Groups[3].Value.Trim());

        // "02-00: bcm2835 Headphones : bcm2835 Headphones : playback 8 : capture 1"
        var lines = PcmLine().Matches(pcms)
            .Select(line => (
                Card: int.Parse(line.Groups[1].Value),
                Device: int.Parse(line.Groups[2].Value),
                Name: line.Groups[3].Value.Trim(),
                Says: line.Groups[4].Value))
            .Where(line => cardOf.ContainsKey(line.Card))
            .ToList();

        var devices = new List<AlsaDevice>();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            (string id, string cardName) = cardOf[line.Card];
            bool alone = lines.Count(other => other.Card == line.Card) == 1;
            string name = alone || line.Name.Length == 0 ? cardName : $"{cardName}: {line.Name}";
            string kept = name;
            for (int more = 2; !taken.Add(kept); more++)
                kept = $"{name} ({more})";

            devices.Add(new AlsaDevice(
                line.Device == 0 ? $"sysdefault:CARD={id}" : $"plughw:CARD={id},DEV={line.Device}",
                kept,
                line.Says.Contains("playback", StringComparison.Ordinal),
                line.Says.Contains("capture", StringComparison.Ordinal)));
        }

        return [.. devices];
    }

    private static string? ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"^\s*(\d+)\s+\[([^\]]+)\]\s*:\s*.*? - (.+)$", RegexOptions.Multiline)]
    private static partial Regex CardLine();

    [GeneratedRegex(@"^(\d+)-(\d+):\s*([^:]*?)\s*:\s*[^:]*?\s*:(.*)$", RegexOptions.Multiline)]
    private static partial Regex PcmLine();
}
