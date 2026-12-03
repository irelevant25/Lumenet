using System.Globalization;

namespace DmxBox.Server.Effects;

/// <summary>
/// An effect: a shape the desk works out anew for every frame, on lights of the stage plan,
/// instead of steps that are stored. It moves heads (a circle, a figure 8), lets lights rise and
/// fall (a sine, a pulse), changes their color (a rainbow, a chase) or paints a pattern over the
/// cells of lights by where they are on the plan (bars, a ripple). How it mixes with the rest of
/// the desk is in Desk.Effects.cs; what each shape does is in <see cref="EffectEngine"/>.
/// </summary>
/// <remarks>
/// An effect belongs to the project and is stored there; what it does while it plays (whether it
/// runs, its level, its live speed) belongs to its playback, see <see cref="EffectPlayback"/>.
/// Public only because <see cref="IDeskClient"/> has to be.
/// </remarks>
/// <param name="Number">Its number, 1 to <see cref="MaxEffects"/>, by which keys, steps and the outside name it.</param>
/// <param name="Name">What its owner calls it, up to <see cref="MaxNameLength"/> characters.</param>
/// <param name="Kind"><see cref="MovementKind"/>, <see cref="IntensityKind"/>, <see cref="ColorKind"/> or <see cref="PixelKind"/>.</param>
/// <param name="Shape">One of the <see cref="Shapes"/> of its kind, like "circle".</param>
public sealed record Effect(int Number, string Name, string Kind, string Shape)
{
    /// <summary>
    /// The most effects a project can have. A page shows as many as its settings say (64 at first).
    /// Up to version 13 of the project files there were 64.
    /// </summary>
    public const int MaxEffects = 512;

    /// <summary>The longest name an effect can have.</summary>
    public const int MaxNameLength = 24;

    /// <summary>Moves heads: their pan and tilt.</summary>
    public const string MovementKind = "movement";

    /// <summary>Lets lights rise and fall.</summary>
    public const string IntensityKind = "intensity";

    /// <summary>Changes the color of lights.</summary>
    public const string ColorKind = "color";

    /// <summary>Paints a pattern over the cells of lights, by where they are on the plan.</summary>
    public const string PixelKind = "pixel";

    /// <summary>The way through the lights, or the turn of a shape, as it is.</summary>
    public const string Forward = "forward";

    /// <summary>The way through the lights, or the turn of a shape, the other way round.</summary>
    public const string Back = "back";

    /// <summary>The lights in the order of their addresses.</summary>
    public const string ByAddress = "address";

    /// <summary>The lights from the left of the stage to its right.</summary>
    public const string LeftToRight = "left";

    /// <summary>The lights from the middle of the selection outwards.</summary>
    public const string FromCenter = "center";

    /// <summary>The lights in an order chosen at random, the same every time (see <see cref="Seed"/>).</summary>
    public const string RandomOrder = "random";

    /// <summary>
    /// Mixes as its kind does (see Desk.Effects.cs): an intensity the higher wins, a color or a
    /// pattern takes over the color, a movement takes over the axes it uses.
    /// </summary>
    public const string UsualBlend = "";

    /// <summary>Adds its light to what is under it (a movement: its way to where the head is taken already).</summary>
    public const string AddBlend = "add";

    /// <summary>Lets through only as much of what is under it as it gives itself: white keeps it, black takes it out.</summary>
    public const string MaskBlend = "mask";

    /// <summary>Takes its light away from what is under it.</summary>
    public const string SubtractBlend = "subtract";

    /// <summary>Runs round and round.</summary>
    public const string Loop = "loop";

    /// <summary>Runs there and back: a cycle forward, the next one backward.</summary>
    public const string Bounce = "bounce";

    /// <summary>The most times an effect can run before it stays at its end.</summary>
    public const int MaxTimes = 999;

    /// <summary>The fewest and the most points a movement drawn point by point can have.</summary>
    public const int MinPoints = 3;

    /// <summary>The most points a movement drawn point by point can have.</summary>
    public const int MaxPoints = 32;

