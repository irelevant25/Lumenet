using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace DmxBox.Server.Import;

/// <summary>
/// A workspace of QLC+ (qlcplus.org), the open lighting desk, as its file (".qxw", XML) holds it:
/// what the import (<see cref="QlcImport"/>) takes from it.
/// </summary>
/// <remarks>
/// <para>
/// The file has no published schema; what it holds is what QLC+ writes and reads (its classes Doc,
/// Fixture, Scene, Chaser, EFX, RGBMatrix and those of the virtual console, VC...), from QLC+ 4.0 to
/// 5. The reader takes the parts by their names, whatever namespace the file gives them (QLC+ 4.12
/// added one), and passes over what it does not know.
/// </para>
/// <list type="bullet">
/// <item>Fixtures have their universe and address counted from 0, and their channels by count. A
/// fixture of the model "Generic" is a pack of dimmers, one channel each; one of "RGBPanel" a panel of
/// cells of the colors its mode names ("RGB", "BGR", "RGBW", "RGB 16bit").</item>
/// <item>Times are milliseconds. <see cref="Infinite"/> is a step that waits for a press,
/// <see cref="Default"/> one that takes the time of its function.</item>
/// <item>A scene gives levels as "channel,value,channel,value" per fixture (QLC+ 4) or as one
/// Value element each (QLC 3). A step of a sequence gives its own levels, as
/// "fixture:channel,value,...:fixture:...".</item>
/// <item>Colors are ARGB numbers, 4294901760 for red.</item>
/// </list>
/// </remarks>
internal sealed class QlcWorkspace
{
    /// <summary>A time that never ends: a step that waits for a press.</summary>
    public const uint Infinite = 4294967294;

    /// <summary>A time that is that of the function the step plays.</summary>
    public const uint Default = 4294967295;

    /// <summary>The most characters a file may have: more than the desk program takes in one message.</summary>
    public const long MaxCharacters = 16_000_000;

    /// <summary>The deepest elements may lie in elements: a workspace of QLC+ goes about 20 deep.</summary>
    public const int MaxXmlDepth = 256;

    /// <summary>What wrote the file, like "Q Light Controller Plus 4.12.7"; empty if it does not say.</summary>
    public string Creator { get; private init; } = "";

    public List<QlcFixture> Fixtures { get; } = [];

    public List<QlcFixtureGroup> Groups { get; } = [];

    /// <summary>The functions by their number, in the order of the file.</summary>
    public Dictionary<int, QlcFunction> Functions { get; } = [];

    public List<QlcUniverse> Universes { get; } = [];

    /// <summary>Where the 2D monitor shows the fixtures; null when the file does not say.</summary>
    public QlcMonitor? Monitor { get; private set; }

    /// <summary>The pages of the virtual console, each a frame: QLC+ 4 has one, QLC+ 5 can have more.</summary>
    public List<QlcWidget> ConsolePages { get; } = [];

    /// <summary>Groups of channels: the import has no place for them, they are counted for the report.</summary>
    public int ChannelGroups { get; private set; }

    /// <summary>Palettes (QLC+ 5): counted for the report.</summary>
    public int Palettes { get; private set; }

    /// <summary>Reads a workspace.</summary>
    /// <param name="text">What the file holds.</param>
    /// <exception cref="XmlException">The text is no XML.</exception>
    /// <exception cref="InvalidDataException">The XML is no workspace of QLC+.</exception>
    public static QlcWorkspace Read(string text)
    {
        // The file starts with <!DOCTYPE Workspace>: passed over, and nothing outside the text is ever read.
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            MaxCharactersInDocument = MaxCharacters,
        };
        // Elements in elements deeper than any workspace has are refused before the document is built: some
        // of what .NET does with a document (the text of an element with all in it) goes down it by recursion.
        using (var probe = XmlReader.Create(new StringReader(text), settings))
        {
            while (probe.Read())
            {
                if (probe.Depth > MaxXmlDepth)
                    throw new InvalidDataException($"It has elements in elements more than {MaxXmlDepth} deep.");
            }
        }

        using var reader = XmlReader.Create(new StringReader(text), settings);
        XElement root = XDocument.Load(reader).Root ?? throw new InvalidDataException("The file is empty.");
        if (root.Name.LocalName != "Workspace")
            throw new InvalidDataException("The file is no workspace of QLC+.");

