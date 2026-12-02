using System.Globalization;
using System.Xml;
using static DmxBox.Server.Import.ImportText;

namespace DmxBox.Server.Import;

/// <summary>
/// A kind of light that the page found in a fixture library for fixtures of a workspace of QLC+: the
/// maker, model and mode as the workspace names them, and the kind as the library has it.
/// </summary>
/// <param name="Manufacturer">The maker, as the workspace names it.</param>
/// <param name="Model">The model, as the workspace names it.</param>
/// <param name="Mode">The mode, as the workspace names it.</param>
/// <param name="Type">The kind of light: maker, model and mode as its file has them, its file, and its channels. Its number is not used.</param>
internal sealed record QlcKind(string Manufacturer, string Model, string Mode, FixtureType Type);

/// <summary>
/// Makes a Lumenet project out of a workspace of QLC+ (".qxw", see <see cref="QlcWorkspace"/>), and
/// says in a few sentences what became of it.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Every fixture becomes a light of the stage plan at its address, of the kind the page found
/// for it in QLC+'s fixture library (<see cref="QlcKind"/>); a pack of dimmers a light for each
/// channel, a panel of QLC+ a light of its cells. A fixture of a kind not found keeps its channels,
/// without a kind (X). The 2D monitor of QLC+ gives the places; without it the lights stand in rows.
/// Universe 1 of QLC+ is universe 1 here, up to 8.</item>
/// <item>The groups of fixtures become groups of lights.</item>
/// <item>The functions take memories and effects in the order the virtual console uses them, then in
/// the order of the file: a scene a memory with its look; a chaser and a sequence a memory with a
/// sequence, whose steps play the memories and effects of the functions they play (a step of a
/// sequence of QLC+ a memory of its own look, or one that has the same look already); a collection
/// of scenes a memory with them all, any other a sequence that brings its parts up together; an EFX
/// a movement; an RGB matrix the effect nearest to its pattern.</item>
/// <item>The chaser of the first cue list of the virtual console becomes the stack.</item>
/// <item>The virtual console becomes the console (see QlcImport.Console.cs), and the outputs to
/// Art-Net and sACN the project's outputs.</item>
/// </list>
/// </remarks>
internal static partial class QlcImport
{
    /// <summary>The name of the project when the file's name cannot be one.</summary>
    public const string FallbackName = "Imported show";

    // The stack stays on a step whose wait is 0; this is the shortest wait that goes on by itself.
    private const double ShortestWait = 0.1;

    // Times that count beats are played at 120 BPM: half a second a beat.
    private const double BeatSeconds = 0.5;

    // A speed for an effect whose function gives none (an endless one, as a plain color has).
    private const double CalmBpm = 30;

    /// <summary>Reads a workspace and makes a project of it.</summary>
    /// <param name="fileName">The name of the file. It names the project, and the report names it.</param>
    /// <param name="text">What the file holds.</param>
    /// <param name="kinds">The kinds of lights the page found for its fixtures; those not found are not in it.</param>
    /// <returns>The project, its name, and the report for the user.</returns>
    /// <exception cref="DeskException">The file is no workspace, or has nothing that could be imported.</exception>
    public static ImportedShow Read(string fileName, string text, IReadOnlyList<QlcKind>? kinds)
    {
        QlcWorkspace workspace;
        try
        {
            workspace = QlcWorkspace.Read(text);
        }
        catch (Exception e) when (e is XmlException or InvalidDataException)
        {
            throw new DeskException($"\"{fileName}\" cannot be read as a workspace of QLC+. {e.Message}");
        }

        if (workspace.Fixtures.Count == 0 && workspace.Functions.Count == 0)
            throw new DeskException($"\"{fileName}\" is a workspace of QLC+ without fixtures and functions: there is nothing to import.");

        // Scenes with the same levels share a memory only when the memories would not do for all of them.
        var builder = new Builder(workspace, fileName, kinds ?? [], share: false);
        ImportedShow show = builder.Build();
        return builder.RanOutOfMemories ? new Builder(workspace, fileName, kinds ?? [], share: true).Build() : show;
    }

    // Puts a project together, and notes on the way what the report has to tell.
    private sealed partial class Builder(QlcWorkspace workspace, string fileName, IReadOnlyList<QlcKind> kinds, bool share)
    {
        /// <summary>True when something was left out because no memory was left for it.</summary>
        public bool RanOutOfMemories { get; private set; }

        // The patch: the universes the lights need, and every fixture of the project by its number.
        private int _universes = 1;
        private int _channelCount = Desk.UniverseSize;
        private readonly Dictionary<int, QlcFixture> _fixtures = [];
        private readonly Dictionary<int, int> _firstChannel = [];   // fixture → its first channel, from 0
        private readonly Dictionary<int, List<int>> _lightsOf = [];  // fixture → its lights; a pack of dimmers one per head
        private readonly List<StageLight> _lights = [];
        private readonly List<FixtureType> _types = [];
        private readonly List<LightGroup> _groups = [];
        private readonly Dictionary<int, int> _groupOf = [];        // group of QLC+ → group of the plan
        private Dictionary<(string, string, string), QlcKind>? _kindsByName;
        private Dictionary<int, QlcFixtureGroup>? _groupsById;
        private string[] _channelNotes = [];
        private int _stageWidth = StagePlan.DefaultWidth;
        private int _stageDepth = StagePlan.DefaultDepth;

        // Memories and effects, and what each function became.
        private readonly byte[]?[] _looks = new byte[]?[Desk.MemoryCount];
        private readonly Sequence?[] _sequences = new Sequence?[Desk.MemoryCount];
        private readonly string[] _memoryNotes = Enumerable.Repeat("", Desk.MemoryCount).ToArray();
        private readonly Effect?[] _effects = new Effect?[Effect.MaxEffects];
        private int _memory;   // the next free memory, from 0
        private int _effect;   // the next free effect, from 0
        private readonly Dictionary<int, (string Kind, int Number)> _placed = [];
        private readonly HashSet<int> _tried = [];
        private readonly Dictionary<string, int> _memoryOfLook = new(StringComparer.Ordinal);
        private readonly HashSet<int> _sequenceMemories = [];

        // For the report.
        private int _typed;
        private int _dimmerPacks;
        private int _panels;
        private readonly SortedSet<string> _unknownKinds = new(StringComparer.OrdinalIgnoreCase);
        private int _beyondUniverses;
        private int _beyondLights;
        private int _beyondTypes;
        private int _beyondGroups;
        private int _lostValues;
        private bool _placedByMonitor;
        private int _scenes;
        private int _sharedScenes;
        private int _chasers;
        private int _sequenceCount;
        private int _stepLooks;
        private int _collections;
        private int _movements;
        private int _patterns;
        private readonly Dictionary<string, int> _noRoom = [];
        private readonly SortedDictionary<string, int> _unknownPatterns = new(StringComparer.OrdinalIgnoreCase);
        private readonly SortedDictionary<string, int> _otherFunctions = new(StringComparer.Ordinal);
        private int _nestedSteps;
        private int _lostSteps;
        private int _pressSteps;
        private int _cutSteps;
        private int _shortened;
        private int _beats;
        private int _roundShapes;
        private readonly List<string> _outputs = [];
        private readonly SortedSet<string> _otherOutputs = new(StringComparer.OrdinalIgnoreCase);
        private int _usbOutputs;
        private int _badOutputs;
        private QlcChaser? _stackChaser;
        private QlcWidget? _stackWidget;
        private string _stackList = "";
        private int _stackCues;
        private int _cutCues;