    /// <summary>The most times the pan or the tilt of a Lissajous figure swings in a cycle.</summary>
    public const int MaxSwings = 9;

    /// <summary>The most layers an effect can have besides itself: four in all.</summary>
    public const int MaxLayers = 3;

    /// <summary>The slowest and the fastest a layer can run, as a share of its effect's speed.</summary>
    public const double MinSpeedFactor = 0.25;

    /// <summary>The fastest a layer can run, as a share of its effect's speed.</summary>
    public const double MaxSpeedFactor = 4;

    /// <summary>What of the sound an effect can follow: nothing, how loud it is, its lows, middles or highs, or its beat.</summary>
    public static readonly string[] Followed = ["", "level", "bass", "mid", "treble", "beat"];

    /// <summary>What the sound an effect follows changes: how much of it there is, its size or its spread.</summary>
    public static readonly string[] Changed = ["level", "size", "spread"];

    /// <summary>The slowest an effect can run: half a cycle a minute.</summary>
    public const double MinSpeed = 0.5;

    /// <summary>The fastest an effect can run: ten cycles a second.</summary>
    public const double MaxSpeed = 600;

    /// <summary>The longest fade in or out, in seconds, as for the times of a step.</summary>
    public const double MaxFade = Step.MaxSeconds;

    /// <summary>The most colors a chase, a fade or a pattern can have.</summary>
    public const int MaxColors = 8;

    /// <summary>The most lights a block can have.</summary>
    public const int MaxBlocks = 64;

    /// <summary>The most wings an effect can have.</summary>
    public const int MaxWings = 8;

    /// <summary>The shapes of each kind.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Shapes = new Dictionary<string, string[]>
    {
        [MovementKind] = ["circle", "eight", "pan", "tilt", "line", "random", "square", "triangle", "lissajous", "drawn"],
        [IntensityKind] = ["sine", "rampup", "rampdown", "pulse", "random", "triangle", "steps", "smooth"],
        [ColorKind] = ["rainbow", "chase", "fade"],
        [PixelKind] = ["gradient", "ripple", "plasma", "rainbow", "bars", "sparkle", "wipe", "checker", "spiral", "fire", "rain"],
    };

    /// <summary>The shapes of each kind that came with Effects 2 (version 15 of the project files).</summary>
    internal static readonly IReadOnlyDictionary<string, string[]> NewerShapes = new Dictionary<string, string[]>
    {
        [MovementKind] = ["square", "triangle", "lissajous", "drawn"],
        [IntensityKind] = ["triangle", "steps", "smooth"],
        [PixelKind] = ["wipe", "checker", "spiral", "fire", "rain"],
    };

    /// <summary>
    /// The group of the stage plan it works on, by its <see cref="LightGroup.Id"/>; null when it
    /// works on <see cref="Lights"/>. A group that is gone gives the effect no lights.
    /// </summary>
    public int? Group { get; init; }

    /// <summary>
    /// The lights of the stage plan it works on, by their <see cref="StageLight.Id"/>, when it has
    /// no <see cref="Group"/>. A light that is gone is passed over.
    /// </summary>
    public int[] Lights { get; init; } = [];

    /// <summary>How fast it runs: cycles a minute (BPM), <see cref="MinSpeed"/> to <see cref="MaxSpeed"/>.</summary>
    public double Speed { get; init; } = 30;

    /// <summary>
    /// 0 to 100 per cent. A movement: how big the shape is, as a share of each head's range. An
    /// intensity: how deep the wave goes (100 from dark to full, 20 from 80 % to full). A color: how
    /// deep the colors are (100 full colors, 0 white). A pixel pattern: how big it is, as a share of
    /// the lights it covers.
    /// </summary>
    public int Size { get; init; } = 100;

    /// <summary>0 to 100 per cent: 0 all lights together, 100 spread evenly over the lights. Not used by pixel patterns.</summary>
    public int Spread { get; init; } = 100;

    /// <summary><see cref="Forward"/> or <see cref="Back"/>.</summary>
    public string Direction { get; init; } = Forward;