        XElement? creator = root.One("Creator");
        var workspace = new QlcWorkspace
        {
            Creator = string.Join(" ", new[] { creator.One("Name").Text(), creator.One("Version").Text() }.Where(part => part.Length > 0)),
        };

        if (root.One("Engine") is { } engine)
            workspace.ReadEngine(engine);
        if (root.One("VirtualConsole") is { } console)
            workspace.ConsolePages.AddRange(console.All("Frame").Select(frame => QlcWidget.Read(frame, insideSolo: false, depth: 0)));

        // QLC+ 4 keeps the monitor in the engine; anywhere else is taken too.
        if (workspace.Monitor is null && root.Descendants().FirstOrDefault(element => element.Name.LocalName == "Monitor") is { } monitor)
            workspace.Monitor = QlcMonitor.Read(monitor);

        return workspace;
    }

    private void ReadEngine(XElement engine)
    {
        foreach (XElement element in engine.Elements())
        {
            switch (element.Name.LocalName)
            {
                case "Fixture":
                    if (QlcFixture.Read(element) is { } fixture)
                        Fixtures.Add(fixture);
                    break;
                case "FixtureGroup":
                    if (QlcFixtureGroup.Read(element) is { } group)
                        Groups.Add(group);
                    break;
                case "ChannelsGroup":
                    ChannelGroups++;
                    break;
                case "Palette":
                    Palettes++;
                    break;
                case "Function":
                    if (QlcFunction.Read(element) is { } function)
                        Functions.TryAdd(function.Id, function);
                    break;
                case "InputOutputMap":
                    Universes.AddRange(element.All("Universe").Select(QlcUniverse.Read));
                    break;
                case "Monitor":
                    Monitor = QlcMonitor.Read(element);
                    break;
            }
        }
    }
}

/// <summary>A fixture of the workspace.</summary>
/// <param name="Universe">Its universe, from 0.</param>
/// <param name="Address">Its first channel in the universe, from 0.</param>
/// <param name="Channels">How many channels it has.</param>
internal sealed record QlcFixture(int Id, string Name, string Manufacturer, string Model, string Mode, int Universe, int Address, int Channels)
{
    /// <summary>A pack of dimmers that QLC+ makes itself, without a file: each channel is a dimmer.</summary>
    public bool IsDimmers => Manufacturer == "Generic" && Model == "Generic";

    /// <summary>A panel of colored cells that QLC+ makes itself, without a file.</summary>
    public bool IsPanel => Manufacturer == "Generic" && Model == "RGBPanel";

    public static QlcFixture? Read(XElement element)
    {
        if (!QlcXml.Number(element.One("ID").Text(), out int id))
            return null;

        return new QlcFixture(
            id,
            element.One("Name").Text(),
            element.One("Manufacturer").Text(),
            element.One("Model").Text(),
            element.One("Mode").Text(),
            QlcXml.Int(element.One("Universe").Text(), 0),
            QlcXml.Int(element.One("Address").Text(), 0),
            Math.Clamp(QlcXml.Int(element.One("Channels").Text(), 1), 1, Desk.MaxChannels));
    }
}

/// <summary>A group of fixtures, or of heads of fixtures, on a grid (QLC+ plays RGB matrices on them).</summary>
internal sealed record QlcFixtureGroup(int Id, string Name, IReadOnlyList<(int Fixture, int Head)> Heads)
{
    public static QlcFixtureGroup? Read(XElement element)
    {
        if (!QlcXml.Number(element.Attr("ID"), out int id))
            return null;

        var heads = new List<(int, int)>();
        foreach (XElement head in element.All("Head"))
        {
            if (QlcXml.Number(head.Attr("Fixture"), out int fixture))
                heads.Add((fixture, QlcXml.Int(head.Text(), 0)));
        }

        return new QlcFixtureGroup(id, element.One("Name").Text(), heads);
    }
}

/// <summary>A level of a scene or of a step of a sequence: a channel of a fixture, counted from 0.</summary>
internal readonly record struct QlcValue(int Fixture, int Channel, byte Value);