        public ImportedShow Build()
        {
            Patch();
            Group();
            _stackChaser = StackChaser();

            // The functions the console plays take the first memories and effects, in its order; then the rest, in the file's.
            foreach (int function in ConsoleFunctions())
                Place(function);
            if (_stackChaser is not null)
            {
                foreach (QlcStep step in _stackChaser.Steps.Where(step => step.Function >= 0))
                    Place(step.Function);
            }

            // The chaser of the stack takes a memory only when something else plays it.
            foreach (int function in workspace.Functions.Keys.Where(function => function != _stackChaser?.Id))
                Place(function);

            ProjectStep[] stack = _stackChaser is null ? [] : Stack(_stackChaser);
            ConsolePlan console = Console();
            OutputPlan[] outputs = Outputs();

            StagePlan stage = new StagePlan(_stageWidth, _stageDepth, [.. _lights]) { Types = [.. _types], Groups = [.. _groups] }.Checked();
            var content = new ProjectContent(_looks.Select(look => look is null ? null : Fitted(look)).ToArray(), _channelNotes, _memoryNotes, Desk.DefaultIndependents())
            {
                Universes = _universes,
                Sequences = _sequences,
                Effects = _effects,
                Stack = stack,
                Stage = stage,
                Console = console.Checked(),
                Outputs = outputs,
            };

            string name = ProjectName.Suggest(Path.GetFileNameWithoutExtension(fileName), FallbackName);
            return new ImportedShow(name, content, Report());
        }

        // A look made while the universes were not known yet, as long as the project's channels.
        private byte[] Fitted(byte[] look)
        {
            return look.Length == _channelCount ? look : look[.._channelCount];
        }

        // ------------------------------------------------------------------ fixtures and the stage

        // The fixtures become lights at their addresses: universe 1 of QLC+ (0 in its file) is 1 here.
        private void Patch()
        {
            var kindOf = new Dictionary<(string, string, string), FixtureType?>();
            int highest = 1;
            foreach (QlcFixture fixture in workspace.Fixtures)
            {
                if (fixture.Universe < 0 || fixture.Universe >= Desk.MaxUniverses || fixture.Address < 0
                    || fixture.Address >= Desk.UniverseSize || fixture.Channels > Desk.UniverseSize - fixture.Address)
                {
                    _beyondUniverses++;
                    continue;
                }

                _fixtures[fixture.Id] = fixture;
                _firstChannel[fixture.Id] = (fixture.Universe * Desk.UniverseSize) + fixture.Address;
                highest = Math.Max(highest, fixture.Universe + 1);
            }

            _universes = highest;
            _channelCount = _universes * Desk.UniverseSize;
            _channelNotes = Enumerable.Repeat("", _channelCount).ToArray();

            foreach (QlcFixture fixture in _fixtures.Values)
            {
                // A plan has as many lights as the channels of the most universes; fixtures beyond are left out.
                int lights = fixture.IsDimmers ? fixture.Channels : 1;
                if (_lights.Count + lights > StagePlan.MaxLights)
                {
                    _beyondLights++;
                    continue;
                }

                if (fixture.IsDimmers)
                {
                    AddDimmers(fixture);
                    continue;
                }

                if (fixture.IsPanel)
                {
                    AddPanel(fixture);
                    continue;
                }

                var key = (fixture.Manufacturer, fixture.Model, fixture.Mode);
                if (!kindOf.TryGetValue(key, out FixtureType? type))
                    kindOf[key] = type = TypeOf(fixture);

                if (type is null)
                {
                    _unknownKinds.Add(Tidy($"{fixture.Manufacturer} {fixture.Model}"));
                    AddLight(fixture, 0, fixture.Name, new string('X', fixture.Channels), null, fixture.Channels, null);
                    continue;
                }

                _typed++;
                AddLight(fixture, 0, fixture.Name, type.Codes, type.Id, fixture.Channels, type);
            }

            PlaceLights();
        }

        // The kind the page found for a fixture, numbered in the plan; null for none, one with another
        // number of channels (the library's file changed), or one more than the plan can have.
        private FixtureType? TypeOf(QlcFixture fixture)
        {
            _kindsByName ??= kinds
                .Where(kind => kind?.Type is not null)
                .GroupBy(kind => (kind.Manufacturer, kind.Model, kind.Mode))
                .ToDictionary(group => group.Key, group => group.First());
            _kindsByName.TryGetValue((fixture.Manufacturer, fixture.Model, fixture.Mode), out QlcKind? found);
            if (found is null || (found.Type.Channels?.Length ?? 0) != fixture.Channels)
                return null;

            if (_types.Count == StagePlan.MaxTypes)
            {
                _beyondTypes++;
                return null;
            }

            try
            {
                FixtureType type = (found.Type with { Id = _types.Count + 1 }).Checked($"The kind {fixture.Manufacturer} {fixture.Model}");
                _types.Add(type);
                return type;
            }
            catch (DeskException)
            {
                return null;   // what the page sent cannot be a kind: the fixture keeps its channels
            }
        }

        // A pack of dimmers: a light for each channel, each a dimmer.
        private void AddDimmers(QlcFixture fixture)
        {
            _dimmerPacks++;
            for (int head = 0; head < fixture.Channels; head++)
            {
                string name = fixture.Channels == 1 ? fixture.Name : string.Create(CultureInfo.InvariantCulture, $"{fixture.Name} {head + 1}");
                AddLight(fixture, head, name, "D", null, 1, null);
            }
        }

        // A panel of QLC+: its cells side by side, each of the colors its mode names, in that order;
        // a fine channel (16 bit) follows each color.
        private void AddPanel(QlcFixture fixture)
        {
            _panels++;
            string[] mode = fixture.Mode.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string colors = mode.Length > 0 && mode[0].All("RGBW".Contains) ? mode[0] : "RGB";
            bool fine = mode.Length > 1 && mode[1] == "16bit";
            string cell = fine ? string.Concat(colors.Select(color => $"{color}X")) : colors;
            string codes = string.Concat(Enumerable.Repeat(cell, Math.Max(fixture.Channels / cell.Length, 1)));
            codes = (codes + new string('X', fixture.Channels))[..fixture.Channels];
            int cells = Math.Max(fixture.Channels / cell.Length, 1);
            AddLight(fixture, 0, fixture.Name, codes, null, fixture.Channels, null, width: Math.Min(cells, StageLight.MaxSize));
        }

        private void AddLight(QlcFixture fixture, int head, string name, string codes, int? type, int channels, FixtureType? kind, int width = 1)
        {
            int first = _firstChannel[fixture.Id] + (fixture.IsDimmers ? head : 0);
            string lightName = Fit(name.Length > 0 ? name : $"{fixture.Manufacturer} {fixture.Model}", StageLight.MaxNameLength);
            var light = new StageLight(_lights.Count + 1, lightName, first + 1, codes, null, 0, 0, 0)
            {
                Type = type,
                Width = width,
                Shape = width > 1 ? StageLight.Square : StageLight.Round,
            };
            _lights.Add(light);
            if (!_lightsOf.TryGetValue(fixture.Id, out List<int>? lights))
                _lightsOf[fixture.Id] = lights = [];
            lights.Add(light.Id);

            // The note under each channel fader: the light, and what the channel does.
            for (int channel = 0; channel < channels; channel++)
            {
                _channelNotes[first + channel] = kind is not null ? NoteOf(lightName, kind.Channels[channel].Name)
                    : channels > 1 ? NoteOf(lightName, string.Create(CultureInfo.InvariantCulture, $"Ch {channel + 1}"))
                    : TwoLines(lightName);
            }
        }

