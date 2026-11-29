using System.Text.Json;
using System.Text.RegularExpressions;

namespace DmxBox.Server.VirtualConsole;

/// <summary>
/// The console of a project (the Console view): pages of controls that the owner lays out on a grid of
/// <see cref="Columns"/> by <see cref="Rows"/> squares, for playing a show live. A control drives what
/// the desk has already (a memory, a channel, a group of lights, an effect, a sound, a key of the desk),
/// and the page plays it; the plan only says where each control is and what it drives.
/// </summary>
/// <remarks>Public only because <see cref="IDeskClient"/> has to be.</remarks>
/// <param name="Pages">The pages, in the order of their keys.</param>
public sealed partial record ConsolePlan(ConsolePage[] Pages)
{
    /// <summary>The squares of a page across.</summary>
    public const int Columns = 16;

    /// <summary>The squares of a page from top to bottom.</summary>
    public const int Rows = 10;

    /// <summary>The most pages a console can have.</summary>
    public const int MaxPages = 32;

    /// <summary>The most groups of buttons a console can have.</summary>
    public const int MaxGroups = 64;

    /// <summary>The console of a project that has none: no pages.</summary>
    public static ConsolePlan Empty { get; } = new([]);

    /// <summary>
    /// The names of the groups of buttons, in the order the console lists them: those made in its
    /// Groups window (a group can be made before any button is in it), and every group a control
    /// names. A control names its group by its name (<see cref="ConsoleControl.Group"/>).
    /// </summary>
    public string[] Groups { get; init; } = [];

    private static readonly JsonSerializerOptions Compared = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>
    /// The plan as the desk keeps it: names and labels without spaces at their ends, every control on
    /// its page and none over another, every number known. Lights and groups need not be on the stage
    /// plan: a control of one that is gone does nothing.
    /// </summary>
    /// <returns>A plan the desk can keep.</returns>
    /// <exception cref="DeskException">Something in the plan cannot be used. The message says what.</exception>
    public ConsolePlan Checked()
    {
        ConsolePage?[] pages = Pages ?? throw new DeskException("The console has no list of pages.");
        if (pages.Length > MaxPages)
            throw new DeskException($"The console has {pages.Length} pages; there can be {MaxPages}.");

        var ids = new HashSet<int>();
        var kept = new ConsolePage[pages.Length];
        for (int index = 0; index < pages.Length; index++)
        {
            ConsolePage page = pages[index] ?? throw new DeskException($"Page {index + 1} of the console is missing.");
            kept[index] = page.Checked(index + 1, ids);
        }

        // The groups: the names of the list, then those the controls name that the list lacks, each once.
        var groups = new List<string>();
        foreach (string? name in Groups ?? [])
        {
            string group = (name ?? "").Trim();
            if (group.Length > ConsoleControl.MaxLabelLength)
                throw new DeskException($"A group of the console has a name of {group.Length} characters; it can have {ConsoleControl.MaxLabelLength}.");
            if (group.Length > 0 && !groups.Contains(group, StringComparer.Ordinal))
                groups.Add(group);
        }

        foreach (string group in kept.SelectMany(page => page.Controls).Select(control => control.Group))
        {
            if (group.Length > 0 && !groups.Contains(group, StringComparer.Ordinal))
                groups.Add(group);
        }

        if (groups.Count > MaxGroups)
            throw new DeskException($"The console has {groups.Count} groups; it can have {MaxGroups}.");

        return new ConsolePlan(kept) { Groups = [.. groups] };
    }

    /// <summary>True when both plans hold the same pages and controls.</summary>
    /// <param name="other">The plan to compare with.</param>
    public bool SameAs(ConsolePlan other)
    {
        return JsonSerializer.Serialize(this, Compared) == JsonSerializer.Serialize(other, Compared);
    }

    /// <summary>The control with this number, and the page it is on (from 1); null when no page has it.</summary>
    /// <param name="id">The number of the control.</param>
    public (ConsoleControl Control, int Page)? Find(int id)
    {
        for (int page = 0; page < Pages.Length; page++)
        {
            if (Pages[page].Controls.FirstOrDefault(control => control.Id == id) is { } found)
                return (found, page + 1);
        }

        return null;
    }