/// <summary>A function of the workspace: a scene, a chaser, an EFX and so on. Times in milliseconds.</summary>
internal class QlcFunction
{
    public const string Scene = "Scene";
    public const string Chaser = "Chaser";
    public const string Sequence = "Sequence";
    public const string Efx = "EFX";
    public const string Matrix = "RGBMatrix";
    public const string Collection = "Collection";
    public const string Show = "Show";
    public const string Audio = "Audio";
    public const string Script = "Script";
    public const string Video = "Video";

    public int Id { get; private set; }

    public string Type { get; private set; } = "";

    public string Name { get; private set; } = "";

    public uint FadeIn { get; private set; }

    public uint FadeOut { get; private set; }

    public uint Duration { get; private set; }

    /// <summary>True when its times count beats, a thousand to a beat, not milliseconds (QLC+ 4.11 and later).</summary>
    public bool Beats { get; private set; }

    public bool Backward { get; private set; }

    /// <summary>"Loop", "SingleShot", "PingPong" or "Random".</summary>
    public string RunOrder { get; private set; } = "Loop";

    public static QlcFunction? Read(XElement element)
    {
        if (!QlcXml.Number(element.Attr("ID"), out int id))
            return null;

        string type = element.Attr("Type");
        QlcFunction function = type switch
        {
            Scene => new QlcScene(element),
            Chaser or Sequence => new QlcChaser(element),
            Efx => new QlcEfx(element),
            Matrix => new QlcMatrix(element),
            Collection => new QlcCollection(element),
            _ => new QlcFunction(),
        };

        function.Id = id;
        function.Type = type;
        function.Name = element.Attr("Name");
        if (element.One("Speed") is { } speed)
        {
            function.FadeIn = QlcXml.Time(speed.Attr("FadeIn"));
            function.FadeOut = QlcXml.Time(speed.Attr("FadeOut"));
            function.Duration = QlcXml.Time(speed.Attr("Duration"));
        }

        function.Beats = element.One("Tempo").Text() == "Beats";
        function.Backward = element.One("Direction").Text() == "Backward";
        if (element.One("RunOrder").Text() is { Length: > 0 } order)
            function.RunOrder = order;

        return function;
    }
}

/// <summary>A scene: levels of channels of fixtures.</summary>
internal sealed class QlcScene : QlcFunction
{
    public QlcScene(XElement element)
    {
        foreach (XElement part in element.Elements())
        {
            if (part.Name.LocalName == "FixtureVal" && QlcXml.Number(part.Attr("ID"), out int fixture))
            {
                Values.AddRange(QlcXml.Levels(fixture, part.Text()));
            }
            else if (part.Name.LocalName == "Value"
                && QlcXml.Number(part.Attr("Fixture"), out int oldFixture)
                && QlcXml.Number(part.Attr("Channel"), out int channel))
            {
                // QLC 3: one element per level.
                Values.Add(new QlcValue(oldFixture, channel, QlcXml.Byte(part.Text())));
            }
        }
    }

    public List<QlcValue> Values { get; } = [];
}

/// <summary>
/// A chaser, or a sequence (a chaser whose steps have levels of their own, on the channels of the
/// scene it is bound to). The step times count by its speed modes: "Common" all steps the chaser's
/// own, "PerStep" each step its own, else ("Default") each step those of the function it plays.
/// </summary>
internal sealed class QlcChaser : QlcFunction
{
    public QlcChaser(XElement element)
    {
        IsSequence = element.Attr("Type") == Sequence;
        if (element.One("SpeedModes") is { } modes)
        {
            FadeInMode = modes.Attr("FadeIn");
            FadeOutMode = modes.Attr("FadeOut");
            DurationMode = modes.Attr("Duration");
        }

        var numbered = new List<(int Number, QlcStep Step)>();
        foreach (XElement step in element.All("Step"))
        {
            bool hasHold = step.Attribute("Hold") is not null;
            uint fadeIn = QlcXml.Time(step.Attr("FadeIn"));
            uint hold = QlcXml.Time(step.Attr("Hold"));
            uint duration = QlcXml.Time(step.Attr("Duration"));

            // A file of QLC+ 4.0 gives the duration, a newer one the hold; the duration is the fade in and the hold.
            if (hasHold)
                duration = hold >= QlcWorkspace.Infinite ? hold : fadeIn + hold;

            int function = -1;
            IReadOnlyList<QlcValue> values = [];
            if (step.Attribute("Values") is not null)
                values = QlcXml.StepLevels(step.Text());
            else if (!QlcXml.Number(step.Text(), out function))
                function = -1;

            var read = new QlcStep(function, fadeIn, duration, QlcXml.Time(step.Attr("FadeOut")), values, step.Attr("Note"));
            numbered.Add((QlcXml.Int(step.Attr("Number"), numbered.Count), read));
        }

        // The steps in the order of their numbers, as QLC+ puts them.
        Steps = [.. numbered.OrderBy(entry => entry.Number).Select(entry => entry.Step)];
    }