        // The lights where the 2D monitor of QLC+ has them; without it, in rows. The monitor's meters are
        // scaled so that the stage is at least as wide as a new one and lights that stand apart there stand
        // about a square apart here; a light the monitor does not place (a head of a pack of dimmers) goes
        // to the free spot nearest to its fixture.
        private void PlaceLights()
        {
            QlcMonitor? monitor = workspace.Monitor;
            var wanted = new (double X, double Y)?[_lights.Count];
            var exact = new bool[_lights.Count];
            var gels = new string?[_lights.Count];
            if (monitor is not null)
            {
                foreach ((int fixture, List<int> lights) in _lightsOf)
                {
                    for (int head = 0; head < lights.Count; head++)
                    {
                        int index = lights[head] - 1;
                        if (monitor.Items.TryGetValue((fixture, head), out QlcPlace? place))
                            exact[index] = true;
                        else if (!monitor.Items.TryGetValue((fixture, 0), out place))
                            continue;

                        wanted[index] = (place.X, place.Y);
                        gels[index] = place.Gel?.ToLowerInvariant();
                    }
                }
            }

            if (monitor is null || !exact.Any(placed => placed))
            {
                InRows();
                return;
            }

            // The fixtures' spread, scaled: neighbours about a square apart and the whole at least 12
            // squares across, at most 60; a square around it, and the stage at least as large as a new one.
            _placedByMonitor = true;
            List<(double X, double Y)> points = [.. Enumerable.Range(0, _lights.Count).Where(index => exact[index]).Select(index => wanted[index]!.Value)];
            double left = points.Min(point => point.X), top = points.Min(point => point.Y);
            double spanX = points.Max(point => point.X) - left, spanY = points.Max(point => point.Y) - top;
            double span = Math.Max(Math.Max(spanX, spanY), 0.1);
            double scale = Math.Min(Math.Max(1.2 / MedianNearest(points), 12 / span), 60 / span);
            int widest = _lights.Max(light => light.Width);
            _stageWidth = Math.Clamp((int)Math.Ceiling((spanX * scale) + widest + 1), StagePlan.DefaultWidth, StagePlan.MaxSize);
            _stageDepth = Math.Clamp((int)Math.Ceiling((spanY * scale) + 2), StagePlan.DefaultDepth, StagePlan.MaxSize);
            double marginX = (_stageWidth - (spanX * scale)) / 2;
            double marginY = (_stageDepth - (spanY * scale)) / 2;
            (double X, double Y) Scaled((double X, double Y) point) => (marginX + ((point.X - left) * scale), marginY + ((point.Y - top) * scale));

            var room = new Room(_stageWidth, _stageDepth);
            for (int index = 0; index < _lights.Count; index++)
            {
                if (!exact[index])
                    continue;

                StageLight light = _lights[index];
                (double x, double y) = Scaled(wanted[index]!.Value);
                bool colorless = !light.Channels.Any("RGBWAU".Contains);
                light = light with
                {
                    X = Math.Clamp(x, -StagePlan.SideRoom + (light.Width / 2.0), _stageWidth + StagePlan.SideRoom - (light.Width / 2.0)),
                    Y = Math.Clamp(y, -StagePlan.BackRoom + 0.5, _stageDepth + StagePlan.FrontRoom - 0.5),
                    Color = colorless && gels[index] is { } gel && PlanText.IsColor(gel) ? gel : null,
                };
                _lights[index] = light;
                room.Take(light);
            }

            for (int index = 0; index < _lights.Count; index++)
            {
                if (exact[index])
                    continue;

                (double X, double Y) near = wanted[index] is { } fixture ? Scaled(fixture) : (_stageWidth / 2.0, _stageDepth / 2.0);
                (double x, double y) = room.Nearest(near, _lights[index].Width, _lights[index].Depth);
                _lights[index] = _lights[index] with { X = x, Y = y };
                room.Take(_lights[index]);
            }
        }

        // The middle of the distances from each point to its nearest other point, in meters; a meter for fewer than two points.
        private static double MedianNearest(List<(double X, double Y)> points)
        {
            if (points.Count < 2)
                return 1;

            List<double> nearest = [.. points.Select((point, index) => points
                .Where((_, other) => other != index)
                .Min(other => Math.Max(Math.Abs(other.X - point.X), Math.Abs(other.Y - point.Y))))
                .Order()];
            return Math.Max(nearest[nearest.Count / 2], 0.05);
        }

        // Lights in rows across the stage, from the back, a square apart; the stage grows until they fit.
        private void InRows()
        {
            if (_lights.Count == 0)
                return;

            int widest = _lights.Max(light => light.Width);
            for (int width = Math.Max(StagePlan.DefaultWidth, widest + 2); ; width += 4)
            {
                width = Math.Min(width, StagePlan.MaxSize);
                double x = 1, y = 1;
                var places = new List<(double X, double Y)>();
                foreach (StageLight light in _lights)
                {
                    if (x + light.Width > width - 1 && x > 1)
                    {
                        x = 1;
                        y += 2;
                    }

                    places.Add((x + (light.Width / 2.0), y + 0.5));
                    x += light.Width + 1;
                }

                double depth = y + 2;
                if (depth <= StagePlan.MaxSize || width == StagePlan.MaxSize)
                {
                    _stageWidth = width;
                    _stageDepth = Math.Clamp((int)Math.Ceiling(depth), StagePlan.DefaultDepth, StagePlan.MaxSize);
                    for (int index = 0; index < _lights.Count; index++)
                    {
                        double kept = Math.Min(places[index].Y, _stageDepth + StagePlan.FrontRoom - 0.5);
                        _lights[index] = _lights[index] with { X = places[index].X, Y = kept };
                    }

                    return;
                }
            }
        }

        // The plan in half squares, and which of them lights cover: to find a light a free place.
        private sealed class Room(int width, int depth)
        {
            private readonly bool[,] _taken = new bool[(width + (2 * StagePlan.SideRoom)) * 2, (depth + StagePlan.BackRoom + StagePlan.FrontRoom) * 2];

            public void Take(StageLight light)
            {
                (int left, int top) = Cell(light.X - (light.Width / 2.0), light.Y - (light.Depth / 2.0));
                for (int x = Math.Max(left, 0); x < Math.Min(left + (light.Width * 2), _taken.GetLength(0)); x++)
                {
                    for (int y = Math.Max(top, 0); y < Math.Min(top + (light.Depth * 2), _taken.GetLength(1)); y++)
                        _taken[x, y] = true;
                }
            }

            // The middle of the free place nearest to a point for a light of this size; the point itself when there is none.
            public (double X, double Y) Nearest((double X, double Y) point, int across, int deep)
            {
                point = (Math.Clamp(point.X, -StagePlan.SideRoom, width + StagePlan.SideRoom), Math.Clamp(point.Y, -StagePlan.BackRoom, depth + StagePlan.FrontRoom));
                (int wantX, int wantY) = Cell(point.X - (across / 2.0), point.Y - (deep / 2.0));
                int columns = _taken.GetLength(0) - (across * 2);
                int rows = _taken.GetLength(1) - (deep * 2);
                for (int ring = 0; ring <= Math.Max(columns, rows) + ((across + deep) * 2); ring++)
                {
                    (int X, int Y)? best = null;
                    double nearest = double.MaxValue;
                    for (int x = Math.Max(wantX - ring, 0); x <= Math.Min(wantX + ring, columns); x++)
                    {
                        for (int y = Math.Max(wantY - ring, 0); y <= Math.Min(wantY + ring, rows); y++)
                        {
                            bool onRing = Math.Max(Math.Abs(x - wantX), Math.Abs(y - wantY)) == ring;
                            double distance = Math.Pow(x - wantX, 2) + Math.Pow(y - wantY, 2);
                            if (onRing && distance < nearest && Free(x, y, across * 2, deep * 2))
                            {
                                best = (x, y);
                                nearest = distance;
                            }
                        }
                    }

                    if (best is { } cell)
                        return (((cell.X - (StagePlan.SideRoom * 2)) / 2.0) + (across / 2.0), ((cell.Y - (StagePlan.BackRoom * 2)) / 2.0) + (deep / 2.0));
                }

                return point;
            }

