using System.Globalization;
using static DmxBox.Server.Import.ImportText;

namespace DmxBox.Server.Import;

/// <summary>The virtual console of QLC+ as the console of Lumenet.</summary>
/// <remarks>
/// <para>
/// QLC+ puts its widgets anywhere on a canvas, in pixels, in frames that may have pages of their own;
/// a page of Lumenet's console is a grid of 16 by 10 squares. The widgets outside frames, each frame
/// at the top of the canvas, and each page of a frame with pages, become a page of the console, named
/// after it; a frame inside them is part of them, unless it has pages of its own, which become pages
/// too. 50 pixels are a square, the size of a button of QLC+, so that a block of buttons keeps its
/// shape; empty space of more than a square between widgets shrinks to a square. What is larger than a
/// page goes on as many pages as it needs, and a widget that finds its squares taken goes to the
/// nearest free ones.
/// </para>
/// <list type="bullet">
/// <item>A button plays what its function became (a memory, an effect), toggled or flashed; one of
/// blackout or "stop all" presses Black out or Clear. The buttons of a solo frame are a group: one on
/// switches the others off.</item>
/// <item>A slider moves the fader of its function, the master (a grand master), a channel, or the
/// intensity of the lights whose channels it moves; a knob likewise.</item>
/// <item>An XY pad points its heads; a clock and a label stay what they are; a speed dial is a knob of
/// the rate; the first cue list is the key that switches the stack on, Back and GO.</item>
/// </list>
/// </remarks>
internal static partial class QlcImport
{
    private sealed partial class Builder
    {
        // Pixels of the virtual console to a square of the console: a button of QLC+.
        private const int Square = 50;

        private readonly List<ConsolePage> _pages = [];
        private readonly List<string> _consoleGroups = [];
        private int _controls;
        private int _widgets;
        private int _bound;
        private int _pagesBeyond;
        private int _madeGroups;
        private readonly SortedDictionary<string, int> _skipped = new(StringComparer.Ordinal);

        // The functions the virtual console plays, page by page and widget by widget, each once; the
        // chaser of the cue list that becomes the stack is not one of them.
        private IEnumerable<int> ConsoleFunctions()
        {
            var seen = new HashSet<int>();
            foreach (QlcWidget widget in workspace.ConsolePages.SelectMany(Leaves))
            {
                bool stack = widget.Kind == "CueList" && widget.Function == _stackChaser?.Id;
                if (widget.Function is int function && !stack && seen.Add(function))
                    yield return function;
            }
        }

        // A part of the canvas that becomes a page (or pages) of the console: its name, and its widgets
        // at their places in pixels, each with the group of the solo frame it is in.
        // The page's own part of the name (a page of a frame, "p2") stays when the name is cut to the length of a name.
        private sealed record Panel(string Name, List<(QlcWidget Widget, int X, int Y, string Group)> Widgets)
        {
            public string Suffix { get; init; } = "";
        }

        private ConsolePlan Console()
        {
            foreach (Panel panel in Panels().Where(panel => panel.Widgets.Count > 0))
            {
                // Once the console has all its pages, the rest is only counted.
                if (_pages.Count == ConsolePlan.MaxPages)
                {
                    _pagesBeyond++;
                    _widgets += panel.Widgets.Count;
                    continue;
                }

                Lay(panel);
            }

            return new ConsolePlan([.. _pages]) { Groups = [.. _consoleGroups] };
        }