    /// <summary>True for a sequence: its steps have levels of their own.</summary>
    public bool IsSequence { get; }

    public string FadeInMode { get; } = "Default";

    public string FadeOutMode { get; } = "Default";

    public string DurationMode { get; } = "Common";

    public IReadOnlyList<QlcStep> Steps { get; }
}

/// <summary>A step of a chaser or a sequence, its times in milliseconds.</summary>
/// <param name="Function">The function it plays; -1 for a step of a sequence, which has levels of its own.</param>
/// <param name="Duration">How long until the next step starts, the fade in included; <see cref="QlcWorkspace.Infinite"/> for a press.</param>
/// <param name="Values">The levels of a step of a sequence.</param>
internal sealed record QlcStep(int Function, uint FadeIn, uint Duration, uint FadeOut, IReadOnlyList<QlcValue> Values, string Note);

/// <summary>
/// An EFX: a shape that moves heads (pan and tilt), or that QLC+ plays on dimmers or colors. Its
/// width and height go to 127 (the whole range), its center (offset) from 0 to 255; its duration is
/// one round of the shape.
/// </summary>
internal sealed class QlcEfx : QlcFunction
{
    public QlcEfx(XElement element)
    {
        Algorithm = element.One("Algorithm").Text();
        Width = QlcXml.Int(element.One("Width").Text(), 127);
        Height = QlcXml.Int(element.One("Height").Text(), 127);
        Rotation = QlcXml.Int(element.One("Rotation").Text(), 0);
        Relative = element.One("IsRelative").Text() is "1" or "True" or "true";
        Propagation = element.One("PropagationMode").Text();
        foreach (XElement axis in element.All("Axis"))
        {
            int offset = QlcXml.Int(axis.One("Offset").Text(), 127);
            int frequency = QlcXml.Int(axis.One("Frequency").Text(), 0);
            if (axis.Attr("Name") == "X")
            {
                XOffset = offset;
                XFrequency = frequency > 0 ? frequency : XFrequency;
            }
            else if (axis.Attr("Name") == "Y")
            {
                YOffset = offset;
                YFrequency = frequency > 0 ? frequency : YFrequency;
            }
        }

        foreach (XElement fixture in element.All("Fixture"))
        {
            if (QlcXml.Number(fixture.One("ID").Text(), out int id))
                Fixtures.Add(new QlcEfxFixture(id, fixture.One("Mode").Text() is { Length: > 0 } mode ? mode : "Position"));
        }
    }

    /// <summary>"Circle", "Eight", "Line", "Line2", "Diamond", "Square", "SquareChoppy", "SquareTrue", "Leaf" or "Lissajous".</summary>
    public string Algorithm { get; }

    public int Width { get; }

    public int Height { get; }

    public int Rotation { get; }

    /// <summary>True when the shape moves around where the heads point, not around its offset.</summary>
    public bool Relative { get; }

    public int XOffset { get; } = 127;

    public int YOffset { get; } = 127;

    /// <summary>A Lissajous figure: how often the X axis (the pan) swings in a cycle; QLC+ starts at 2.</summary>
    public int XFrequency { get; } = 2;

    /// <summary>A Lissajous figure: how often the Y axis (the tilt) swings in a cycle; QLC+ starts at 3.</summary>
    public int YFrequency { get; } = 3;

    /// <summary>"Parallel" (all heads together), "Serial" or "Asymmetric" (one after the other).</summary>
    public string Propagation { get; }