            private bool Free(int left, int top, int across, int deep)
            {
                for (int x = left; x < left + across; x++)
                {
                    for (int y = top; y < top + deep; y++)
                    {
                        if (_taken[x, y])
                            return false;
                    }
                }

                return true;
            }

            private static (int X, int Y) Cell(double x, double y)
            {
                return ((int)Math.Round((x + StagePlan.SideRoom) * 2), (int)Math.Round((y + StagePlan.BackRoom) * 2));
            }
        }

        // The groups of fixtures become groups of lights, as many as the plan can have.
        private void Group()
        {
            foreach (QlcFixtureGroup group in workspace.Groups)
            {
                int[] lights = [.. LightsOfHeads(group.Heads)];
                if (lights.Length == 0)
                    continue;

                if (_groups.Count == StagePlan.MaxGroups)
                {
                    _beyondGroups++;
                    continue;
                }

                string name = Fit(group.Name.Length > 0 ? group.Name : $"Group {_groups.Count + 1}", LightGroup.MaxNameLength);
                var made = new LightGroup(_groups.Count + 1, name, lights);
                _groups.Add(made);
                _groupOf[group.Id] = made.Id;
            }
        }

        // The lights of heads of fixtures, each once: a pack of dimmers has a light per head, any other fixture one.
        private IEnumerable<int> LightsOfHeads(IEnumerable<(int Fixture, int Head)> heads)
        {
            var seen = new HashSet<int>();
            foreach ((int fixture, int head) in heads)
            {
                if (!_lightsOf.TryGetValue(fixture, out List<int>? lights))
                    continue;

                int light = lights[Math.Clamp(head, 0, lights.Count - 1)];
                if (seen.Add(light))
                    yield return light;
            }
        }

        // The lights of fixtures, each once.
        private int[] LightsOfFixtures(IEnumerable<int> fixtures)
        {
            return [.. LightsOfHeads(fixtures.Select(fixture => (fixture, 0)))];
        }

        // ------------------------------------------------------------------ functions

        // What a function became: a memory or an effect, made when first asked for. Null when it can
        // become nothing here, or nothing was left for it.
        private (string Kind, int Number)? Place(int id)
        {
            if (_placed.TryGetValue(id, out (string, int) done))
                return done;
            if (!_tried.Add(id) || !workspace.Functions.TryGetValue(id, out QlcFunction? function))
                return null;

            (string Kind, int Number)? made = function switch
            {
                QlcScene scene => Scene(scene),
                QlcChaser chaser => Chaser(chaser),
                QlcCollection collection => Collection(collection),
                QlcEfx efx => Movement(efx),
                QlcMatrix matrix => Pattern(matrix),
                _ => Other(function),
            };
            if (made is { } placed)
                _placed[id] = placed;

            return made;
        }

        // A scene: a memory with its look. A scene with the look of a memory made already shares it.
        private (string, int)? Scene(QlcScene scene)
        {
            if (!share && _memory == Desk.MemoryCount)
            {
                RanOutOfMemories = true;
                NoRoom(scene);
                return null;
            }

            byte[] look = LookOf(scene.Values);
            string key = Convert.ToBase64String(look);
            if (share && _memoryOfLook.TryGetValue(key, out int same))
            {
                _sharedScenes++;
                return (Step.Memory, same);
            }

            if (Reserve(TwoLines(scene.Name), scene) is not { } memory)
                return null;

            _looks[memory - 1] = look;
            _memoryOfLook[key] = memory;
            _scenes++;
            return (Step.Memory, memory);
        }

        // A chaser or a sequence: a memory that holds a sequence. Its steps play what the functions of
        // the chaser became; a step of a sequence of QLC+ plays a memory of its own look.
        private (string, int)? Chaser(QlcChaser chaser)
        {
            if (Reserve(TwoLines(chaser.Name), chaser) is not { } memory)
                return null;

            _sequenceMemories.Add(memory);
            _placed[chaser.Id] = (Step.Memory, memory);   // a step that plays the chaser itself finds it
            if (chaser.IsSequence)
                _sequenceCount++;
            else
                _chasers++;

            var steps = new List<Step>();
            (IEnumerable<int> kept, int cut) = Kept(chaser, Sequence.MaxSteps);
            _cutSteps += cut;
            foreach (int index in kept)
            {
                QlcStep step = chaser.Steps[index];
                (string Kind, int Number)? target = chaser.IsSequence ? LookMemory(step.Values, chaser.Name, index + 1) : Place(step.Function);
                if (target is not { } played)
                {
                    _lostSteps++;
                    continue;
                }

                if (played.Kind == Step.Memory && _sequenceMemories.Contains(played.Number))
                {
                    _nestedSteps++;   // a sequence does not play a sequence
                    continue;
                }

                (double up, double? wait, double down) = Times(chaser, step);
                if (wait is null)
                    _pressSteps++;
                steps.Add(new Step(played.Kind, played.Number, Desk.MaxLevel, up, Shortened(wait ?? Step.MaxSeconds), down).Checked());
            }

            _sequences[memory - 1] = Ordered(chaser, steps);
            return (Step.Memory, memory);
        }

        // The steps of a chaser that can be kept, by their index in the file: the first ones, or the last ones
        // of a chaser that runs backward; and how many are left out.
        private static (IEnumerable<int> Kept, int Cut) Kept(QlcChaser chaser, int most)
        {
            int count = chaser.Steps.Count;
            if (count <= most)
                return (Enumerable.Range(0, count), 0);

            return (chaser.Backward ? Enumerable.Range(count - most, most) : Enumerable.Range(0, most), count - most);
        }

        // The steps in the chaser's direction and order: backward reversed, ping-pong there and back.
        private Sequence Ordered(QlcFunction chaser, List<Step> steps)
        {
            if (chaser.Backward)
                steps.Reverse();
            if (chaser.RunOrder == "PingPong" && steps.Count > 2)
                steps.AddRange(steps.Skip(1).Take(steps.Count - 2).Reverse());

            if (steps.Count > Sequence.MaxSteps)
            {
                _cutSteps += steps.Count - Sequence.MaxSteps;
                steps.RemoveRange(Sequence.MaxSteps, steps.Count - Sequence.MaxSteps);
            }

            return new Sequence(Loop: chaser.RunOrder != "SingleShot", [.. steps]) { Random = chaser.RunOrder == "Random" };
        }