    /// <summary>Every control of every page.</summary>
    internal IEnumerable<ConsoleControl> Controls => Pages.SelectMany(page => page.Controls);

    /// <summary>The Sound to light controls, in the order of the console: page by page, each from the top left.</summary>
    internal IEnumerable<ConsoleControl> SoundToLights => Pages.SelectMany(page => page.Controls
        .Where(control => control.Kind == ConsoleControl.MusicKind)
        .OrderBy(control => control.Y)
        .ThenBy(control => control.X));

    /// <summary>
    /// The Sound to light whose beats a button of the beat follows: the one it names, else the first of the
    /// console; null when the console has none.
    /// </summary>
    /// <param name="button">The button of the beat.</param>
    internal ConsoleControl? SoundToLightOf(ConsoleControl button)
    {
        return Find(button.Music) is ({ Kind: ConsoleControl.MusicKind } named, _) ? named : SoundToLights.FirstOrDefault();
    }

    /// <summary>
    /// True when the plan has what came with version 13 of the project files: a Sound to light, a button of
    /// the beat, or a clock whose click or hold is switched off.
    /// </summary>
    internal bool HasVersion13Parts => Controls.Any(control =>
        control.Kind == ConsoleControl.MusicKind
        || control is { Kind: ConsoleControl.ButtonKind, Mode: ConsoleControl.Beat }
        || (control is { Kind: ConsoleControl.ClockKind, Show: not ConsoleControl.Time } && !(control.Click && control.Hold)));

    // The name of a key of the desk, as the page names them ("stack.play", "master.blackout").
    [GeneratedRegex(@"^[a-z][a-z0-9-]*(\.[a-z0-9-]+)*$", RegexOptions.CultureInvariant)]
    internal static partial Regex KeyName();

    // A color as the page keeps them: "#3ddc84".
    [GeneratedRegex(@"^#[0-9a-f]{6}$", RegexOptions.CultureInvariant)]
    internal static partial Regex ColorText();
}

/// <summary>A page of the console: its name on its key, and its controls.</summary>
/// <param name="Name">The name on its key, like "Opener"; empty for none (the page then shows its number).</param>
/// <param name="Controls">The controls, in no particular order.</param>
public sealed record ConsolePage(string Name, ConsoleControl[] Controls)
{
    /// <summary>The longest name a page can have.</summary>
    public const int MaxNameLength = 24;

    internal ConsolePage Checked(int number, HashSet<int> ids)
    {
        string where = $"Page {number} of the console";
        string name = (Name ?? "").Trim();
        if (name.Length > MaxNameLength)
            throw new DeskException($"{where} has a name of {name.Length} characters; it can have {MaxNameLength}.");

        ConsoleControl?[] controls = Controls ?? throw new DeskException($"{where} has no list of controls.");
        if (controls.Length > ConsolePlan.Columns * ConsolePlan.Rows)
            throw new DeskException($"{where} has {controls.Length} controls; it has room for {ConsolePlan.Columns * ConsolePlan.Rows}.");

        var kept = new ConsoleControl[controls.Length];
        for (int index = 0; index < controls.Length; index++)
        {
            ConsoleControl control = controls[index] ?? throw new DeskException($"Control {index + 1} of {where.ToLowerInvariant()} is missing.");
            if (control.Id < 1)
                throw new DeskException($"Control {index + 1} of {where.ToLowerInvariant()} needs a number of 1 or more.");
            if (!ids.Add(control.Id))
                throw new DeskException($"Two controls of the console have the same number, {control.Id}.");

            kept[index] = control.Checked($"{control.What()} {DescribedBy(control)} on {where.ToLowerInvariant()}");
        }

        for (int first = 0; first < kept.Length; first++)
        {
            for (int second = first + 1; second < kept.Length; second++)
            {
                if (kept[first].Overlaps(kept[second]))
                {
                    throw new DeskException(
                        $"{Capital(kept[first].What())} {DescribedBy(kept[first])} and {kept[second].What()} {DescribedBy(kept[second])} " +
                        $"on {where.ToLowerInvariant()} lie over each other.");
                }
            }
        }

        return new ConsolePage(name, kept);
    }