        // The canvas in parts: the widgets of each page of the virtual console that lie outside frames,
        // then each frame on it, and each page of a frame with pages.
        private List<Panel> Panels()
        {
            var panels = new List<Panel>();
            for (int number = 0; number < workspace.ConsolePages.Count; number++)
            {
                QlcWidget page = workspace.ConsolePages[number];
                string name = page.Caption.Length > 0 ? page.Caption
                    : workspace.ConsolePages.Count > 1 ? string.Create(CultureInfo.InvariantCulture, $"Page {number + 1}")
                    : "Console";
                var loose = new Panel(name, []);
                panels.Add(loose);
                int frames = 0;
                foreach (QlcWidget child in page.Children)
                {
                    if (child.Kind is not ("Frame" or "SoloFrame"))
                    {
                        loose.Widgets.Add((child, child.X, child.Y, ""));
                        continue;
                    }

                    string frameName = child.Caption.Length > 0 ? child.Caption : string.Create(CultureInfo.InvariantCulture, $"Frame {++frames}");
                    string group = child.Kind == "SoloFrame" ? SoloGroup(child) : "";
                    if (child.Pages > 1)
                    {
                        PagesOf(child, frameName, group, panels);
                        continue;
                    }

                    var panel = new Panel(frameName, []);
                    panels.Add(panel);
                    Fill(panel, child, 0, 0, 0, group, panels);
                }
            }

            return panels;
        }

        // A panel for each page of a frame with pages: "Lights Back", "Frame 2 p3".
        private void PagesOf(QlcWidget frame, string name, string group, List<Panel> panels)
        {
            for (int page = 0; page < frame.Pages; page++)
            {
                string suffix = frame.PageNames.TryGetValue(page, out string? named) && named.Length > 0
                    ? " " + Fit(named, 12)
                    : string.Create(CultureInfo.InvariantCulture, $" p{page + 1}");
                var panel = new Panel(name, []) { Suffix = suffix };
                panels.Add(panel);
                Fill(panel, frame, page, 0, 0, group, panels);
            }
        }

        // The widgets of a frame, on one of its pages, into a panel, at their places from its top left.
        private void Fill(Panel panel, QlcWidget frame, int page, int left, int top, string group, List<Panel> panels)
        {
            foreach (QlcWidget child in frame.Children.Where(child => frame.Pages == 1 || child.Page == page))
            {
                if (child.Kind is "Frame" or "SoloFrame")
                {
                    string inner = child.Kind == "SoloFrame" ? SoloGroup(child) : group;
                    if (child.Pages > 1)
                        PagesOf(child, child.Caption.Length > 0 ? child.Caption : panel.Name, inner, panels);
                    else
                        Fill(panel, child, 0, left + child.X, top + child.Y, inner, panels);
                }
                else
                {
                    panel.Widgets.Add((child, left + child.X, top + child.Y, group));
                }
            }
        }

        // The group of the buttons of a solo frame: its caption, or "Solo", the same name never twice;
        // none once the console has all the groups it can have.
        private string SoloGroup(QlcWidget frame)
        {
            if (_consoleGroups.Count == ConsolePlan.MaxGroups)
                return "";

            string name = Fit(frame.Caption.Length > 0 ? frame.Caption : "Solo", ConsoleControl.MaxLabelLength);
            string unique = name;
            for (int number = 2; _consoleGroups.Contains(unique, StringComparer.Ordinal); number++)
                unique = Fit(name, ConsoleControl.MaxLabelLength - 4) + string.Create(CultureInfo.InvariantCulture, $" {number}");

            _consoleGroups.Add(unique);
            return unique;
        }