        // The times of a step in seconds, by the speed modes of its chaser: up, wait (null for one
        // that waits for a press) and down.
        private (double Up, double? Wait, double Down) Times(QlcChaser chaser, QlcStep step)
        {
            workspace.Functions.TryGetValue(step.Function, out QlcFunction? played);
            uint fadeIn = chaser.FadeInMode switch
            {
                "Common" => chaser.FadeIn,
                "PerStep" => step.FadeIn,
                _ => played?.FadeIn ?? step.FadeIn,
            };
            uint fadeOut = chaser.FadeOutMode switch
            {
                "Common" => chaser.FadeOut,
                "PerStep" => step.FadeOut,
                _ => played?.FadeOut ?? step.FadeOut,
            };
            uint duration = chaser.DurationMode switch
            {
                "Common" => chaser.Duration,
                "PerStep" => step.Duration,
                _ => played?.Duration ?? step.Duration,
            };

            double up = Seconds(fadeIn, chaser.Beats) ?? 0;
            double down = Seconds(fadeOut, chaser.Beats) ?? 0;
            double? whole = Seconds(duration, chaser.Beats);
            return (Shortened(up), whole is { } length ? Math.Max(length - up, 0) : null, Shortened(down));
        }

        // Milliseconds (or thousandths of a beat) as seconds; null for a time without end.
        private double? Seconds(uint time, bool beats)
        {
            if (time >= QlcWorkspace.Infinite)
                return null;
            if (beats)
                _beats++;

            return beats ? time / 1000.0 * BeatSeconds : time / 1000.0;
        }

        private double Shortened(double seconds)
        {
            if (seconds <= Step.MaxSeconds)
                return seconds;

            _shortened++;
            return Step.MaxSeconds;
        }

        // The memory with this look: one that has it already, or a new one; null when none is left.
        private (string, int)? LookMemory(IReadOnlyList<QlcValue> values, string sequence, int step)
        {
            byte[] look = LookOf(values);
            string key = Convert.ToBase64String(look);
            if (_memoryOfLook.TryGetValue(key, out int memory))
                return (Step.Memory, memory);

            if (Reserve(NoteOf(sequence, string.Create(CultureInfo.InvariantCulture, $"Step {step}")), null) is not { } made)
                return null;

            _looks[made - 1] = look;
            _memoryOfLook[key] = made;
            _stepLooks++;
            return (Step.Memory, made);
        }

        // A collection: a memory with the looks of all its scenes, or, with other parts, a sequence that
        // brings all of them up at once and keeps them up.
        private (string, int)? Collection(QlcCollection collection)
        {
            List<QlcFunction> parts = [.. collection.Functions.Distinct()
                .Select(id => workspace.Functions.GetValueOrDefault(id))
                .OfType<QlcFunction>()];
            if (parts.Count > Sequence.MaxSteps)
            {
                _cutSteps += parts.Count - Sequence.MaxSteps;
                parts.RemoveRange(Sequence.MaxSteps, parts.Count - Sequence.MaxSteps);
            }
            if (parts.Count == 0)
                return null;

            if (parts.All(part => part is QlcScene))
            {
                if (Reserve(TwoLines(collection.Name), collection) is not { } memory)
                    return null;

                byte[] look = new byte[Desk.MaxChannels];
                foreach (QlcScene scene in parts.Cast<QlcScene>())
                {
                    byte[] own = LookOf(scene.Values, counted: false);
                    for (int channel = 0; channel < look.Length; channel++)
                        look[channel] = Math.Max(look[channel], own[channel]);
                }

                _looks[memory - 1] = look;
                _memoryOfLook.TryAdd(Convert.ToBase64String(look), memory);
                _collections++;
                return (Step.Memory, memory);
            }

            if (Reserve(TwoLines(collection.Name), collection) is not { } holder)
                return null;

            _sequenceMemories.Add(holder);
            _placed[collection.Id] = (Step.Memory, holder);
            var steps = new List<Step>();
            foreach (QlcFunction part in parts)
            {
                if (Place(part.Id) is not { } played)
                {
                    _lostSteps++;
                    continue;
                }

                if (played.Kind == Step.Memory && _sequenceMemories.Contains(played.Number))
                {
                    _nestedSteps++;
                    continue;
                }

                steps.Add(new Step(played.Kind, played.Number, Desk.MaxLevel, 0, 0, 0) { Add = steps.Count > 0 }.Checked());
            }

            _sequences[holder - 1] = new Sequence(Loop: false, [.. steps.Take(Sequence.MaxSteps)]);
            _collections++;
            return (Step.Memory, holder);
        }

        // An EFX: a movement of the heads it moves. One that moves dimmers or colors only becomes a
        // wave of their intensity or a rainbow.
        private (string, int)? Movement(QlcEfx efx)
        {
            if (_effect == Effect.MaxEffects)
            {
                NoRoom(efx);
                return null;
            }

            int[] lights = LightsOfFixtures(efx.Fixtures.Select(fixture => fixture.Fixture));
            bool moves = efx.Fixtures.Count == 0 || efx.Fixtures.Any(fixture => fixture.Mode == "Position");
            string kind;
            string shape;
            int size = Percent(Math.Max(efx.Width, efx.Height), 127);
            int angle = 0, rotation = 0, width = 100, height = 100;
            if (!moves)
            {
                bool colors = efx.Fixtures.All(fixture => fixture.Mode == "RGB");
                (kind, shape) = colors ? (Effect.ColorKind, "rainbow") : (Effect.IntensityKind, "sine");
                size = 100;
            }
            else
            {
                kind = Effect.MovementKind;
                (shape, angle, rotation) = ShapeOf(efx);
                if (shape is "circle" or "square" or "lissajous")
                {
                    // As wide and as high as the EFX, the bigger of the two being the size.
                    int bigger = Math.Max(1, Math.Max(efx.Width, efx.Height));
                    (width, height) = (Percent(efx.Width, bigger), Percent(efx.Height, bigger));
                }
            }

            Effect? effect = NewEffect(efx, kind, shape, plain => plain with
            {
                Lights = lights,
                Size = size,
                Angle = angle,
                Rotation = rotation,
                Width = width,
                Height = height,
                PanSwings = shape == "lissajous" ? Math.Clamp(efx.XFrequency, 1, Effect.MaxSwings) : plain.PanSwings,
                TiltSwings = shape == "lissajous" ? Math.Clamp(efx.YFrequency, 1, Effect.MaxSwings) : plain.TiltSwings,
                Spread = efx.Propagation is "Serial" or "Asymmetric" ? 100 : 0,
                CenterPan = moves && !efx.Relative ? Math.Round(efx.XOffset / 255.0 * 100, 1) : null,
                CenterTilt = moves && !efx.Relative ? Math.Round(efx.YOffset / 255.0 * 100, 1) : null,
            });
            if (effect is null)
                return null;

            _movements++;
            return (Step.EffectTarget, effect.Number);
        }

        // The shape of Lumenet nearest to an EFX's, the angle of a line and the rotation of the others.
        private (string Shape, int Angle, int Rotation) ShapeOf(QlcEfx efx)
        {
            int turned = ((efx.Rotation % 360) + 360) % 360;
            switch (efx.Algorithm)
            {
                case "Line" or "Line2" when efx.Height == 0:
                case "Circle" when efx.Height == 0:
                    return ("pan", 0, turned);
                case "Line" or "Line2" when efx.Width == 0:
                case "Circle" when efx.Width == 0:
                    return ("tilt", 0, turned);
                case "Line" or "Line2":
                    double angle = (Math.Atan2(efx.Height, efx.Width) * 180 / Math.PI) + efx.Rotation;
                    return ("line", (((int)Math.Round(angle) % 360) + 360) % 360, 0);
                case "Eight":
                    return ("eight", 0, turned);
                case "Circle":
                    return ("circle", 0, turned);
                case "Square" or "SquareChoppy" or "SquareTrue":
                    return ("square", 0, turned);
                case "Diamond":
                    return ("square", 0, (turned + 45) % 360);   // a square on its corner
                case "Lissajous":
                    return ("lissajous", 0, turned);
                default:
                    _roundShapes++;   // a leaf
                    return ("circle", 0, turned);
            }
        }