    // "\"Chorus red\"" for a control with a label, "at 3, 2" for one without.
    private static string DescribedBy(ConsoleControl control)
    {
        string label = (control.Label ?? "").Trim();
        return label.Length > 0 ? $"\"{label}\"" : $"at {control.X}, {control.Y}";
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}

/// <summary>
/// A control of a page of the console: its kind, where it lies (its top left square, counted from 1,
/// and how many squares it takes across and down), and what it drives.
/// </summary>
/// <param name="Id">Its number, 1 or more, unique in the console: a MIDI controller names its key by it ("console.12").</param>
/// <param name="Kind">
/// <see cref="ButtonKind"/>, <see cref="MatrixKind"/> (buttons in rows, each row a group of lights, each
/// column a color), <see cref="SliderKind"/> (one fader or several side by side), <see cref="KnobKind"/>,
/// <see cref="PadKind"/> (pan and tilt of moving heads), <see cref="ClockKind"/>, <see cref="LabelKind"/> or
/// <see cref="MusicKind"/> (Sound to light).
/// </param>
/// <param name="X">Its leftmost square, 1 to <see cref="ConsolePlan.Columns"/>.</param>
/// <param name="Y">Its top square, 1 to <see cref="ConsolePlan.Rows"/>.</param>
/// <param name="Width">How many squares it takes across.</param>
/// <param name="Height">How many squares it takes down.</param>
public sealed record ConsoleControl(int Id, string Kind, int X, int Y, int Width, int Height)
{
    /// <summary>A button: it switches what it drives on and off, or holds it on, or presses a key of the desk.</summary>
    public const string ButtonKind = "button";

    /// <summary>A block of buttons: each row a group of lights (or one light), each column a color for it.</summary>
    public const string MatrixKind = "matrix";

    /// <summary>A fader, or several side by side, each with what it moves.</summary>
    public const string SliderKind = "slider";

    /// <summary>A knob: a fader in less room.</summary>
    public const string KnobKind = "knob";

    /// <summary>A pad that points moving heads: pan across, tilt up and down.</summary>
    public const string PadKind = "pad";

    /// <summary>A clock: the time of day, the time since a key was pressed, or a countdown.</summary>
    public const string ClockKind = "clock";

    /// <summary>A word over a part of the page.</summary>
    public const string LabelKind = "label";

    /// <summary>
    /// Sound to light: a sound input of the PC, or an output whose sound the PC plays (<see cref="Input"/>),
    /// which the desk hears while the console has it, and bars of what it hears (the lows, the middles, the
    /// highs), its beat and its tempo. Its
    /// tempo sets the rate's (<see cref="Tempo"/>), its beats flash the buttons of the beat that follow it;
    /// pressed, it switches its input off and on. It drives nothing of its own.
    /// </summary>
    public const string MusicKind = "music";

    /// <summary>A button that switches on with one press and off with the next.</summary>
    public const string Toggle = "toggle";

    /// <summary>A button that is on while it is held.</summary>
    public const string Flash = "flash";

    /// <summary>A button that is on while it is held, every other light dark, as SOLO UP does.</summary>
    public const string Solo = "solo";

    /// <summary>
    /// A button of the beat: pressed, it lights, and while it is lit it flashes what it drives on the beats
    /// of a Sound to light (<see cref="Music"/>, <see cref="Every"/>); pressed again, it goes out.
    /// </summary>
    public const string Beat = "beat";

    /// <summary>The beats a button of the beat can flash on: every one, every 2nd, every 4th.</summary>
    public static readonly int[] BeatsEvery = [1, 2, 4];

    /// <summary>The bars a Sound to light can show: the lows, the middles and the highs; or 8, 16 or 32 from low to high.</summary>
    public static readonly int[] BarCounts = [3, 8, 16, 32];

    /// <summary>The longest name of a sound input or output that a Sound to light keeps.</summary>
    public const int MaxInputLength = 128;

    /// <summary>A clock that shows the time of day.</summary>
    public const string Time = "time";