        // A panel on pages of the console: 50 pixels a square, a page for each 16 by 10 squares it covers.
        private void Lay(Panel panel)
        {
            var items = new List<(QlcWidget Widget, string Group, int Column, int Row)>();
            foreach ((QlcWidget widget, int x, int y, string group) in panel.Widgets)
            {
                _widgets++;
                if (widget.Bound)
                    _bound++;
                items.Add((widget, group, (int)Math.Floor(x / (double)Square), (int)Math.Floor(y / (double)Square)));
            }

            // No more than the pages of the console can hold; what is beyond waits for no page.
            int most = ConsolePlan.MaxPages * ConsolePlan.Columns * ConsolePlan.Rows;
            if (items.Count > most)
            {
                _pagesBeyond++;
                items.RemoveRange(most, items.Count - most);
            }

            items = Squeezed(items);
            var tiles = items
                .GroupBy(item => (item.Row / ConsolePlan.Rows, item.Column / ConsolePlan.Columns))
                .OrderBy(tile => tile.Key.Item1)
                .ThenBy(tile => tile.Key.Item2)
                .ToList();

            var waiting = new List<(QlcWidget Widget, string Group, int Column, int Row)>();
            int part = 0;
            foreach (var tile in tiles)
            {
                waiting.AddRange(tile
                    .OrderBy(item => item.Row)
                    .ThenBy(item => item.Column)
                    .Select(item => (item.Widget, item.Group, item.Column % ConsolePlan.Columns, item.Row % ConsolePlan.Rows)));
                if (LayPage(PageName(panel, part + 1), waiting))
                    part++;
            }

            // What found no room on its page goes on pages of its own, from the top left.
            while (waiting.Count > 0)
            {
                int before = waiting.Count;
                waiting = [.. waiting.Select(item => (item.Widget, item.Group, 0, 0))];
                if (LayPage(PageName(panel, part + 1), waiting))
                    part++;
                if (waiting.Count == before)
                    break;   // nothing could be laid: what is left is too big for a page
            }
        }

        // The places of the widgets with the empty space between them shrunk: columns and rows that no
        // widget covers, more than one in a row, become one.
        private static List<(QlcWidget Widget, string Group, int Column, int Row)> Squeezed(List<(QlcWidget Widget, string Group, int Column, int Row)> items)
        {
            int[] columns = Shrunk(items.Select(item => (item.Column, Math.Min(Squares(item.Widget.Width), ConsolePlan.Columns))));
            int[] rows = Shrunk(items.Select(item => (item.Row, Math.Min(Squares(item.Widget.Height), ConsolePlan.Rows))));
            int left = items.Min(item => item.Column);
            int top = items.Min(item => item.Row);
            return [.. items.Select(item => (item.Widget, item.Group, columns[item.Column - left], rows[item.Row - top]))];

            // For each line from the first one covered: where it goes.
            static int[] Shrunk(IEnumerable<(int Start, int Length)> spans)
            {
                List<(int Start, int Length)> all = [.. spans];
                int first = all.Min(span => span.Start);
                int last = all.Max(span => span.Start + span.Length);
                var covered = new bool[last - first];
                foreach ((int start, int length) in all)
                {
                    for (int line = start; line < start + length; line++)
                        covered[line - first] = true;
                }

                var to = new int[covered.Length];
                int at = 0;
                for (int line = 0; line < covered.Length; line++)
                {
                    to[line] = at;
                    bool emptyAfterEmpty = !covered[line] && line > 0 && !covered[line - 1];
                    if (!emptyAfterEmpty)
                        at++;
                }

                return to;
            }
        }

        // "Lights", then "Lights (2)", "Lights (3)" for the pages a part goes on beyond the first;
        // "Lights p2 (2)" for a page of a frame with pages.
        private static string PageName(Panel panel, int part)
        {
            string end = panel.Suffix + (part == 1 ? "" : string.Create(CultureInfo.InvariantCulture, $" ({part})"));
            return Fit(panel.Name, ConsolePage.MaxNameLength - end.Length) + end;
        }

        // One page of the console from the widgets waiting for one; those that find no room stay
        // waiting. False when no page was made: nothing could be laid, or the console is full.
        private bool LayPage(string name, List<(QlcWidget Widget, string Group, int Column, int Row)> waiting)
        {
            if (_pages.Count == ConsolePlan.MaxPages)
            {
                if (waiting.Count > 0)
                    _pagesBeyond++;
                waiting.Clear();
                return false;
            }

            var taken = new bool[ConsolePlan.Columns, ConsolePlan.Rows];
            var controls = new List<ConsoleControl>();
            var left = new List<(QlcWidget, string, int, int)>();
            foreach ((QlcWidget widget, string group, int column, int row) in waiting)
            {
                List<ConsoleControl> made = Controls(widget, group);
                if (made.Count == 0)
                    continue;

                // The controls of one widget stay together, side by side (the keys of a cue list).
                int width = made.Sum(control => control.Width);
                int height = made.Max(control => control.Height);
                if (FreeSpot(taken, column, row, width, height) is not { } spot)
                {
                    left.Add((widget, group, column, row));
                    continue;
                }

                int x = spot.Column;
                foreach (ConsoleControl control in made)
                {
                    controls.Add(control with { Id = ++_controls, X = x + 1, Y = spot.Row + 1 });
                    x += control.Width;
                }

                for (int across = 0; across < width; across++)
                {
                    for (int down = 0; down < height; down++)
                        taken[spot.Column + across, spot.Row + down] = true;
                }
            }

            waiting.Clear();
            waiting.AddRange(left);
            if (controls.Count == 0)
                return false;

            _pages.Add(new ConsolePage(name, [.. controls]));
            return true;
        }

