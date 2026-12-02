namespace DmxBox.Server.Effects;

/// <summary>
/// What an intensity effect can move besides the brightness (Effects 2): a channel of a light from
/// the fixture library found by its name (zoom, focus, iris, a gobo wheel and its rotation, a prism,
/// the color temperature, frost), or its shutter for the strobe. A light of letters only has a
/// strobe at its letter S and nothing else.
/// </summary>
internal static class EffectAttributes
{
    /// <summary>The brightness: the usual intensity, on the dimmers and colors.</summary>
    public const string Brightness = "";

    public const string Zoom = "zoom";
    public const string Focus = "focus";
    public const string Iris = "iris";
    public const string Gobo = "gobo";
    public const string GoboRotation = "goborotation";
    public const string Prism = "prism";
    public const string Strobe = "strobe";
    public const string Temperature = "temperature";
    public const string Frost = "frost";

    /// <summary>Every attribute but the brightness, in the order the editor offers them.</summary>
    public static readonly string[] All = [Zoom, Focus, Iris, Gobo, GoboRotation, Prism, Strobe, Temperature, Frost];

    /// <summary>
    /// The channel of a kind of light that does the attribute, its place among the kind's channels;
    /// -1 for none. Where two fit, the better one: a prism's rotation before the prism itself.
    /// </summary>
    public static int ChannelOf(FixtureType type, string attribute)
    {
        int found = -1, score = 0;
        for (int index = 0; index < type.Channels.Length; index++)
        {
            int fit = Fit(type.Channels[index], attribute);
            if (fit > score)
            {
                (found, score) = (index, fit);
            }
        }

        return found;
    }

    // How well a channel does an attribute: 0 not at all, higher better.
    private static int Fit(FixtureChannel channel, string attribute)
    {
        if (channel.Code == "F")
            return 0;   // the fine part of another channel

        string name = channel.Name.ToLowerInvariant();
        bool gobo = name.Contains("gobo", StringComparison.Ordinal);
        bool turns = name.Contains("rot", StringComparison.Ordinal) || name.Contains("spin", StringComparison.Ordinal)
            || name.Contains("index", StringComparison.Ordinal);
        bool wheel = name.Contains("wheel", StringComparison.Ordinal);
        return attribute switch
        {
            Zoom => name.Contains("zoom", StringComparison.Ordinal) ? 1 : 0,
            Focus => name.Contains("focus", StringComparison.Ordinal) ? 1 : 0,
            Iris => name.Contains("iris", StringComparison.Ordinal) ? 1 : 0,

            // "Rotating Gobo Wheel" chooses the gobos that turn: a gobo wheel, and a gobo rotation only
            // where the light has no "Gobo Rotation" of its own.
            Gobo => gobo && !turns ? 2 : gobo && wheel ? 1 : 0,
            GoboRotation => gobo && turns ? (wheel ? 1 : 2) : 0,
            Prism => name.Contains("prism", StringComparison.Ordinal) ? (turns ? 2 : 1) : 0,
            Strobe => name.Contains("strobe", StringComparison.Ordinal) ? 2 : channel.Code == "S" || name.Contains("shutter", StringComparison.Ordinal) ? 1 : 0,
            Temperature => name.Contains("temp", StringComparison.Ordinal) || name.Contains("cto", StringComparison.Ordinal)
                || name.Contains("ctb", StringComparison.Ordinal) || name.Contains("ctc", StringComparison.Ordinal) ? 1 : 0,
            Frost => name.Contains("frost", StringComparison.Ordinal) ? 1 : 0,
            _ => 0,
        };
    }
}