    public List<QlcEfxFixture> Fixtures { get; } = [];
}

/// <summary>A fixture of an EFX, and what the EFX moves of it: "Position" (pan and tilt), "Dimmer" or "RGB".</summary>
internal sealed record QlcEfxFixture(int Fixture, string Mode);

/// <summary>An RGB matrix: a pattern over the heads of a group of fixtures, by a script or plain.</summary>
internal sealed class QlcMatrix : QlcFunction
{
    public QlcMatrix(XElement element)
    {
        XElement? algorithm = element.One("Algorithm");
        AlgorithmType = algorithm?.Attr("Type") ?? "";
        Algorithm = algorithm.Text();
        if (QlcXml.Number(element.One("FixtureGroup").Text(), out int group))
            Group = group;
        ControlMode = element.One("ControlMode").Text() is { Length: > 0 } mode ? mode : "RGB";

        // QLC+ 4 has a start and an end color, QLC+ 5 up to five numbered ones.
        var colors = new SortedDictionary<int, uint>();
        if (QlcXml.Color(element.One("MonoColor").Text()) is { } start)
            colors[0] = start;
        if (QlcXml.Color(element.One("EndColor").Text()) is { } end)
            colors[1] = end;
        foreach (XElement color in element.All("Color"))
        {
            if (QlcXml.Color(color.Text()) is { } value)
                colors[QlcXml.Int(color.Attr("Index"), colors.Count)] = value;
        }

        Colors = [.. colors.Values];
    }

    /// <summary>"Plain", "Script", "Text", "Image" or "Audio".</summary>
    public string AlgorithmType { get; }

    /// <summary>The name of the script, like "Fill" or "Plasma (Colors)"; empty for the others.</summary>
    public string Algorithm { get; }

    public int? Group { get; }

    /// <summary>What it plays on the heads: "RGB", "Dimmer", "White", "Amber", "UV" or "Shutter".</summary>
    public string ControlMode { get; }

    /// <summary>Its colors, ARGB, the first first; a color the file leaves out (0, an end color not set) is not there.</summary>
    public IReadOnlyList<uint> Colors { get; }
}

/// <summary>A collection: functions that play together.</summary>
internal sealed class QlcCollection : QlcFunction
{
    public QlcCollection(XElement element)
    {
        foreach (XElement step in element.All("Step"))
        {
            if (QlcXml.Number(step.Text(), out int function))
                Functions.Add(function);
        }
    }

    public List<int> Functions { get; } = [];
}

/// <summary>A universe of the workspace and what plays it.</summary>
/// <param name="Id">Its number, from 0.</param>
/// <param name="Outputs">Its outputs: QLC+ 4 has one, QLC+ 5 can have more.</param>
internal sealed record QlcUniverse(int Id, string Name, IReadOnlyList<QlcOutput> Outputs)
{
    public static QlcUniverse Read(XElement element)
    {
        List<QlcOutput> outputs = [.. element.All("Output").Select(output =>
        {
            var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (output.One("PluginParameters") is { } given)
            {
                foreach (XAttribute attribute in given.Attributes())
                    parameters[attribute.Name.LocalName] = attribute.Value.Trim();
            }

            return new QlcOutput(output.Attr("Plugin"), output.Attr("UID"), parameters);
        })];
        return new QlcUniverse(QlcXml.Int(element.Attr("ID"), 0), element.Attr("Name"), outputs);
    }
}

/// <summary>
/// An output of a universe: its plugin ("ArtNet", "E1.31", "DMX USB", "Loopback" ...), the device or
/// the address of this PC it goes out of, and the plugin's settings (Art-Net: "outputIP" and
/// "outputUni"; sACN: "outputUni", "outputMode", "outputIP", "outputPriority").
/// </summary>
internal sealed record QlcOutput(string Plugin, string Device, IReadOnlyDictionary<string, string> Parameters);