        // The free place nearest to where a control would lie (a row away counts as two columns): its top left square; null for none.
        private static (int Column, int Row)? FreeSpot(bool[,] taken, int column, int row, int width, int height)
        {
            if (width > ConsolePlan.Columns || height > ConsolePlan.Rows)
                return null;

            (int, int)? best = null;
            int nearest = int.MaxValue;
            for (int y = 0; y + height <= ConsolePlan.Rows; y++)
            {
                for (int x = 0; x + width <= ConsolePlan.Columns; x++)
                {
                    int distance = ((x - column) * (x - column)) + ((y - row) * (y - row) * 2);
                    if (distance >= nearest || !Free(taken, x, y, width, height))
                        continue;

                    best = (x, y);
                    nearest = distance;
                }
            }

            return best;
        }

        private static bool Free(bool[,] taken, int x, int y, int width, int height)
        {
            for (int across = 0; across < width; across++)
            {
                for (int down = 0; down < height; down++)
                {
                    if (taken[x + across, y + down])
                        return false;
                }
            }

            return true;
        }

        // The controls a widget becomes, at 0, 0 and with their size; none for one that has no place here.
        private List<ConsoleControl> Controls(QlcWidget widget, string group)
        {
            int across = Squares(widget.Width);
            int down = Squares(widget.Height);
            string label = Fit(widget.Caption, ConsoleControl.MaxLabelLength);
            switch (widget.Kind)
            {
                case "Button":
                    if (ButtonTarget(widget) is not { } target)
                        return Skip(widget.Function is null && widget.Mode is not ("Blackout" or "StopAll") ? "buttons without a function" : "buttons of functions left out");

                    return
                    [
                        new ConsoleControl(0, ConsoleControl.ButtonKind, 0, 0, Math.Clamp(across, 1, 4), Math.Clamp(down, 1, 4))
                        {
                            Label = label,
                            Color = Shown(widget.Background),
                            Mode = widget.Mode == "Flash" ? ConsoleControl.Flash : ConsoleControl.Toggle,
                            Group = target.Kind == ConsoleTarget.KeyKind ? "" : group,
                            Targets = [target],
                        },
                    ];
                case "Slider":
                    if (FaderTarget(widget) is not { } fader)
                    {
                        return Skip(widget.Mode switch
                        {
                            "Submaster" or "Adjust" => $"sliders in {widget.Mode} mode",
                            "Playback" when widget.Function is null => "sliders without a function",
                            "Level" or "" when widget.Channels.Count == 0 => "sliders without channels",
                            _ => "sliders of functions or fixtures left out",
                        });
                    }

                    bool knob = widget.Style == "Knob";
                    return
                    [
                        new ConsoleControl(
                            0,
                            knob ? ConsoleControl.KnobKind : ConsoleControl.SliderKind,
                            0,
                            0,
                            knob ? 2 : 1,
                            knob ? 2 : Math.Clamp(down, 2, ConsolePlan.Rows))
                        {
                            Label = label,
                            Targets = [fader],
                        },
                    ];
                case "XYPad":
                    if (LightsTarget(LightsOfHeads(widget.Channels), widget.Caption) is not { } heads)
                        return Skip("XY pads of fixtures left out");

                    int side = Math.Clamp(Math.Min(across, down), 3, 6);
                    return [new ConsoleControl(0, ConsoleControl.PadKind, 0, 0, side, side) { Label = label, Targets = [heads] }];
                case "Label":
                    return label.Length == 0 ? [] : [new ConsoleControl(0, ConsoleControl.LabelKind, 0, 0, Math.Clamp(across, 1, 8), 1) { Label = label }];
                case "Clock":
                    string show = widget.ClockType switch
                    {
                        "Stopwatch" => ConsoleControl.Since,
                        "Countdown" => ConsoleControl.Countdown,
                        _ => ConsoleControl.Time,
                    };
                    return
                    [
                        new ConsoleControl(0, ConsoleControl.ClockKind, 0, 0, Math.Clamp(across, 2, 6), 1)
                        {
                            Label = label,
                            Show = show,
                            Seconds = show == ConsoleControl.Countdown ? Math.Clamp(widget.Seconds, 1, ConsoleControl.MaxSeconds) : ConsoleControl.DefaultSeconds,
                        },
                    ];
                case "SpeedDial":
                    return
                    [
                        new ConsoleControl(0, ConsoleControl.KnobKind, 0, 0, 2, 2)
                        {
                            Label = label.Length > 0 ? label : "Rate",
                            Targets = [new ConsoleTarget(ConsoleTarget.RateKind, 0)],
                        },
                    ];
                case "CueList":
                    return CueListKeys(widget, label);
                default:
                    return Skip(widget.Kind switch
                    {
                        "AudioTriggers" => "audio triggers",
                        "Matrix" or "Animation" => "animation widgets",
                        _ => "widgets of other kinds",
                    });
            }
        }

