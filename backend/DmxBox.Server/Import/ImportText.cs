using System.Globalization;
using System.Text;

namespace DmxBox.Server.Import;

/// <summary>
/// The words of the imports (<see cref="ShowImport"/>, <see cref="QlcImport"/>): the notes under the
/// faders made from the names in a file, and the pieces of the sentences of their reports.
/// </summary>
internal static class ImportText
{
    // A note under a fader has two lines of up to 11 characters, with this character between them.
    private const int NoteLineLength = 11;
    private const char NoteLineSeparator = (char)0x2028;

    // How many numbers a sentence of the report names before it says "and 3 more".
    private const int NamedNumbers = 5;

    /// <summary>The note under a fader: the first line, and the second one if it has something.</summary>
    public static string NoteOf(string first, string second)
    {
        first = Fit(first);
        second = Fit(second);
        return Note.Clean(second.Length == 0 ? first : first + NoteLineSeparator + second);
    }

    /// <summary>A name over both lines of a note, broken between two words where it can be.</summary>
    public static string TwoLines(string text)
    {
        string whole = Tidy(text);
        string first = Fit(whole);
        return NoteOf(first, whole[first.Length..]);
    }

    /// <summary>
    /// A text made fit for one line of a note: single spaces, no control characters, and at most 11
    /// characters, cut between two words where there is a space far enough on.
    /// </summary>
    public static string Fit(string text)
    {
        return Fit(text, NoteLineLength);
    }

    /// <summary>A text made fit for a name of at most this many characters, cut as <see cref="Fit(string)"/> cuts.</summary>
    public static string Fit(string text, int length)
    {
        string line = Tidy(text);
        if (line.Length <= length)
            return line;

        int space = line.LastIndexOf(' ', length);
        int cut = space >= length / 2 ? space : length;
        if (char.IsHighSurrogate(line[cut - 1]))
            cut--;   // a character beyond the first 65536 is two in a text: they stay together

        return line[..cut].TrimEnd();
    }

    /// <summary>Single spaces between words, none at the ends; control characters and line breaks are spaces.</summary>
    public static string Tidy(string text)
    {
        var tidy = new StringBuilder(text.Length);
        foreach (char character in text)
        {
            bool space = char.IsWhiteSpace(character) || char.IsControl(character)
                || char.GetUnicodeCategory(character) is UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
            if (!space)
                tidy.Append(character);
            else if (tidy.Length > 0 && tidy[^1] != ' ')
                tidy.Append(' ');
        }

        return tidy.ToString().TrimEnd();
    }

    /// <summary>"1 cue", "3 cues".</summary>
    public static string Counted(int count, string thing)
    {
        return Counted(count, thing, thing + "s");
    }

    /// <summary>"1 memory", "3 memories".</summary>
    public static string Counted(int count, string thing, string things)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{count} {(count == 1 ? thing : things)}");
    }

    /// <summary>"a", "a and b", "a, b and c".</summary>
    public static string Join(IReadOnlyList<string> parts)
    {
        return parts.Count < 2 ? string.Concat(parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];
    }

    /// <summary>"line 12", "lines 12, 40 and 41", "lines 12, 40, 41, 50, 60 and 3 more".</summary>
    public static string Named(IReadOnlyCollection<int> numbers, string thing)
    {
        var shown = numbers.Take(NamedNumbers).Select(number => number.ToString(CultureInfo.InvariantCulture)).ToList();
        if (numbers.Count > shown.Count)
            shown.Add(string.Create(CultureInfo.InvariantCulture, $"{numbers.Count - shown.Count} more"));

        return (numbers.Count == 1 ? thing : thing + "s") + " " + Join(shown);
    }

    /// <summary>"\"Red\"", "\"Red\", \"Blue\" and 3 more": names in quotes, at most five of them.</summary>
    public static string Quoted(IReadOnlyCollection<string> names)
    {
        var shown = names.Take(NamedNumbers).Select(name => $"\"{name}\"").ToList();
        if (names.Count > shown.Count)
            shown.Add(string.Create(CultureInfo.InvariantCulture, $"{names.Count - shown.Count} more"));

        return Join(shown);
    }

    /// <summary>"1 to 14", or "3" for one: a run of numbers.</summary>
    public static string Run(int first, int count)
    {
        return count == 1
            ? first.ToString(CultureInfo.InvariantCulture)
            : string.Create(CultureInfo.InvariantCulture, $"{first} to {first + count - 1}");
    }
}