    /// <summary>A clock that counts the time since a key of its group was pressed, or since it was clicked.</summary>
    public const string Since = "since";

    /// <summary>A clock that counts down <see cref="Seconds"/> from when a key of its group was pressed, or it was clicked.</summary>
    public const string Countdown = "countdown";

    /// <summary>Small lettering of a clock or a label; <see cref="Medium"/> and <see cref="Large"/> are bigger.</summary>
    public const string Small = "small";

    /// <summary>Lettering of the middle size.</summary>
    public const string Medium = "medium";

    /// <summary>Lettering as big as the control allows.</summary>
    public const string Large = "large";

    /// <summary>The longest label a control can have, and the longest name of a group.</summary>
    public const int MaxLabelLength = 24;

    /// <summary>The most faders one slider can have side by side, and the most rows of a matrix.</summary>
    public const int MaxFaders = ConsolePlan.Columns;

    /// <summary>The most colors a matrix can have: one square is its row's name.</summary>
    public const int MaxColors = ConsolePlan.Columns - 1;

    /// <summary>How long a new countdown runs: 45 minutes, a set.</summary>
    public const int DefaultSeconds = 45 * 60;

    /// <summary>The longest a countdown can run: a day.</summary>
    public const int MaxSeconds = 24 * 60 * 60;

    /// <summary>Hours, minutes and seconds: what a clock shows at first.</summary>
    public const string AllUnits = "hms";

    /// <summary>The kinds of controls, in the order the page offers them.</summary>
    public static readonly string[] Kinds = [ButtonKind, MatrixKind, SliderKind, KnobKind, PadKind, ClockKind, LabelKind, MusicKind];

    /// <summary>The label on it; empty for none (a button then shows what it drives).</summary>
    public string Label { get; init; } = "";

    /// <summary>Its color, as "#3ddc84"; empty for the color of what it drives, as the desk's keys have it.</summary>
    public string Color { get; init; } = "";

    /// <summary>
    /// For a button: <see cref="Toggle"/>, <see cref="Flash"/>, <see cref="Solo"/> or <see cref="Beat"/>. A
    /// button of a key of the desk presses it (of the beat: on the beats).
    /// </summary>
    public string Mode { get; init; } = Toggle;

    /// <summary>For a button of the beat: it flashes on every beat (1), every 2nd (2) or every 4th (4).</summary>
    public int Every { get; init; } = 1;

    /// <summary>
    /// For a button of the beat: the number of the Sound to light whose beats it follows; 0, or one that is
    /// not there, for the first of the console.
    /// </summary>
    public int Music { get; init; }

    /// <summary>
    /// For a Sound to light: the sound input of the PC it hears, by the name the PC gives it
    /// ("Microphone (Realtek(R) Audio)"); empty for the PC's default recording device. An output, what the
    /// PC plays on it, as "output:" and its name ("output:Speakers (Realtek(R) Audio)"); "output:" alone for
    /// the PC's default output.
    /// </summary>
    public string Input { get; init; } = "";

    /// <summary>For a Sound to light: its tempo sets the rate's while RATE is lit. True at first.</summary>
    public bool Tempo { get; init; } = true;

    /// <summary>
    /// For a Sound to light: how many bars it shows (<see cref="BarCounts"/>): 3, the lows, the middles and
    /// the highs (at first); or 8, 16 or 32, the sound from low to high.
    /// </summary>
    public int Bars { get; init; } = 3;

    /// <summary>
    /// For a button: the name of its group, empty for none. Of the buttons with the same group name only
    /// one is on: one switched on switches the others off, like the station keys of a radio. For a clock
    /// that counts since or down: a key of this group starts it again.
    /// </summary>
    public string Group { get; init; } = "";

    /// <summary>
    /// What it drives: a button and a knob one thing, a slider one thing for each of its faders, a matrix
    /// one group of lights (or light) for each of its rows, a pad the moving heads it points. A clock and
    /// a label drive nothing.
    /// </summary>
    public ConsoleTarget[] Targets { get; init; } = [];

    /// <summary>For a matrix: the colors of its columns, left to right.</summary>
    public ConsoleSwatch[] Colors { get; init; } = [];