    /// <summary><see cref="ByAddress"/>, <see cref="LeftToRight"/>, <see cref="FromCenter"/> or <see cref="RandomOrder"/>.</summary>
    public string Order { get; init; } = ByAddress;

    /// <summary>How many lights next to each other in the order move as one, 1 to <see cref="MaxBlocks"/>.</summary>
    public int Blocks { get; init; } = 1;

    /// <summary>Into how many parts the lights are split, every second one mirrored, 1 to <see cref="MaxWings"/>.</summary>
    public int Wings { get; init; } = 1;

    /// <summary>Seconds its key takes to bring it in.</summary>
    public double FadeIn { get; init; }

    /// <summary>Seconds its key takes to take it out.</summary>
    public double FadeOut { get; init; }

    /// <summary>A pulse: how long it is on, 1 to 99 per cent of a cycle. Bars: how wide they are.</summary>
    public int Duty { get; init; } = 50;

    /// <summary>
    /// The colors of a chase or a fade, and of a pattern (the first for the light, the second for
    /// what lies under it), like "#ff2000"; at most <see cref="MaxColors"/>. Empty for the usual ones.
    /// </summary>
    public string[] Colors { get; init; } = [];

    /// <summary>A movement around a center of its own: its pan, 0 to 100 per cent of the range; null to move around where the head points.</summary>
    public double? CenterPan { get; init; }

    /// <summary>The tilt of the center, 0 to 100 per cent; null with <see cref="CenterPan"/>.</summary>
    public double? CenterTilt { get; init; }

    /// <summary>The angle of a line, and the way a gradient, bars or a rainbow run over the plan, in degrees: 0 to the right, 90 to the front.</summary>
    public int Angle { get; init; }

    /// <summary>Where a ripple starts, in squares from the left of the stage; null for the middle of its lights.</summary>
    public double? PointX { get; init; }

    /// <summary>Where a ripple starts, in squares from the back of the stage; null with <see cref="PointX"/>.</summary>
    public double? PointY { get; init; }

    /// <summary>Chooses a random order and the random shapes; the same seed gives the same every time.</summary>
    public int Seed { get; init; }

    /// <summary>
    /// How it mixes with what is under it: <see cref="UsualBlend"/> as its kind does, or
    /// <see cref="AddBlend"/>, <see cref="MaskBlend"/> or <see cref="SubtractBlend"/>, which act on
    /// top of the rest of the desk and of the effects that mix as usual. A movement mixes as usual
    /// or adds.
    /// </summary>
    public string Blend { get; init; } = UsualBlend;

    /// <summary>A movement: how wide its shape is, 0 to 100 per cent of its size.</summary>
    public int Width { get; init; } = 100;

    /// <summary>A movement: how high its shape is, 0 to 100 per cent of its size.</summary>
    public int Height { get; init; } = 100;

    /// <summary>A movement: how far its shape is turned, clockwise as the preview shows it, 0 to 359 degrees.</summary>
    public int Rotation { get; init; }

    /// <summary>A Lissajous figure: how many times the pan swings in a cycle, 1 to <see cref="MaxSwings"/>.</summary>
    public int PanSwings { get; init; } = 3;

    /// <summary>A Lissajous figure: how many times the tilt swings in a cycle, 1 to <see cref="MaxSwings"/>.</summary>
    public int TiltSwings { get; init; } = 2;

    /// <summary>
    /// A movement drawn point by point: its points, pan and tilt in turn, each -50 to 50 per cent
    /// of its size from its middle (the tilt down); <see cref="MinPoints"/> to <see cref="MaxPoints"/>
    /// of them. The head goes round them at an even pace.
    /// </summary>
    public double[] Points { get; init; } = [];

    /// <summary>A movement drawn point by point: a smooth curve through its points instead of straight lines.</summary>
    public bool Smooth { get; init; }

    /// <summary><see cref="Loop"/>, or <see cref="Bounce"/> there and back.</summary>
    public string Run { get; init; } = Loop;