/// <summary>
/// The 2D monitor of QLC+: the stage as a grid of meters (or feet), and where each fixture is on it,
/// in millimeters. QLC+ 5 has a third dimension: its floor is X and Z, Y goes up.
/// </summary>
/// <param name="Width">The grid across, in meters.</param>
/// <param name="Depth">The grid from back to front, in meters.</param>
/// <param name="Items">Each fixture and head that has a place: X across and Y from the back, in meters.</param>
internal sealed record QlcMonitor(double Width, double Depth, IReadOnlyDictionary<(int Fixture, int Head), QlcPlace> Items)
{
    private const double FeetToMeters = 0.3048;

    public static QlcMonitor Read(XElement element)
    {
        XElement? grid = element.One("Grid");
        bool feet = grid?.Attr("Units") == "1";
        double scale = feet ? FeetToMeters : 1;
        double width = QlcXml.Real(grid?.Attr("Width"), 5) * scale;
        double height = QlcXml.Real(grid?.Attr("Height"), 3) * scale;
        double depth = QlcXml.Real(grid?.Attr("Depth"), 0) * scale;

        List<XElement> items = [.. element.All("FxItem")];

        // The floor is X and Z where a third dimension is used, else X and Y (QLC+ 4).
        bool floorZ = items.Any(item => QlcXml.Real(item.Attr("ZPos"), 0) != 0);
        var places = new Dictionary<(int, int), QlcPlace>();
        foreach (XElement item in items)
        {
            if (!QlcXml.Number(item.Attr("ID"), out int fixture))
                continue;

            double x = QlcXml.Real(item.Attr("XPos"), 0) / 1000;
            double y = QlcXml.Real(item.Attr(floorZ ? "ZPos" : "YPos"), 0) / 1000;
            string gel = item.Attr("GelColor");
            places.TryAdd((fixture, QlcXml.Int(item.Attr("Head"), 0)), new QlcPlace(x, y, gel.Length > 0 ? gel : null));
        }

        // The depth of the grid, where it has one (QLC+ 4.12 and later), is the stage from back to front.
        return new QlcMonitor(width, depth > 0 ? depth : height, places);
    }
}

/// <summary>Where the monitor has a fixture, in meters, and the color of its gel, as "#ff0000"; null without one.</summary>
internal sealed record QlcPlace(double X, double Y, string? Gel);

/// <summary>
/// A widget of the virtual console: a frame with the widgets in it, a button, a slider and so on. Its
/// place is in pixels, from the top left of the frame it is in.
/// </summary>
internal sealed class QlcWidget
{
    /// <summary>What it is: the name of its element, "Frame", "SoloFrame", "Button", "Slider", "XYPad", "CueList" ...</summary>
    public string Kind { get; private init; } = "";

    public string Caption { get; private init; } = "";

    public int X { get; private init; }

    public int Y { get; private init; }

    public int Width { get; private init; }

    public int Height { get; private init; }

    /// <summary>The page of the frame it is on, from 0, in a frame of several pages.</summary>
    public int Page { get; private init; }

    /// <summary>Its background, as "#rrggbb"; null for that of the console.</summary>
    public string? Background { get; private init; }

    /// <summary>True when a key of the keyboard or a MIDI control plays it.</summary>
    public bool Bound { get; private init; }

    /// <summary>True for a widget in a solo frame: one of its buttons on switches the others off.</summary>
    public bool InSolo { get; private init; }

    /// <summary>A frame: the widgets in it.</summary>
    public List<QlcWidget> Children { get; } = [];

    /// <summary>How deep frames may lie in frames: QLC+'s own files go three or four deep; a file that goes deeper is refused.</summary>
    public const int MaxDepth = 16;

    /// <summary>The farthest a widget's place and size count, in pixels: far more than a screen.</summary>
    public const int MaxPixels = 100_000;

    /// <summary>A frame: how many pages it has (1 for one that is no frame of pages, at most as many as the console can have), and their names; empty where it has none.</summary>
    public int Pages { get; private init; } = 1;

    public Dictionary<int, string> PageNames { get; } = [];

    /// <summary>A button: the function it plays; a slider in "Playback": the function it fades; a cue list: its chaser.</summary>
    public int? Function { get; private init; }

    /// <summary>A button: "Toggle", "Flash", "Blackout" or "StopAll". A slider: "Level", "Playback", "Submaster", "GrandMaster" or "Adjust".</summary>
    public string Mode { get; private init; } = "";