    /// <summary>For a clock: <see cref="Time"/>, <see cref="Since"/> or <see cref="Countdown"/>.</summary>
    public string Show { get; init; } = Time;

    /// <summary>For a countdown: how long it runs, 1 second to a day.</summary>
    public int Seconds { get; init; } = DefaultSeconds;

    /// <summary>
    /// For a clock that counts: a click (a tap, Enter or Space, its key) starts it, pauses it and lets it
    /// go on. True at first.
    /// </summary>
    public bool Click { get; init; } = true;

    /// <summary>For a clock that counts: held down for a second, it goes back to its start and stays there. True at first.</summary>
    public bool Hold { get; init; } = true;

    /// <summary>For a clock and a label: the size of its lettering, <see cref="Small"/>, <see cref="Medium"/> or <see cref="Large"/>.</summary>
    public string Size { get; init; } = Medium;

    /// <summary>
    /// For a clock: what it shows of the time, "h" hours, "m" minutes and "s" seconds, in that order, at
    /// least one of them: <see cref="AllUnits"/> at first, "hm" for the time of day without its seconds.
    /// </summary>
    public string Units { get; init; } = AllUnits;

    // "a button", "a slider" ... for the messages.
    internal string What() => (Kind ?? "") switch
    {
        ButtonKind => "the button",
        MatrixKind => "the matrix",
        SliderKind => "the slider",
        KnobKind => "the knob",
        PadKind => "the pad",
        ClockKind => "the clock",
        LabelKind => "the label",
        MusicKind => "the sound to light",
        _ => "the control",
    };

    // True when the two lie over each other on a page, in one square at least.
    internal bool Overlaps(ConsoleControl other)
    {
        return X < other.X + other.Width && other.X < X + Width && Y < other.Y + other.Height && other.Y < Y + Height;
    }

    internal ConsoleControl Checked(string where)
    {
        string kind = (Kind ?? "").Trim().ToLowerInvariant();
        if (!Kinds.Contains(kind))
            throw new DeskException($"The console has a control of a kind it does not know, \"{Kind}\".");

        string Of(string text) => $"{text} of {where}";
        if (Width < 1 || Height < 1 || X < 1 || Y < 1 || X + Width - 1 > ConsolePlan.Columns || Y + Height - 1 > ConsolePlan.Rows)
        {
            throw new DeskException(
                $"{Capital(where)} does not lie on its page: a page is {ConsolePlan.Columns} squares across and {ConsolePlan.Rows} down.");
        }

        string label = (Label ?? "").Trim();
        if (label.Length > MaxLabelLength)
            throw new DeskException($"The label of {where} has {label.Length} characters; it can have {MaxLabelLength}.");

        string color = (Color ?? "").Trim().ToLowerInvariant();
        if (color.Length > 0 && !ConsolePlan.ColorText().IsMatch(color))
            throw new DeskException($"The color of {where} is no color like #3ddc84: \"{Color}\".");

        string group = (Group ?? "").Trim();
        if (group.Length > MaxLabelLength)
            throw new DeskException($"The group name of {where} has {group.Length} characters; it can have {MaxLabelLength}.");

        string mode = (Mode ?? Toggle).Trim().ToLowerInvariant();
        if (mode is not (Toggle or Flash or Solo or Beat))
            throw new DeskException($"A button switches on and off, flashes, solos or flashes on the beat; {where} is to \"{Mode}\".");

        if (!BeatsEvery.Contains(Every))
            throw new DeskException($"A button of the beat flashes on every beat, every 2nd or every 4th (1, 2 or 4); {where} is to flash every {Every}.");
        if (Music < 0)
            throw new DeskException($"The Sound to light that {where} follows has a number of 0 or more, not {Music}.");

        string input = (Input ?? "").Trim();
        if (SoundSource.Of(input).Name is { Length: > MaxInputLength } named)
            throw new DeskException($"What {where} hears has a name of {named.Length} characters; it can have {MaxInputLength}.");
        if (!BarCounts.Contains(Bars))
            throw new DeskException($"A Sound to light shows 3, 8, 16 or 32 bars; {where} is to show {Bars}.");

        string show = (Show ?? Time).Trim().ToLowerInvariant();
        if (show is not (Time or Since or Countdown))
            throw new DeskException($"A clock shows the time, the time since a key, or a countdown; {where} is to show \"{Show}\".");

        string size = (Size ?? Medium).Trim().ToLowerInvariant();
        if (size is not (Small or Medium or Large))
            throw new DeskException($"The lettering of {where} can be small, medium or large, not \"{Size}\".");

        if (Seconds < 1 || Seconds > MaxSeconds)
            throw new DeskException($"A countdown runs 1 second to a day; {where} is to run {Seconds} seconds.");

        // hours, minutes and seconds in their order, each once
        string given = (Units ?? AllUnits).Trim().ToLowerInvariant();
        string units = string.Concat(AllUnits.Where(given.Contains));
        if (units.Length == 0 || given.Any(letter => !AllUnits.Contains(letter)))
            throw new DeskException($"A clock shows hours (h), minutes (m) or seconds (s), at least one of them; {where} is to show \"{Units}\".");

        ConsoleTarget?[] targets = Targets ?? [];
        ConsoleSwatch?[] colors = Colors ?? [];
        ConsoleTarget[] keptTargets = [.. targets.Select((target, index) =>
            (target ?? throw new DeskException($"{Capital(where)} has an empty entry {index + 1} in what it drives.")).Checked(where))];
        ConsoleSwatch[] keptColors = [.. colors.Select((swatch, index) =>
            (swatch ?? throw new DeskException($"{Capital(Of($"Color {index + 1}"))} is missing.")).Checked(Of($"color {index + 1}")))];

        RequireTargets(kind, where, keptTargets, keptColors);
        if (kind == ButtonKind && mode == Beat && keptTargets[0].Kind == ConsoleTarget.PageKind)
            throw new DeskException($"{Capital(where)} flashes on the beat, so it cannot show a page.");

        return this with
        {
            Kind = kind,
            Label = label,
            Color = color,
            Group = group,
            Mode = mode,
            Input = input,
            Show = show,
            Size = size,
            Units = units,
            Targets = keptTargets,
            Colors = keptColors,
        };
    }