        // The first cue list plays the stack: the key that switches it on, Back and GO. Any other plays
        // its chaser as a sequence, from a button.
        private List<ConsoleControl> CueListKeys(QlcWidget widget, string label)
        {
            if (ReferenceEquals(widget, _stackWidget))
            {
                return
                [
                    Key("Stack", "stack.live"),
                    Key("Back", "stack.previous"),
                    Key(label.Length > 0 ? Fit($"GO {label}", ConsoleControl.MaxLabelLength) : "GO", "stack.play"),
                ];
            }

            if (widget.Function is int other && Place(other) is { } played)
                return [new ConsoleControl(0, ConsoleControl.ButtonKind, 0, 0, 2, 1) { Label = label, Targets = [Target(played)] }];

            return Skip("cue lists of chasers left out");

            static ConsoleControl Key(string text, string key) =>
                new(0, ConsoleControl.ButtonKind, 0, 0, 1, 1) { Label = text, Targets = [new ConsoleTarget(ConsoleTarget.KeyKind, 0) { Key = key }] };
        }

        // What a button plays: its function, or a key of the desk.
        private ConsoleTarget? ButtonTarget(QlcWidget widget)
        {
            return widget.Mode switch
            {
                "Blackout" => new ConsoleTarget(ConsoleTarget.KeyKind, 0) { Key = "master.blackout" },
                "StopAll" => new ConsoleTarget(ConsoleTarget.KeyKind, 0) { Key = "master.clear" },
                _ when widget.Function is int function && Place(function) is { } played => Target(played),
                _ => null,
            };
        }

        // What a slider moves: the fader of its function, the master, a channel, or the lights it dims.
        private ConsoleTarget? FaderTarget(QlcWidget widget)
        {
            switch (widget.Mode)
            {
                case "Playback":
                    return widget.Function is int function && Place(function) is { } played ? Target(played) : null;
                case "GrandMaster":
                    return new ConsoleTarget(ConsoleTarget.MasterKind, 0);
                case "Level" or "":
                    var channels = widget.Channels
                        .Where(channel => _fixtures.TryGetValue(channel.Fixture, out QlcFixture? fixture) && channel.Channel < fixture.Channels)
                        .ToList();
                    var numbers = channels.Select(channel => _firstChannel[channel.Fixture] + channel.Channel + 1).Distinct().ToList();
                    if (numbers.Count == 0)
                        return null;
                    if (numbers.Count == 1)
                        return new ConsoleTarget(ConsoleTarget.ChannelKind, numbers[0]);

                    // Several channels: the intensity of the lights they belong to (of a pack of dimmers, the head of each).
                    var heads = channels.Select(channel => (channel.Fixture, _fixtures[channel.Fixture].IsDimmers ? channel.Channel : 0));
                    return LightsTarget(LightsOfHeads(heads), widget.Caption);
                default:
                    return null;
            }
        }