        // An RGB matrix: the effect nearest to its pattern, on its group; null for a pattern that has none.
        private (string, int)? Pattern(QlcMatrix matrix)
        {
            if (PatternOf(matrix) is not { } pattern)
            {
                string name = matrix.AlgorithmType == "Script" && matrix.Algorithm.Length > 0 ? matrix.Algorithm : matrix.AlgorithmType;
                _unknownPatterns[name.Length > 0 ? name : "?"] = _unknownPatterns.GetValueOrDefault(name.Length > 0 ? name : "?") + 1;
                return null;
            }

            if (_effect == Effect.MaxEffects)
            {
                NoRoom(matrix);
                return null;
            }

            _groupsById ??= workspace.Groups.GroupBy(each => each.Id).ToDictionary(each => each.Key, each => each.First());
            int? group = matrix.Group is int id && _groupOf.TryGetValue(id, out int found) ? found : null;
            int[] lights = group is null && matrix.Group is int lost && _groupsById.TryGetValue(lost, out QlcFixtureGroup? whole)
                ? [.. LightsOfHeads(whole.Heads)]
                : [];
            string[] colors = [.. matrix.Colors.Take(Effect.MaxColors).Select(QlcXml.Hex)];
            Effect? effect = NewEffect(matrix, pattern.Kind, pattern.Shape, plain => plain with
            {
                Group = group,
                Lights = lights,
                Colors = colors,
                Duty = pattern.Duty,
                Spread = pattern.Kind == Effect.PixelKind ? plain.Spread : 100,
                Angle = pattern.Angle,
            });
            if (effect is null)
                return null;

            _patterns++;
            return (Step.EffectTarget, effect.Number);
        }

        // Of the patterns of QLC+ (its scripts, and the plain color), the effect that looks most like it.
        private static (string Kind, string Shape, int Duty, int Angle)? PatternOf(QlcMatrix matrix)
        {
            bool rgb = matrix.ControlMode == "RGB";
            if (matrix.AlgorithmType == "Plain")
                return rgb ? (Effect.ColorKind, "fade", 50, 0) : null;
            if (matrix.AlgorithmType != "Script")
                return null;   // text, an image, sound

            string script = matrix.Algorithm.ToLowerInvariant();
            if (script is "strobe" or "blinder")
                return (Effect.IntensityKind, "pulse", 20, 0);
            if (!rgb)
                return (Effect.IntensityKind, "sine", 50, 0);

            return script switch
            {
                "fill" or "fill unfill" or "fill from center" or "fill unfill from center" or "marquee" or "even/odd"
                    or "alternate" or "opposite" or "onebyone" or "one by one" => (Effect.ColorKind, "chase", 50, 0),
                "waves" or "sine wave" or "sinewave" or "waving stripes" or "circles" or "circular" => (Effect.PixelKind, "ripple", 50, 0),
                "plasma" or "plasma (colors)" => (Effect.PixelKind, "plasma", 50, 0),
                "gradient" => (Effect.PixelKind, "gradient", 50, 0),
                "rainbow" => (Effect.PixelKind, "rainbow", 50, 0),
                "stripes" or "stripes from center" or "lines" or "squares" or "squares from center" or "random column"
                    or "random fill column" or "random fill row" => (Effect.PixelKind, "bars", 50, 0),
                "vertical fall" => (Effect.PixelKind, "rain", 50, 90),
                "noise" or "random single" or "random fill single" or "random pixel per row" or "random pixel per row multicolor"
                    or "snow or bubbles" or "starfield" or "balls" or "balls (colors)" or "fireworks" or "flying objects" => (Effect.PixelKind, "sparkle", 50, 0),
                _ => null,
            };
        }

        // A new effect for a function, its name, speed and fades from it; null when no effect is left.
        private Effect? NewEffect(QlcFunction function, string kind, string shape, Func<Effect, Effect> made)
        {
            if (_effect == Effect.MaxEffects)
            {
                NoRoom(function);
                return null;
            }

            double? round = Seconds(function.Duration, function.Beats);
            double speed = round is > 0 ? Math.Clamp(60 / round.Value, Effect.MinSpeed, Effect.MaxSpeed) : CalmBpm;
            var effect = new Effect(_effect + 1, Fit(function.Name.Length > 0 ? function.Name : $"Effect {_effect + 1}", Effect.MaxNameLength), kind, shape)
            {
                Speed = Math.Round(speed, 1),
                Direction = function.Backward ? Effect.Back : Effect.Forward,
                FadeIn = Math.Min(Seconds(function.FadeIn, function.Beats) ?? 0, Effect.MaxFade),
                FadeOut = Math.Min(Seconds(function.FadeOut, function.Beats) ?? 0, Effect.MaxFade),
            };
            effect = made(effect).Checked();
            _effects[_effect++] = effect;
            return effect;
        }

        // A function that has no place here: a show, a script, a sound, a video.
        private (string, int)? Other(QlcFunction function)
        {
            string type = function.Type.Length > 0 ? function.Type : "?";
            _otherFunctions[type] = _otherFunctions.GetValueOrDefault(type) + 1;
            return null;
        }

        // The next free memory, with its note; null when none is left.
        private int? Reserve(string note, QlcFunction? function)
        {
            if (_memory == Desk.MemoryCount)
            {
                RanOutOfMemories = true;
                if (function is not null)
                    NoRoom(function);
                else
                    _lostSteps++;
                return null;
            }

            _memoryNotes[_memory] = note;
            return ++_memory;
        }

        private void NoRoom(QlcFunction function)
        {
            _noRoom[function.Type] = _noRoom.GetValueOrDefault(function.Type) + 1;
        }

        // The levels of a scene or a step on the channels of the project, through the patch. Levels of
        // fixtures left out are counted for the report, unless they were counted before.
        private byte[] LookOf(IEnumerable<QlcValue> values, bool counted = true)
        {
            var look = new byte[Desk.MaxChannels];
            foreach (QlcValue value in values)
            {
                if (_fixtures.TryGetValue(value.Fixture, out QlcFixture? fixture) && value.Channel < fixture.Channels)
                    look[_firstChannel[value.Fixture] + value.Channel] = value.Value;
                else if (value.Value > 0 && counted)
                    _lostValues++;
            }

            return look;
        }

        private static int Percent(int value, int whole)
        {
            return Math.Clamp((int)Math.Round(value * 100.0 / whole), 0, 100);
        }

        // ------------------------------------------------------------------ the stack

        // The chaser of the first cue list of the virtual console, in the order of its pages.
        private QlcChaser? StackChaser()
        {
            foreach (QlcWidget widget in workspace.ConsolePages.SelectMany(Leaves))
            {
                if (widget.Kind == "CueList" && widget.Function is int id && workspace.Functions.GetValueOrDefault(id) is QlcChaser chaser)
                {
                    _stackList = widget.Caption;
                    _stackWidget = widget;
                    return chaser;
                }
            }

            return null;
        }