    // What each kind can drive, and how many of it.
    private void RequireTargets(string kind, string where, ConsoleTarget[] targets, ConsoleSwatch[] colors)
    {
        switch (kind)
        {
            case ButtonKind:
                RequireCount(where, targets.Length, 1, 1);
                if (!ConsoleTarget.ButtonKinds.Contains(targets[0].Kind))
                    throw new DeskException($"{Capital(where)} cannot drive {ConsoleTarget.Said(targets[0].Kind)}.");
                break;
            case KnobKind:
                RequireCount(where, targets.Length, 1, 1);
                RequireFaders(where, targets);
                break;
            case SliderKind:
                RequireCount(where, targets.Length, 1, MaxFaders);
                RequireFaders(where, targets);
                break;
            case PadKind:
                RequireCount(where, targets.Length, 1, 1);
                RequireLights(where, targets);
                break;
            case MatrixKind:
                RequireCount(where, targets.Length, 1, MaxFaders);
                RequireLights(where, targets);
                if (colors.Length < 1 || colors.Length > MaxColors)
                    throw new DeskException($"{Capital(where)} has {colors.Length} colors; a matrix has 1 to {MaxColors}.");
                if (Width != colors.Length + 1 || Height != targets.Length)
                {
                    throw new DeskException(
                        $"{Capital(where)} is {Width} by {Height} squares; with {targets.Length} rows and {colors.Length} colors it is " +
                        $"{colors.Length + 1} by {targets.Length} (a square for each row's name).");
                }

                break;
            default:
                if (targets.Length > 0)
                    throw new DeskException($"{Capital(where)} drives nothing, so it cannot drive {ConsoleTarget.Said(targets[0].Kind)}.");
                break;
        }

        if (kind != MatrixKind && colors.Length > 0)
            throw new DeskException($"Only a matrix has colors of its own, and {where} is none.");
    }

