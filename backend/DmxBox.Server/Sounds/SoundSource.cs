namespace DmxBox.Server.Sounds;

/// <summary>
/// What a Sound to light hears, as the console names it: a sound input of the PC by its name (empty for
/// the PC's default recording device), or a sound output, what the PC plays on it, as "output:" and its
/// name ("output:" alone for the PC's default output). An input and an output of the same name are two.
/// </summary>
/// <param name="Output">True for an output: what the PC plays on it.</param>
/// <param name="Name">Its name, as the PC gives it: "Speakers (Realtek(R) Audio)"; empty for the PC's default.</param>
internal readonly record struct SoundSource(bool Output, string Name)
{
    /// <summary>What the name of an output starts with where the console names it: "output:Speakers (Realtek(R) Audio)".</summary>
    public const string OutputMark = "output:";

    /// <summary>True for the PC's default recording device or its default output.</summary>
    public bool IsDefault => Name.Length == 0;

    /// <summary>As the console names it.</summary>
    public string Key => Output ? OutputMark + Name : Name;

    /// <summary>What the console names.</summary>
    /// <param name="key">As the console names it.</param>
    public static SoundSource Of(string key)
    {
        return key.StartsWith(OutputMark, StringComparison.Ordinal)
            ? new SoundSource(true, key[OutputMark.Length..])
            : new SoundSource(false, key);
    }
}