        // The cues of the stack: a cue for each step of the chaser. A step that waits for a press waits
        // for GO; one with a time of its own goes on after it.
        private ProjectStep[] Stack(QlcChaser chaser)
        {
            var cues = new List<Step>();
            (IEnumerable<int> kept, int cut) = Kept(chaser, Desk.MaxStackSteps);
            _cutCues = cut;
            foreach (int index in kept)
            {
                QlcStep step = chaser.Steps[index];
                (string Kind, int Number)? target = chaser.IsSequence ? LookMemory(step.Values, chaser.Name, index + 1) : Place(step.Function);
                if (target is not { } played)
                {
                    _lostSteps++;
                    continue;
                }

                (double up, double? wait, double down) = Times(chaser, step);
                double follow = wait is > 0 ? Math.Max(Shortened(wait.Value), ShortestWait) : 0;
                cues.Add(new Step(played.Kind, played.Number, Desk.MaxLevel, up, follow, down).Checked());
            }

            if (chaser.Backward)
                cues.Reverse();

            _stackCues = cues.Count;
            return [.. cues.Select((cue, index) => new ProjectStep(new CueNumber(index + 1, 0), cue))];
        }

        // ------------------------------------------------------------------ outputs

        // The outputs to Art-Net and sACN of the universes the project has; a DMX USB interface is not
        // said by its port in the file, so it is only told.
        private OutputPlan[] Outputs()
        {
            var plans = new Dictionary<(string Kind, string Target), List<OutputPort>>();
            var priorities = new Dictionary<(string, string), int>();
            foreach (QlcUniverse universe in workspace.Universes.Where(universe => universe.Id >= 0 && universe.Id < _universes))
            {
                foreach (QlcOutput output in universe.Outputs)
                {
                    switch (output.Plugin)
                    {
                        case "ArtNet":
                        {
                            string target = Ip(output.Parameters.GetValueOrDefault("outputIP")) ?? OutputPlan.Broadcast;
                            int address = QlcXml.Int(output.Parameters.GetValueOrDefault("outputUni"), universe.Id);
                            Add((OutputPlan.ArtNet, target), new OutputPort(universe.Id + 1, address));
                            break;
                        }

                        case "E1.31":
                        {
                            bool unicast = output.Parameters.GetValueOrDefault("outputMode") is "Unicast" or "unicast";
                            string target = unicast ? Ip(output.Parameters.GetValueOrDefault("outputIP")) ?? OutputPlan.Multicast : OutputPlan.Multicast;
                            int address = QlcXml.Int(output.Parameters.GetValueOrDefault("outputUni"), universe.Id + 1);
                            Add((OutputPlan.Sacn, target), new OutputPort(universe.Id + 1, address));
                            priorities.TryAdd((OutputPlan.Sacn, target), QlcXml.Int(output.Parameters.GetValueOrDefault("outputPriority"), OutputPlan.DefaultPriority));
                            break;
                        }

                        case "DMX USB":
                            _usbOutputs++;
                            break;
                        case "Loopback" or "":
                            break;
                        default:
                            _otherOutputs.Add(output.Plugin);
                            break;
                    }
                }
            }

            var outputs = new List<OutputPlan>();
            foreach (((string kind, string target), List<OutputPort> ports) in plans)
            {
                try
                {
                    var plan = new OutputPlan(kind, target, [.. ports.Take(OutputPlan.MaxPorts)])
                    {
                        Priority = priorities.GetValueOrDefault((kind, target), OutputPlan.DefaultPriority),
                    };
                    plan = plan.Checked("An output");
                    outputs.Add(plan);
                    _outputs.Add(Said(plan));
                }
                catch (DeskException)
                {
                    _badOutputs++;
                }
            }

            return [.. outputs.Take(OutputPlan.MaxOutputs)];

            void Add((string, string) key, OutputPort port)
            {
                if (!plans.TryGetValue(key, out List<OutputPort>? ports))
                    plans[key] = ports = [];
                if (ports.All(other => other.Address != port.Address))
                    ports.Add(port);
            }
        }

        // An IPv4 address that one node or receiver has; null for none, and for a broadcast.
        private static string? Ip(string? text)
        {
            return OutputPlan.IPv4Of(text) is { } ip && !text!.EndsWith(".255", StringComparison.Ordinal) ? ip.ToString() : null;
        }

        // "Art-Net to 192.168.1.50 (universes 1 and 2)".
        private static string Said(OutputPlan plan)
        {
            string kind = plan.Kind == OutputPlan.ArtNet ? "Art-Net" : "sACN";
            string target = plan.Target switch
            {
                OutputPlan.Broadcast => " as a broadcast",
                OutputPlan.Multicast => " by multicast",
                _ => " to " + plan.Target,
            };
            var universes = plan.Ports.Select(port => port.Universe.ToString(CultureInfo.InvariantCulture)).Distinct().ToList();
            return $"{kind}{target} ({(universes.Count == 1 ? "universe" : "universes")} {Join(universes)})";
        }

        // ------------------------------------------------------------------ the report

        private string[] Report()
        {
            var report = new List<string>();
            int Count(string type) => workspace.Functions.Values.Count(function => function.Type == type);

            var held = new List<string>();
            if (workspace.Fixtures.Count > 0)
                held.Add(Counted(workspace.Fixtures.Count, "fixture"));
            foreach ((string type, string one, string many) in FunctionNames)
            {
                if (Count(type) is > 0 and int count)
                    held.Add(Counted(count, one, many));
            }

            int widgets = workspace.ConsolePages.SelectMany(Leaves).Count();
            if (widgets > 0)
                held.Add($"a virtual console of {Counted(widgets, "widget")}");
            string creator = workspace.Creator.Replace("Q Light Controller Plus", "QLC+", StringComparison.Ordinal);
            report.Add($"{fileName}{(creator.Length > 0 ? ", from " + creator : "")}: {Join(held)}.");

            TellStage(report);
            TellFunctions(report);
            TellStackAndConsole(report);
            TellOutputs(report);
            report.Add("Nothing is saved yet: Save keeps the project.");
            return [.. report];
        }

        private static readonly (string Type, string One, string Many)[] FunctionNames =
        [
            (QlcFunction.Scene, "scene", "scenes"),
            (QlcFunction.Chaser, "chaser", "chasers"),
            (QlcFunction.Sequence, "sequence", "sequences"),
            (QlcFunction.Collection, "collection", "collections"),
            (QlcFunction.Efx, "EFX", "EFX"),
            (QlcFunction.Matrix, "RGB matrix", "RGB matrices"),
            (QlcFunction.Show, "show", "shows"),
            (QlcFunction.Audio, "audio function", "audio functions"),
            (QlcFunction.Script, "script", "scripts"),
            (QlcFunction.Video, "video", "videos"),
        ];

        private static string Plural(string type, int count)
        {
            (string Type, string One, string Many) named = FunctionNames.FirstOrDefault(entry => entry.Type == type);
            return named.Type is null ? Counted(count, type, type) : Counted(count, named.One, named.Many);
        }