    private static void RequireCount(string where, int count, int least, int most)
    {
        if (count < least || count > most)
        {
            string wanted = least == most ? $"{least} thing" : $"{least} to {most} things";
            throw new DeskException($"{Capital(where)} drives {count} things; it drives {wanted}.");
        }
    }

    private static void RequireFaders(string where, ConsoleTarget[] targets)
    {
        foreach (ConsoleTarget target in targets.Where(target => !ConsoleTarget.FaderKinds.Contains(target.Kind)))
            throw new DeskException($"{Capital(where)} cannot move {ConsoleTarget.Said(target.Kind)}: a slider or a knob moves faders.");
    }

    private static void RequireLights(string where, ConsoleTarget[] targets)
    {
        foreach (ConsoleTarget target in targets.Where(target => target.Kind is not (ConsoleTarget.GroupKind or ConsoleTarget.FixtureKind)))
            throw new DeskException($"{Capital(where)} plays lights or groups of lights, not {ConsoleTarget.Said(target.Kind)}.");
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}

/// <summary>
/// What a control drives, by its kind and number: a memory, a channel, a light or a group of lights of
/// the stage plan (by their numbers there), an effect, a sound, a key of the desk (by its name), a page of
/// the console, or one of the desk's faders that have no number (the master, the rate, the volume).
/// </summary>
/// <param name="Kind">One of the kinds below.</param>
/// <param name="Number">The memory, channel, light, group, effect, sound or page; 0 where there is none.</param>
public sealed record ConsoleTarget(string Kind, int Number)
{
    /// <summary>A channel, 1 to the channels of the most universes.</summary>
    public const string ChannelKind = "channel";

    /// <summary>A memory, 1-128: its fader, whether it holds a look or a sequence.</summary>
    public const string MemoryKind = "memory";

    /// <summary>A light of the stage plan, by its number there: its intensity (a pad: its pan and tilt).</summary>
    public const string FixtureKind = "fixture";

    /// <summary>A group of lights of the stage plan, by its number there.</summary>
    public const string GroupKind = "group";

    /// <summary>An effect, 1-64: on and off, or its fader.</summary>
    public const string EffectKind = "effect";

    /// <summary>A sound, 1-64: playing or not, or its fader.</summary>
    public const string SoundKind = "sound";

    /// <summary>A key of the desk, by its name (<see cref="Key"/>): GO, Black out, Tempo ...</summary>
    public const string KeyKind = "key";

    /// <summary>A page of the console, 1 to <see cref="ConsolePlan.MaxPages"/>: a button that shows it.</summary>
    public const string PageKind = "page";

    /// <summary>The master fader.</summary>
    public const string MasterKind = "master";

    /// <summary>The tempo of the rate, 30 to 300 BPM.</summary>
    public const string RateKind = "rate";

    /// <summary>The speed of the sequence in a memory, 1-128.</summary>
    public const string SequenceKind = "sequence";

    /// <summary>The live speed of an effect.</summary>
    public const string EffectSpeedKind = "effect-speed";

    /// <summary>The live size of an effect.</summary>
    public const string EffectSizeKind = "effect-size";

    /// <summary>The live spread of an effect.</summary>
    public const string EffectSpreadKind = "effect-spread";

    /// <summary>The master volume of the sound.</summary>
    public const string SoundVolumeKind = "sound-volume";

    /// <summary>What a button can drive.</summary>
    public static readonly string[] ButtonKinds = [MemoryKind, ChannelKind, GroupKind, FixtureKind, EffectKind, SoundKind, KeyKind, PageKind];

    /// <summary>What a slider and a knob can move.</summary>
    public static readonly string[] FaderKinds =
        [ChannelKind, MemoryKind, GroupKind, FixtureKind, EffectKind, SoundKind, MasterKind, RateKind, SequenceKind,
         EffectSpeedKind, EffectSizeKind, EffectSpreadKind, SoundVolumeKind];

    /// <summary>Every kind of target.</summary>
    public static readonly string[] AllKinds = [.. ButtonKinds.Union(FaderKinds)];

    /// <summary>For a key of the desk: its name, as the page names its keys ("stack.play", "master.blackout").</summary>
    public string Key { get; init; } = "";