    /// <summary>How many cycles it runs before it stays at its end, 1 to <see cref="MaxTimes"/>; 0 for ever.</summary>
    public int Times { get; init; }

    /// <summary>Where in its cycle it starts, 0 to 99 per cent.</summary>
    public int Offset { get; init; }

    /// <summary>
    /// An intensity: what its wave moves, the brightness ("") or one of <see cref="EffectAttributes.All"/>
    /// (a zoom, a gobo, the strobe), between <see cref="Low"/> and <see cref="High"/> of that channel.
    /// </summary>
    public string Attribute { get; init; } = EffectAttributes.Brightness;

    /// <summary>An intensity on an attribute: where the bottom of its wave puts the channel, 0 to 100 per cent.</summary>
    public int Low { get; init; }

    /// <summary>An intensity on an attribute: where the top of its wave puts the channel, 0 to 100 per cent.</summary>
    public int High { get; init; } = 100;

    /// <summary>
    /// The layers it has besides itself, up to <see cref="MaxLayers"/>: each an effect of its own kind
    /// and shape on lights of its own, played with it, by its key and fader, at its speed times the
    /// layer's <see cref="SpeedFactor"/>, after it in its order (a layer that masks masks what is under
    /// it). A layer has no number, name, speed, fades, runs, times or layers of its own: its effect's count.
    /// </summary>
    public Effect[] Layers { get; init; } = [];

    /// <summary>A layer: how fast it runs as a share of its effect's speed, <see cref="MinSpeedFactor"/> to <see cref="MaxSpeedFactor"/>; 1 for the effect itself.</summary>
    public double SpeedFactor { get; init; } = 1;

    /// <summary>
    /// What of the sound it follows (one of <see cref="Followed"/>), heard at <see cref="Input"/>: ""
    /// for nothing. The sound changes what <see cref="Changes"/> says, as much as <see cref="Depth"/> says.
    /// </summary>
    public string Follows { get; init; } = "";

    /// <summary>
    /// The sound input it hears, as a console's Sound to light names it: empty for the PC's default
    /// recording device, "output:" and a name for what the PC plays on an output.
    /// </summary>
    public string Input { get; init; } = "";

    /// <summary>What the sound it follows changes: "level", "size" or "spread" (one of <see cref="Changed"/>).</summary>
    public string Changes { get; init; } = "level";

    /// <summary>How much the sound changes it, 0 to 100 per cent: 100 from nothing at silence to all of it at the loudest.</summary>
    public int Depth { get; init; } = 100;

    /// <summary>
    /// True for a layer that is switched off: it stays in its effect as it is, but gives nothing while the
    /// effect plays. The effect itself, its first layer, can be off as well while it has other layers;
    /// an effect alone is never off (it is not played instead).
    /// </summary>
    public bool Disabled { get; init; }

    /// <summary>True for an effect that moves heads.</summary>
    internal bool IsMovement => Kind == MovementKind;

    /// <summary>True for an effect that paints a pattern over the cells of lights.</summary>
    internal bool IsPixel => Kind == PixelKind;

    /// <summary>True when it runs through the lights the other way round.</summary>
    internal bool Backwards => Direction == Back;

    /// <summary>True when it mixes as its kind does, not by adding, masking or subtracting.</summary>
    internal bool MixesAsUsual => Blend == UsualBlend;

    /// <summary>
    /// True when it uses something that came with Effects 2: a project with such an effect says
    /// version 15, which an older program refuses rather than playing it wrong.
    /// </summary>
    internal bool IsNewer => !MixesAsUsual
        || (NewerShapes.TryGetValue(Kind, out string[]? newer) && newer.Contains(Shape))
        || Width != 100 || Height != 100 || Rotation != 0 || Run != Loop || Times != 0 || Offset != 0
        || IsAttribute || Layers.Length > 0 || Follows != "";

    /// <summary>The effect itself and its layers, in their order.</summary>
    internal IEnumerable<Effect> AllLayers => [this, .. Layers];