    /// <summary>A slider: "Slider" or "Knob".</summary>
    public string Style { get; private init; } = "";

    /// <summary>A slider in "Level": the channels it moves. An XY pad: the heads it points (channel = head).</summary>
    public List<(int Fixture, int Channel)> Channels { get; } = [];

    /// <summary>A clock: "Clock", "Stopwatch" or "Countdown", and how long a countdown runs.</summary>
    public string ClockType { get; private init; } = "";

    public int Seconds { get; private init; }

    // The parts of a widget that are no widgets themselves.
    private static readonly HashSet<string> Parts =
    [
        "WindowState", "Appearance", "AllowChildren", "AllowResize", "ShowHeader", "ShowEnableButton", "Collapsed",
        "Disabled", "Multipage", "Shortcut", "Mixing", "ExcludeMonitored", "Enable", "Next", "Previous", "PagesLoop",
        "Input", "Key", "Properties",
    ];

    // The widgets the import knows; any other element of a frame is a widget it does not.
    private static readonly HashSet<string> Known =
        ["Frame", "SoloFrame", "Button", "Slider", "Knob", "XYPad", "CueList", "SpeedDial", "Label", "Clock", "AudioTriggers", "Matrix", "Animation"];

    /// <param name="element">The widget's element.</param>
    /// <param name="insideSolo">True for a widget in a solo frame, or in a frame inside one.</param>
    /// <param name="depth">How many frames it is in.</param>
    /// <exception cref="InvalidDataException">Frames lie in frames deeper than <see cref="MaxDepth"/>.</exception>
    public static QlcWidget Read(XElement element, bool insideSolo, int depth)
    {
        if (depth > MaxDepth)
            throw new InvalidDataException($"Its virtual console has frames in frames more than {MaxDepth} deep.");

        string kind = element.Name.LocalName;
        bool frame = kind is "Frame" or "SoloFrame";
        XElement? state = element.One("WindowState");
        XElement? multipage = element.One("Multipage");
        int? function = kind switch
        {
            "Button" => QlcXml.Number(element.One("Function")?.Attr("ID"), out int id) ? id : null,
            "Slider" => QlcXml.Number(element.One("Playback")?.One("Function").Text(), out int id) ? id : null,
            "CueList" => QlcXml.Number((element.One("Chaser") ?? element.One("Function")).Text(), out int id) ? id : null,
            _ => null,
        };

        string background = element.One("Appearance")?.One("BackgroundColor").Text() ?? "";
        var widget = new QlcWidget
        {
            Kind = Known.Contains(kind) ? kind : "Unknown",
            Caption = element.Attr("Caption"),
            X = Math.Clamp(QlcXml.Int(state?.Attr("X"), 0), 0, MaxPixels),
            Y = Math.Clamp(QlcXml.Int(state?.Attr("Y"), 0), 0, MaxPixels),
            Width = Math.Clamp(QlcXml.Int(state?.Attr("Width"), 0), 0, MaxPixels),
            Height = Math.Clamp(QlcXml.Int(state?.Attr("Height"), 0), 0, MaxPixels),
            Page = QlcXml.Int(element.Attr("Page"), 0),
            Background = QlcXml.Color(background) is { } argb ? QlcXml.Hex(argb) : null,
            Bound = !frame && element.Descendants().Any(part => part.Name.LocalName is "Input" or "Key"),
            InSolo = insideSolo,
            Pages = multipage is null ? 1 : Math.Clamp(QlcXml.Int(multipage.Attr("PagesNum"), 1), 1, ConsolePlan.MaxPages),
            Function = function,
            Mode = kind == "Slider" ? element.One("SliderMode").Text() : element.One("Action").Text(),
            Style = element.Attr("WidgetStyle"),
            ClockType = element.Attr("Type"),
            Seconds = (QlcXml.Int(element.Attr("Hours"), 0) * 3600) + (QlcXml.Int(element.Attr("Minutes"), 0) * 60) + QlcXml.Int(element.Attr("Seconds"), 0),
        };

        foreach (XElement shortcut in element.All("Shortcut"))
        {
            if (shortcut.Attr("Name") is { Length: > 0 } name)
                widget.PageNames.TryAdd(QlcXml.Int(shortcut.Attr("Page"), 0), name);
        }

        if (kind == "Slider")
        {
            foreach (XElement channel in element.One("Level")?.All("Channel") ?? [])
            {
                if (QlcXml.Number(channel.Attr("Fixture"), out int fixture) && QlcXml.Number(channel.Text(), out int index))
                    widget.Channels.Add((fixture, index));
            }
        }
        else if (kind == "XYPad")
        {
            foreach (XElement fixture in element.All("Fixture"))
            {
                if (QlcXml.Number(fixture.Attr("ID"), out int id))
                    widget.Channels.Add((id, QlcXml.Int(fixture.Attr("Head"), 0)));
            }
        }
        else if (kind is "Frame" or "SoloFrame")
        {
            bool solo = insideSolo || kind == "SoloFrame";
            foreach (XElement child in element.Elements().Where(child => !Parts.Contains(child.Name.LocalName)))
                widget.Children.Add(Read(child, solo, depth + 1));
        }

        return widget;
    }
}