    /// <summary>For a button of a channel: the level it puts the channel at, 1-255.</summary>
    public int Value { get; init; } = Desk.MaxLevel;

    // "a memory", "the master" ... for the messages.
    internal static string Said(string kind) => kind switch
    {
        ChannelKind => "a channel",
        MemoryKind => "a memory",
        FixtureKind => "a light",
        GroupKind => "a group of lights",
        EffectKind => "an effect",
        SoundKind => "a sound",
        KeyKind => "a key of the desk",
        PageKind => "a page of the console",
        MasterKind => "the master",
        RateKind => "the rate",
        SequenceKind => "the speed of a sequence",
        EffectSpeedKind => "the speed of an effect",
        EffectSizeKind => "the size of an effect",
        EffectSpreadKind => "the spread of an effect",
        SoundVolumeKind => "the volume of the sound",
        _ => $"\"{kind}\"",
    };

    /// <param name="where">The control that drives it, for the message: "the button \"Intro\" on page 1 of the console".</param>
    internal ConsoleTarget Checked(string where)
    {
        string kind = (Kind ?? "").Trim().ToLowerInvariant();
        if (!AllKinds.Contains(kind))
            throw new DeskException($"{Capital(where)} is to drive \"{Kind}\", which the console does not know.");

        (int least, int most) = kind switch
        {
            ChannelKind => (1, Desk.MaxChannels),
            MemoryKind or SequenceKind => (1, Desk.MemoryCount),
            EffectKind or EffectSpeedKind or EffectSizeKind or EffectSpreadKind => (1, Effect.MaxEffects),
            SoundKind => (1, Sound.MaxSounds),
            PageKind => (1, ConsolePlan.MaxPages),
            // A light or a group the plan no longer has stands as 0 in a file: it plays nothing.
            FixtureKind or GroupKind => (0, int.MaxValue),
            _ => (0, 0),
        };
        if (Number < least || Number > most)
        {
            throw new DeskException(least == most
                ? $"{Capital(where)} gives {Said(kind)} the number {Number}, and it has none."
                : $"{Capital(where)} drives {Said(kind)} numbered {Number}; they are numbered {least} to {most}.");
        }

        string key = (Key ?? "").Trim();
        if (kind == KeyKind ? !ConsolePlan.KeyName().IsMatch(key) || key.Length > 64 : key.Length > 0)
            throw new DeskException($"{Capital(where)} names a key of the desk that there is none of: \"{Key}\".");

        if (Value < 1 || Value > Desk.MaxLevel)
            throw new DeskException($"{Capital(where)} puts a channel at {Value}; it can put it at 1 to {Desk.MaxLevel}.");

        return this with { Kind = kind, Key = key };
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}

/// <summary>A color of a matrix: the name on its keys, and the color, as "#ff3b30".</summary>
/// <param name="Name">The name on its keys, like "Red"; empty for none.</param>
/// <param name="Color">The color the lights of a row take, as "#ff3b30".</param>
public sealed record ConsoleSwatch(string Name, string Color)
{
    internal ConsoleSwatch Checked(string where)
    {
        string name = (Name ?? "").Trim();
        if (name.Length > ConsoleControl.MaxLabelLength)
            throw new DeskException($"The name of {where} has {name.Length} characters; it can have {ConsoleControl.MaxLabelLength}.");

        string color = (Color ?? "").Trim().ToLowerInvariant();
        if (!ConsolePlan.ColorText().IsMatch(color))
            throw new DeskException($"The {where} is no color like #ff3b30: \"{Color}\".");

        return new ConsoleSwatch(name, color);
    }
}

/// <summary>A clock of the console that was started: how long it has run, and whether it is paused.</summary>
/// <param name="Id">The number of the clock.</param>
/// <param name="Seconds">How long it has run, without its pauses, at the moment this was said.</param>
/// <param name="Paused">True while it is paused: it stands at <paramref name="Seconds"/> until a click lets it go on.</param>
/// <remarks>Public only because <see cref="IDeskClient"/> has to be.</remarks>
public sealed record ConsoleClock(int Id, double Seconds, bool Paused);