    /// <summary>
    /// True when a layer of it (or the effect itself) is switched off: a project with such an effect says
    /// version 16, which an older program refuses rather than playing the layer.
    /// </summary>
    internal bool HasLayerOff => AllLayers.Any(layer => layer.Disabled);

    /// <summary>True for an intensity that moves an attribute (a zoom, the strobe), not the brightness.</summary>
    internal bool IsAttribute => Kind == IntensityKind && Attribute != EffectAttributes.Brightness;

    /// <summary>True when it runs there and back.</summary>
    internal bool Bounces => Run == Bounce;

    /// <summary>The effect as the desk keeps it: every part checked, texts trimmed, numbers rounded.</summary>
    /// <returns>An effect the desk can keep.</returns>
    /// <exception cref="DeskException">Something about it cannot be used. The message says what.</exception>
    internal Effect Checked() => CheckedAs(parent: null, layer: 0);

    // The effect, or with a parent the layer of that effect, as the desk keeps it.
    private Effect CheckedAs(Effect? parent, int layer)
    {
        if (Number < 1 || Number > MaxEffects)
            throw new DeskException($"An effect has a number from 1 to {MaxEffects}, not {Number}.");

        string where = parent is null ? $"Effect {Number}" : $"Effect {Number}, layer {layer + 1},";
        string kind = (Kind ?? "").Trim().ToLowerInvariant();
        if (!Shapes.TryGetValue(kind, out string[]? shapes))
            throw new DeskException($"{where} is a movement, an intensity, a color or a pixel effect, not \"{Kind}\".");

        string shape = (Shape ?? "").Trim().ToLowerInvariant();
        if (!shapes.Contains(shape))
            throw new DeskException($"{where}: a {kind} effect has no shape \"{Shape}\". It can be {string.Join(", ", shapes)}.");

        if (Group is < 1)
            throw new DeskException($"{where} needs a group of the stage plan, not {Group}.");

        int[] lights = Lights ?? [];
        if (lights.Length > StagePlan.MaxLights)
            throw new DeskException($"{where} has {lights.Length} lights; there can be {StagePlan.MaxLights}.");
        if (lights.Any(light => light < 1))
            throw new DeskException($"{where} names a light that is not on the stage plan.");

        if (!(Speed >= MinSpeed && Speed <= MaxSpeed))
            throw new DeskException(FormattableString.Invariant($"{where}: the speed must be from {MinSpeed} to {MaxSpeed} BPM, not {Speed}."));

        RequirePercent(Size, where, "size");
        RequirePercent(Spread, where, "spread");
        if (Duty < 1 || Duty > 99)
            throw new DeskException($"{where}: the duty must be from 1 to 99 per cent, not {Duty}.");

        string direction = (Direction ?? Forward).Trim().ToLowerInvariant();
        if (direction is not (Forward or Back))
            throw new DeskException($"{where} goes forward or back, not \"{Direction}\".");

        string order = (Order ?? ByAddress).Trim().ToLowerInvariant();
        if (order is not (ByAddress or LeftToRight or FromCenter or RandomOrder))
            throw new DeskException($"{where} takes its lights by address, from the left, from the center or at random, not \"{Order}\".");

        if (Blocks < 1 || Blocks > MaxBlocks)
            throw new DeskException($"{where}: a block has 1 to {MaxBlocks} lights, not {Blocks}.");
        if (Wings < 1 || Wings > MaxWings)
            throw new DeskException($"{where} has 1 to {MaxWings} wings, not {Wings}.");

        string[] colors = [.. (Colors ?? []).Select(color => (color ?? "").Trim().ToLowerInvariant())];
        if (colors.Length > MaxColors)
            throw new DeskException($"{where} has {colors.Length} colors; there can be {MaxColors}.");
        if (colors.FirstOrDefault(color => !PlanText.IsColor(color)) is { } bad)
            throw new DeskException($"{where}: \"{bad}\" is no color like #ff2000.");

        if (CenterPan.HasValue != CenterTilt.HasValue)
            throw new DeskException($"{where}: a center has a pan and a tilt.");
        if (CenterPan is double pan && !(pan >= 0 && pan <= 100) || CenterTilt is double tilt && !(tilt >= 0 && tilt <= 100))
            throw new DeskException($"{where}: the center's pan and tilt go from 0 to 100 per cent.");

        if (PointX.HasValue != PointY.HasValue)
            throw new DeskException($"{where}: the point a ripple starts from has a place across and from the back.");
        if (PointX is double x && !(Math.Abs(x) <= 1000) || PointY is double y && !(Math.Abs(y) <= 1000))
            throw new DeskException($"{where}: the point a ripple starts from is not on the plan.");

        RequirePercent(Width, where, "width");
        RequirePercent(Height, where, "height");
        if (PanSwings < 1 || PanSwings > MaxSwings || TiltSwings < 1 || TiltSwings > MaxSwings)
            throw new DeskException($"{where}: a Lissajous figure swings 1 to {MaxSwings} times each way in a cycle.");

        double[] points = Points ?? [];
        if (points.Length % 2 != 0)
            throw new DeskException($"{where}: every point of a drawn movement has a pan and a tilt.");
        if (points.Any(part => !(part >= -50 && part <= 50)))
            throw new DeskException($"{where}: the points of a drawn movement lie from -50 to 50 per cent.");
        if (points.Length > MaxPoints * 2)
            throw new DeskException($"{where} has {points.Length / 2} points; a drawn movement can have {MaxPoints}.");
        if (kind == MovementKind && shape == "drawn" && points.Length < MinPoints * 2)
            throw new DeskException($"{where}: a drawn movement needs at least {MinPoints} points.");

        string run = (Run ?? Loop).Trim().ToLowerInvariant();
        if (run is not (Loop or Bounce))
            throw new DeskException($"{where} runs in a loop or there and back, not \"{Run}\".");
        if (Times < 0 || Times > MaxTimes)
            throw new DeskException($"{where} runs 1 to {MaxTimes} times, or 0 for ever, not {Times}.");
        if (Offset < 0 || Offset > 99)
            throw new DeskException($"{where} starts 0 to 99 per cent into its cycle, not {Offset}.");

        string attribute = (Attribute ?? EffectAttributes.Brightness).Trim().ToLowerInvariant();
        if (attribute is "brightness" or "dimmer")
            attribute = EffectAttributes.Brightness;
        if (attribute != EffectAttributes.Brightness && (kind != IntensityKind || !EffectAttributes.All.Contains(attribute)))
            throw new DeskException($"{where}: an intensity moves the brightness or {string.Join(", ", EffectAttributes.All)}, not \"{Attribute}\".");

        RequirePercent(Low, where, "lowest");
        RequirePercent(High, where, "highest");

        // A movement, and an intensity on an attribute, take over what they move or add to it.
        bool takesOver = kind == MovementKind || attribute != EffectAttributes.Brightness;
        string blend = (Blend ?? UsualBlend).Trim().ToLowerInvariant();
        if (blend is "usual" or "normal")
            blend = UsualBlend;
        if (takesOver ? blend is not (UsualBlend or AddBlend) : blend is not (UsualBlend or AddBlend or MaskBlend or SubtractBlend))
        {
            throw new DeskException(takesOver
                ? $"{where}: a movement, or an intensity on an attribute, mixes as usual or adds, not \"{Blend}\"."
                : $"{where} mixes as usual, adds, masks or subtracts, not \"{Blend}\".");
        }

        string follows = (Follows ?? "").Trim().ToLowerInvariant();
        if (!Followed.Contains(follows))
            throw new DeskException($"{where} follows the level, the bass, the middles, the highs or the beat of the sound, or nothing, not \"{Follows}\".");
        string changes = (Changes ?? "level").Trim().ToLowerInvariant();
        if (!Changed.Contains(changes))
            throw new DeskException($"{where}: the sound changes its level, its size or its spread, not \"{Changes}\".");
        RequirePercent(Depth, where, "depth");
        string input = (Input ?? "").Trim();
        if (input.Length > 200 || input.Any(char.IsControl))
            throw new DeskException($"{where} names a sound input that cannot be.");

        Effect[] layers = Layers ?? [];
        if (parent is not null)
        {
            if (layers.Length > 0)
                throw new DeskException($"{where} has layers of its own; only an effect has layers.");
            if (!(SpeedFactor >= MinSpeedFactor && SpeedFactor <= MaxSpeedFactor))
                throw new DeskException(FormattableString.Invariant($"{where} runs at {MinSpeedFactor} to {MaxSpeedFactor} times its effect's speed, not {SpeedFactor}."));
        }
        else if (layers.Length > MaxLayers)
        {
            throw new DeskException($"{where} has {layers.Length} layers besides itself; there can be {MaxLayers}.");
        }

        Effect[] keptLayers = parent is null
            ? [.. layers.Select((each, index) => (each ?? throw new DeskException($"{where}: layer {index + 2} is missing.")) with { Number = Number, Speed = Speed })
                .Select((each, index) => each.CheckedAs(this, index + 1))]
            : [];

        return this with
        {
            // A layer has no name, speed, fades, runs or times of its own: its effect's count.
            Name = parent is null ? PlanText.Checked(Name, MaxNameLength, where, "a name") : "",
            Speed = Math.Round(Speed, 1),
            FadeIn = parent is null ? Seconds(FadeIn, where, "fade in") : 0,
            FadeOut = parent is null ? Seconds(FadeOut, where, "fade out") : 0,
            Run = parent is null ? run : Loop,
            Times = parent is null ? Times : 0,
            SpeedFactor = parent is null ? 1 : Math.Round(SpeedFactor, 2),
            Layers = keptLayers,

            // the effect itself is off only while it has other layers: alone it would give nothing at all
            Disabled = Disabled && (parent is not null || keptLayers.Length > 0),
            Follows = follows,
            Changes = changes,
            Input = input,
            Kind = kind,
            Shape = shape,
            Lights = [.. lights.Distinct()],
            Direction = direction,
            Order = order,
            Colors = colors,
            CenterPan = CenterPan is double centerPan ? Math.Round(centerPan, 1) : null,
            CenterTilt = CenterTilt is double centerTilt ? Math.Round(centerTilt, 1) : null,
            Angle = ((Angle % 360) + 360) % 360,
            PointX = PointX is double pointX ? Math.Round(pointX, 2) : null,
            PointY = PointY is double pointY ? Math.Round(pointY, 2) : null,
            Blend = blend,
            Rotation = ((Rotation % 360) + 360) % 360,
            Points = [.. points.Select(part => Math.Round(part, 1))],
            Attribute = attribute,
        };
    }