        // Lights to play as one: a light, a group of the plan with just these lights, or a new group
        // named after the widget; null for none, or when the plan has all the groups it can have.
        private ConsoleTarget? LightsTarget(IEnumerable<int> lights, string name)
        {
            int[] chosen = [.. lights.Distinct().Order()];
            if (chosen.Length == 0)
                return null;
            if (chosen.Length == 1)
                return new ConsoleTarget(ConsoleTarget.FixtureKind, chosen[0]);

            if (_groups.FirstOrDefault(group => group.Lights.Order().SequenceEqual(chosen)) is { } same)
                return new ConsoleTarget(ConsoleTarget.GroupKind, same.Id);
            if (_groups.Count == StagePlan.MaxGroups)
                return null;

            string groupName = Fit(name.Length > 0 ? name : string.Create(CultureInfo.InvariantCulture, $"Console {_madeGroups + 1}"), LightGroup.MaxNameLength);
            var made = new LightGroup(_groups.Count + 1, groupName, chosen);
            _groups.Add(made);
            _madeGroups++;
            return new ConsoleTarget(ConsoleTarget.GroupKind, made.Id);
        }

        private static ConsoleTarget Target((string Kind, int Number) played)
        {
            return new ConsoleTarget(played.Kind == Step.EffectTarget ? ConsoleTarget.EffectKind : ConsoleTarget.MemoryKind, played.Number);
        }

        // A background that shows on the console: none for one so dark that the key would not be seen.
        private static string Shown(string? background)
        {
            if (background is null || background.Length != 7)
                return "";

            int red = Convert.ToInt32(background[1..3], 16);
            int green = Convert.ToInt32(background[3..5], 16);
            int blue = Convert.ToInt32(background[5..7], 16);
            return Math.Max(red, Math.Max(green, blue)) < 48 ? "" : background;
        }

        private static int Squares(int pixels)
        {
            return Math.Max(1, (int)Math.Round(pixels / (double)Square));
        }

        private List<ConsoleControl> Skip(string reason)
        {
            _skipped[reason] = _skipped.GetValueOrDefault(reason) + 1;
            return [];
        }

        private void TellConsole(List<string> report)
        {
            if (_widgets == 0)
                return;

            int controls = _pages.Sum(page => page.Controls.Length);
            report.Add($"The console has {Counted(_pages.Count, "page")} with {Counted(controls, "control")}: a page for the widgets outside " +
                       "frames, for each frame and for each page of a frame with pages, 50 pixels to a square. The buttons of a solo frame are a group.");
            if (_madeGroups > 0)
                report.Add($"Groups of lights made for sliders and XY pads of several fixtures: {_madeGroups}.");
            if (_skipped.Count > 0)
                report.Add($"Left out of the console: {Join([.. _skipped.Select(entry => string.Create(CultureInfo.InvariantCulture, $"{entry.Key} ({entry.Value})"))])}.");
            if (_pagesBeyond > 0)
                report.Add(string.Create(CultureInfo.InvariantCulture, $"Pages beyond the {ConsolePlan.MaxPages} the console can have: {_pagesBeyond}. They are left out."));
            if (_bound > 0)
            {
                report.Add(string.Create(CultureInfo.InvariantCulture, $"Widgets played by a key of the keyboard or a MIDI control: {_bound}. ") +
                           "Those keys and controls are not taken: Lumenet keeps them for each device, in Settings.");
            }
        }
    }
}