/// <summary>Reading the parts of the file: by their names alone, whatever namespace it gives them.</summary>
internal static class QlcXml
{
    /// <summary>The elements of this name right under an element.</summary>
    public static IEnumerable<XElement> All(this XElement parent, string name)
    {
        return parent.Elements().Where(element => element.Name.LocalName == name);
    }

    /// <summary>The first element of this name right under an element; null when there is none.</summary>
    public static XElement? One(this XElement? parent, string name)
    {
        return parent?.Elements().FirstOrDefault(element => element.Name.LocalName == name);
    }

    /// <summary>The text of an element, without the spaces at its ends; empty for none.</summary>
    public static string Text(this XElement? element)
    {
        // The text right in it: the values of QLC+ have no elements inside, and this goes down nothing.
        return element is null ? "" : string.Concat(element.Nodes().OfType<XText>().Select(text => text.Value)).Trim();
    }

    /// <summary>The value of an attribute, without the spaces at its ends; empty for none.</summary>
    public static string Attr(this XElement element, string name)
    {
        return element.Attribute(name)?.Value.Trim() ?? "";
    }

    /// <summary>A number of 0 or more (an ID, an index), as QLC+ writes them.</summary>
    public static bool Number(string? text, out int number)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    public static int Int(string? text, int fallback)
    {
        return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) ? number : fallback;
    }

    public static double Real(string? text, double fallback)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && double.IsFinite(number)
            ? number
            : fallback;
    }

    /// <summary>A time in milliseconds; 0 for none.</summary>
    public static uint Time(string? text)
    {
        return uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out uint time) ? time : 0;
    }

    /// <summary>A DMX value, 0 to 255; a number beyond is cut to the range.</summary>
    public static byte Byte(string? text)
    {
        return (byte)Math.Clamp(Int(text, 0), 0, 255);
    }

    /// <summary>A color as QLC+ writes it, an ARGB number; null for "Default", 0 (no color) and anything else.</summary>
    public static uint? Color(string? text)
    {
        return uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out uint argb) && argb != 0 ? argb : null;
    }

    /// <summary>An ARGB color as "#rrggbb".</summary>
    public static string Hex(uint argb)
    {
        return "#" + (argb & 0xFFFFFF).ToString("x6", CultureInfo.InvariantCulture);
    }

    /// <summary>The levels of a fixture in a scene: "channel,value,channel,value".</summary>
    public static IEnumerable<QlcValue> Levels(int fixture, string text)
    {
        string[] parts = text.Split(',');
        for (int index = 0; index + 1 < parts.Length; index += 2)
        {
            if (Number(parts[index].Trim(), out int channel))
                yield return new QlcValue(fixture, channel, Byte(parts[index + 1].Trim()));
        }
    }

    /// <summary>The levels of a step of a sequence: "fixture:channel,value,...:fixture:channel,value,...".</summary>
    public static List<QlcValue> StepLevels(string text)
    {
        var values = new List<QlcValue>();
        string[] parts = text.Split(':');
        for (int index = 0; index + 1 < parts.Length; index += 2)
        {
            if (Number(parts[index].Trim(), out int fixture))
                values.AddRange(Levels(fixture, parts[index + 1]));
        }

        return values;
    }
}