    /// <summary>True when the other effect is the same in every part.</summary>
    internal bool SameAs(Effect other)
    {
        // The arrays are compared by their content; the rest as a record compares itself.
        int[] noLights = Array.Empty<int>();
        string[] noColors = Array.Empty<string>();
        double[] noPoints = Array.Empty<double>();
        Effect[] noLayers = Array.Empty<Effect>();
        return this with { Lights = noLights, Colors = noColors, Points = noPoints, Layers = noLayers }
                == other with { Lights = noLights, Colors = noColors, Points = noPoints, Layers = noLayers }
            && Lights.SequenceEqual(other.Lights) && Colors.SequenceEqual(other.Colors) && Points.SequenceEqual(other.Points)
            && Layers.Length == other.Layers.Length && Layers.Zip(other.Layers).All(pair => pair.First.SameAs(pair.Second));
    }

    private static void RequirePercent(int value, string where, string what)
    {
        if (value < 0 || value > 100)
            throw new DeskException($"{where}: the {what} must be from 0 to 100 per cent, not {value}.");
    }

    private static double Seconds(double time, string where, string which)
    {
        // "Not a number" fails both comparisons, so it is refused as well.
        if (!(time >= 0 && time <= MaxFade))
            throw new DeskException(string.Create(CultureInfo.InvariantCulture, $"{where}: the {which} time must be from 0 to {MaxFade} seconds."));

        return Math.Round(time, 1);
    }
}