        private void TellStage(List<string> report)
        {
            if (_lights.Count == 0)
            {
                report.Add($"The workspace has no fixtures in universes 1 to {Desk.MaxUniverses}, so the stage is empty.");
            }
            else
            {
                string places = _placedByMonitor ? "where QLC+'s 2D monitor has them" : "in rows";
                report.Add($"The stage has {Counted(_lights.Count, "light")} at the addresses of the fixtures, {places}.");
                var kindsSaid = new List<string>();
                if (_typed > 0)
                {
                    // A kind from a fixture file the user added has its file after "qxf:", one of the library after "qlcplus:".
                    int fromFiles = _types.Count(type => type.Source.StartsWith("qxf:", StringComparison.Ordinal));
                    var from = new List<string>();
                    if (_types.Count > fromFiles)
                        from.Add($"{Counted(_types.Count - fromFiles, "kind")} from QLC+'s fixture library");
                    if (fromFiles > 0)
                        from.Add($"{Counted(fromFiles, "kind")} from the fixture files added");
                    kindsSaid.Add($"{Join(from)} ({Counted(_typed, "fixture")})");
                }

                if (_dimmerPacks > 0)
                    kindsSaid.Add($"{Counted(_dimmerPacks, "pack")} of dimmers, a light for each channel");
                if (_panels > 0)
                    kindsSaid.Add($"{Counted(_panels, "RGB panel")} of QLC+");
                if (kindsSaid.Count > 0)
                    report.Add($"Lights: {Join(kindsSaid)}.");
                if (_unknownKinds.Count > 0)
                {
                    report.Add($"Kinds of lights that were not found in the library: {Quoted(_unknownKinds)}. Those lights have their " +
                               "channels without a kind (X) and show no light on the stage: give them their kind on the Stage page (Edit, then " +
                               "From the fixture library), or import the workspace again with their .qxf files.");
                }
            }

            if (_groups.Count > 0)
                report.Add(_groups.Count == 1 ? "The group of fixtures is a group of lights." : $"The {Counted(_groups.Count, "group")} of fixtures are groups of lights.");
            if (_universes > 1)
                report.Add(string.Create(CultureInfo.InvariantCulture, $"The fixtures are in universes up to {_universes}, so the project has {_universes} universes."));
            if (_beyondUniverses > 0)
                report.Add($"Left out, as Lumenet has universes 1 to {Desk.MaxUniverses}: {Counted(_beyondUniverses, "fixture")}.");
            if (_beyondLights > 0)
                report.Add($"Left out, as a stage has {StagePlan.MaxLights} lights at most: {Counted(_beyondLights, "fixture")}.");
            if (_beyondTypes > 0)
                report.Add($"Fixtures beyond the {StagePlan.MaxTypes} kinds a stage can have: {_beyondTypes}. They have channels without a kind.");
            if (_beyondGroups > 0)
                report.Add($"Left out, as a stage has {StagePlan.MaxGroups} groups: {Counted(_beyondGroups, "group")}.");
            if (workspace.ChannelGroups > 0)
                report.Add($"Left out: {Counted(workspace.ChannelGroups, "group")} of channels; Lumenet has groups of lights.");
        }

        private void TellFunctions(List<string> report)
        {
            var memories = new List<string>();
            if (_scenes > 0)
                memories.Add(Counted(_scenes, "scene"));
            if (_chasers > 0)
                memories.Add(Counted(_chasers, "chaser"));
            if (_sequenceCount > 0)
                memories.Add(Counted(_sequenceCount, "sequence"));
            if (_stepLooks > 0)
                memories.Add($"{Counted(_stepLooks, "look")} of steps of sequences");
            if (_collections > 0)
                memories.Add(Counted(_collections, "collection"));
            if (_memory > 0)
            {
                report.Add($"{(_memory == 1 ? "Memory 1 holds" : $"Memories {Run(1, _memory)} hold")} {Join(memories)}, first what the virtual console plays. The note under " +
                           "a memory has the name; a chaser, a sequence and a collection of more than scenes are sequences.");
            }

            var effects = new List<string>();
            if (_movements > 0)
                effects.Add($"{Counted(_movements, "EFX", "EFX")}");
            if (_patterns > 0)
                effects.Add($"{Counted(_patterns, "RGB matrix", "RGB matrices")} as the nearest color or pixel effect");
            if (_effect > 0)
                report.Add($"{(_effect == 1 ? "Effect 1 is" : $"Effects {Run(1, _effect)} are")} {Join(effects)}.");
            if (_roundShapes > 0)
                report.Add($"EFX of a shape Lumenet does not have (a leaf): {_roundShapes}. They are circles.");
            if (_sharedScenes > 0)
                report.Add($"Scenes with the same levels as a scene before them: {_sharedScenes}. As the memories do not do for all scenes, they play that scene's memory.");
            if (_unknownPatterns.Count > 0)
            {
                string named = Join([.. _unknownPatterns.Select(entry => $"{entry.Key} ({entry.Value})")]);
                report.Add($"Left out, as Lumenet has no effect like them: RGB matrices of {named}.");
            }

            if (_noRoom.Count > 0)
            {
                string named = Join([.. _noRoom.Select(entry => Plural(entry.Key, entry.Value))]);
                report.Add($"Left out, as Lumenet has {Desk.MemoryCount} memories and {Effect.MaxEffects} effects: {named}.");
            }

            if (_otherFunctions.Count > 0)
            {
                string named = Join([.. _otherFunctions.Select(entry => Plural(entry.Key, entry.Value))]);
                report.Add($"Left out, as Lumenet has nothing like them: {named}.");
            }

            if (_nestedSteps > 0)
                report.Add($"Steps that play a chaser or a sequence: {_nestedSteps}. They are left out: a sequence does not play a sequence.");
            if (_lostSteps > 0)
                report.Add($"Steps that play something left out: {_lostSteps}. They are left out too.");
            if (_pressSteps > 0)
                report.Add(string.Create(CultureInfo.InvariantCulture, $"Steps of chasers that wait for a press: {_pressSteps}. In a sequence they wait {Step.MaxSeconds} seconds."));
            if (_cutSteps > 0)
                report.Add($"Steps beyond the {Sequence.MaxSteps} a sequence can have: {_cutSteps}. They are left out.");
            if (_shortened > 0)
                report.Add(string.Create(CultureInfo.InvariantCulture, $"Times above {Step.MaxSeconds} seconds: {_shortened}. They are cut to {Step.MaxSeconds} seconds."));
            if (_beats > 0)
                report.Add("Times that count beats are timed at 120 BPM.");
            if (_lostValues > 0)
                report.Add($"Levels of fixtures that are left out: {_lostValues}.");
        }

        private void TellStackAndConsole(List<string> report)
        {
            if (_stackChaser is not null)
            {
                string list = _stackList.Length > 0 ? $"\"{_stackList}\"" : "of the virtual console";
                report.Add($"The stack has {Counted(_stackCues, "cue")}, the steps of the chaser \"{_stackChaser.Name}\" of the cue list {list}. " +
                           "A step that waits for a press waits for GO.");
                if (_cutCues > 0)
                    report.Add($"Steps beyond the {Desk.MaxStackSteps} cues the stack can have: {_cutCues}. They are left out.");
            }

            TellConsole(report);
        }

        private void TellOutputs(List<string> report)
        {
            if (_outputs.Count > 0)
                report.Add($"Outputs: {Join(_outputs)}. They send once the project is open.");
            if (_usbOutputs > 0)
            {
                report.Add($"Outputs to a DMX USB interface: {_usbOutputs}. The workspace does not say its port: " +
                           "add it in Settings, Outputs.");
            }

            if (_otherOutputs.Count > 0)
                report.Add($"Left out: the outputs by {Join([.. _otherOutputs])}.");
            if (_badOutputs > 0)
                report.Add($"Outputs that could not be read: {_badOutputs}.");
        }

        // Every widget of a frame and the frames in it, without the frames themselves.
        private static IEnumerable<QlcWidget> Leaves(QlcWidget frame)
        {
            foreach (QlcWidget child in frame.Children)
            {
                if (child.Kind is "Frame" or "SoloFrame")
                {
                    foreach (QlcWidget inner in Leaves(child))
                        yield return inner;
                }
                else
                {
                    yield return child;
                }
            }
        }
    }
}
