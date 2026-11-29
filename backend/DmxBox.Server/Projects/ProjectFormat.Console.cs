using System.Text.Json.Serialization;

namespace DmxBox.Server.Projects;

// The console in a project file: its pages, their controls and what each drives.
internal static partial class ProjectFormat
{
    // The console as the file has it: lights and groups by their places in the plan's lists (from 1;
    // 0 for one that is gone), as the steps name them. Null for a project without a console.
    private static ProjectFileConsole? FileConsole(ConsolePlan? console, StepPlaces places)
    {
        if (console is null || console.Pages.Length == 0)
            return null;

        return new ProjectFileConsole
        {
            Pages = [.. console.Pages.Select(page => new ProjectFileConsolePage
            {
                Name = page.Name,
                Controls = [.. page.Controls.Select(control => FileControl(control, places))],
            })],
            Groups = console.Groups.Length > 0 ? [.. console.Groups] : null,
        };
    }

    private static ProjectFileControl? FileControl(ConsoleControl control, StepPlaces places)
    {
        var defaults = new ConsoleControl(0, "", 1, 1, 1, 1);
        bool clock = control.Kind == ConsoleControl.ClockKind;
        bool counting = clock && control.Show != ConsoleControl.Time;
        bool beat = control is { Kind: ConsoleControl.ButtonKind, Mode: ConsoleControl.Beat };
        bool music = control.Kind == ConsoleControl.MusicKind;
        bool lettered = clock || control.Kind == ConsoleControl.LabelKind;
        return new ProjectFileControl
        {
            Id = control.Id,
            Kind = control.Kind,
            X = control.X,
            Y = control.Y,
            Width = control.Width,
            Height = control.Height,
            Label = control.Label.Length > 0 ? control.Label : null,
            Color = control.Color.Length > 0 ? control.Color : null,
            Mode = control.Kind == ConsoleControl.ButtonKind && control.Mode != defaults.Mode ? control.Mode : null,
            Group = control.Group.Length > 0 ? control.Group : null,
            Targets = control.Targets.Length > 0 ? [.. control.Targets.Select(target => FileTarget(target, places))] : null,
            Colors = control.Colors.Length > 0
                ? [.. control.Colors.Select(swatch => new ProjectFileSwatch { Name = swatch.Name, Color = swatch.Color })]
                : null,
            Show = clock ? control.Show : null,
            Seconds = clock && control.Show == ConsoleControl.Countdown ? control.Seconds : null,
            Size = lettered ? control.Size : null,
            Units = clock && control.Units != ConsoleControl.AllUnits ? control.Units : null,
            Click = counting && !control.Click ? false : null,
            Hold = counting && !control.Hold ? false : null,
            Every = beat && control.Every != defaults.Every ? control.Every : null,
            Music = beat && control.Music != defaults.Music ? control.Music : null,
            Input = music && control.Input.Length > 0 ? control.Input : null,
            Tempo = music && !control.Tempo ? false : null,
            Bars = music && control.Bars != defaults.Bars ? control.Bars : null,
        };
    }

    private static ProjectFileTarget? FileTarget(ConsoleTarget target, StepPlaces places)
    {
        int number = target.Kind switch
        {
            ConsoleTarget.FixtureKind => places.Lights.GetValueOrDefault(target.Number),
            ConsoleTarget.GroupKind => places.Groups.GetValueOrDefault(target.Number),
            _ => target.Number,
        };
        return new ProjectFileTarget
        {
            Kind = target.Kind,
            Number = number,
            Key = target.Kind == ConsoleTarget.KeyKind ? target.Key : null,
            Value = target.Kind == ConsoleTarget.ChannelKind && target.Value != Desk.MaxLevel ? target.Value : null,
        };
    }

    // The console of a file, with the same rules as one laid out on the UI. Its lights and groups are
    // named by their places in the plan's lists, which are their numbers once the plan is read.
    private static ConsolePlan? ConsoleOf(ProjectFileConsole? console)
    {
        if (console is null)
            return null;

        var defaults = new ConsoleControl(0, "", 1, 1, 1, 1);
        try
        {
            ConsolePage[] pages = [.. (console.Pages ?? []).Select((page, index) => page is null
                ? throw new DeskException($"Page {index + 1} of the console is empty.")
                : new ConsolePage(page.Name ?? "", [.. (page.Controls ?? []).Select((control, number) => control is null
                    ? throw new DeskException($"Control {number + 1} of page {index + 1} of the console is empty.")
                    : new ConsoleControl(
                        control.Id ?? 0,
                        control.Kind ?? "",
                        control.X ?? 0,
                        control.Y ?? 0,
                        control.Width ?? 1,
                        control.Height ?? 1)
                    {
                        Label = control.Label ?? "",
                        Color = control.Color ?? "",
                        Mode = control.Mode ?? defaults.Mode,
                        Group = control.Group ?? "",
                        Targets = [.. (control.Targets ?? []).Select(target => target is null
                            ? throw new DeskException($"Control {number + 1} of page {index + 1} of the console has an empty entry in what it drives.")
                            : new ConsoleTarget(target.Kind ?? "", target.Number ?? 0)
                            {
                                Key = target.Key ?? "",
                                Value = target.Value ?? Desk.MaxLevel,
                            })],
                        Colors = [.. (control.Colors ?? []).Select(swatch => new ConsoleSwatch(swatch?.Name ?? "", swatch?.Color ?? ""))],
                        Show = control.Show ?? defaults.Show,
                        Seconds = control.Seconds ?? defaults.Seconds,
                        Size = control.Size ?? defaults.Size,
                        Units = control.Units ?? defaults.Units,
                        Click = control.Click ?? defaults.Click,
                        Hold = control.Hold ?? defaults.Hold,
                        Every = control.Every ?? defaults.Every,
                        Music = control.Music ?? defaults.Music,
                        Input = control.Input ?? defaults.Input,
                        Tempo = control.Tempo ?? defaults.Tempo,
                        Bars = control.Bars ?? defaults.Bars,
                    })]))];
            return new ConsolePlan(pages) { Groups = [.. (console.Groups ?? []).Select(group => group ?? "")] }.Checked();
        }
        catch (DeskException e)
        {
            throw Bad($"The console in the file cannot be used. {e.Message}");
        }
    }
}

/// <summary>The console as it stands in a project file, see <see cref="ConsolePlan"/>.</summary>
internal sealed class ProjectFileConsole
{
    /// <summary>The pages, in the order of their keys.</summary>
    public List<ProjectFileConsolePage?>? Pages { get; set; }

    /// <summary>The names of the groups of buttons, in their order; none for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string?>? Groups { get; set; }
}

/// <summary>A page of the console, as it stands in a project file.</summary>
internal sealed class ProjectFileConsolePage
{
    /// <summary>The name on its key.</summary>
    public string? Name { get; set; }

    /// <summary>Its controls.</summary>
    public List<ProjectFileControl?>? Controls { get; set; }
}

/// <summary>A control of a page of the console, as it stands in a project file, see <see cref="ConsoleControl"/>.</summary>
internal sealed class ProjectFileControl
{
    /// <summary>Its number, unique in the console.</summary>
    public int? Id { get; set; }

    /// <summary>"button", "matrix", "slider", "knob", "pad", "clock", "label" or "music" (Sound to light).</summary>
    public string? Kind { get; set; }

    /// <summary>Its leftmost square, from 1.</summary>
    public int? X { get; set; }

    /// <summary>Its top square, from 1.</summary>
    public int? Y { get; set; }

    /// <summary>How many squares it takes across.</summary>
    public int? Width { get; set; }

    /// <summary>How many squares it takes down.</summary>
    public int? Height { get; set; }

    /// <summary>The label on it; none for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Label { get; set; }

    /// <summary>Its color, "#3ddc84"; none for the color of what it drives.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Color { get; set; }

    /// <summary>A button: "flash", "solo" or "beat"; none for "toggle".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Mode { get; set; }

    /// <summary>A button: its group; a clock: the group whose keys start it. None for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Group { get; set; }

    /// <summary>What it drives; none for a clock or a label.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProjectFileTarget?>? Targets { get; set; }

    /// <summary>A matrix: the colors of its columns.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProjectFileSwatch?>? Colors { get; set; }

    /// <summary>A clock: "time", "since" or "countdown".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Show { get; set; }

    /// <summary>A countdown: how long it runs, in seconds.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Seconds { get; set; }

    /// <summary>A clock or a label: "small", "medium" or "large".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Size { get; set; }

    /// <summary>A clock: what it shows of the time, "hm" for hours and minutes; none for hours, minutes and seconds.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Units { get; set; }

    /// <summary>A clock that counts: false when a click does not start and pause it; none for true.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Click { get; set; }

    /// <summary>A clock that counts: false when holding it does not put it back; none for true.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Hold { get; set; }

    /// <summary>A button of the beat: it flashes every 2nd or 4th beat; none for every beat.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Every { get; set; }

    /// <summary>A button of the beat: the number of the Sound to light it follows; none for the first of the console.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Music { get; set; }

    /// <summary>
    /// A Sound to light: the sound input it hears, by its name on the PC; none for the PC's default. An
    /// output, what the PC plays on it, as "output:" and its name; "output:" alone for the PC's default output.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Input { get; set; }

    /// <summary>A Sound to light: false when its tempo does not set the rate's; none for true.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Tempo { get; set; }

    /// <summary>A Sound to light: how many bars it shows, 8, 16 or 32; none for 3 (the lows, the middles and the highs).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Bars { get; set; }
}

/// <summary>What a control drives, as it stands in a project file, see <see cref="ConsoleTarget"/>.</summary>
internal sealed class ProjectFileTarget
{
    /// <summary>"memory", "channel", "group", "key" ...</summary>
    public string? Kind { get; set; }

    /// <summary>The memory, channel, effect, sound or page; a light or group by its place in the plan's lists.</summary>
    public int? Number { get; set; }

    /// <summary>A key of the desk: its name.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Key { get; set; }

    /// <summary>A button of a channel: the level it puts it at; none for full.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Value { get; set; }
}

/// <summary>A color of a matrix, as it stands in a project file.</summary>
internal sealed class ProjectFileSwatch
{
    /// <summary>The name on its keys.</summary>
    public string? Name { get; set; }

    /// <summary>The color, "#ff3b30".</summary>
    public string? Color { get; set; }
}
