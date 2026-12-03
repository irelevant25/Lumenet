namespace DmxBox.Server.Effects;

/// <summary>
/// What the shapes of the effects give at a moment: plain functions of the effect, the place of a
/// light in its run and the time, counted in cycles of the effect. The desk mixes what they give
/// with the rest (Desk.Effects.cs); the preview of the Effects view samples them.
/// </summary>
/// <remarks>
/// Every random shape takes its numbers from <see cref="Random01"/>, a function of the effect's
/// seed, the light and the cycle: so every output that asks at the same moment gets the same
/// light, and a shape comes back the same when it is played again.
/// </remarks>
internal static class EffectEngine
{
    /// <summary>A color: red, green and blue, each 0 to 1.</summary>
    internal readonly record struct Rgb(double R, double G, double B)
    {
        public static Rgb White { get; } = new(1, 1, 1);

        public static Rgb Black { get; } = new(0, 0, 0);

        /// <summary>"#ff2000" as a color.</summary>
        public static Rgb Of(string hex)
        {
            (double red, double green, double blue) = FixtureLooks.RgbOf(hex);
            return new Rgb(red / 255, green / 255, blue / 255);
        }

        /// <summary>The color as red, green and blue from 0 to 255, as the mixing of the fixtures takes it.</summary>
        public (double R, double G, double B) Scaled => (R * 255, G * 255, B * 255);

        /// <summary>The color as "#ff2000".</summary>
        public string Hex => $"#{Byte(R):x2}{Byte(G):x2}{Byte(B):x2}";

        public Rgb Times(double factor) => new(R * factor, G * factor, B * factor);

        private static int Byte(double part) => (int)Math.Round(Math.Clamp(part, 0, 1) * 255, MidpointRounding.AwayFromZero);
    }

    /// <summary>The colors of a chase or a fade that names none: red and blue.</summary>
    private static readonly Rgb[] TwoColors = [new(1, 0, 0), new(0, 0, 1)];

    /// <summary>
    /// The time of one light in the effect, in cycles: the effect's own time, the other way round
    /// for an effect that goes back, behind by its place in the run times the spread.
    /// </summary>
    /// <param name="cycles">How many cycles the effect has run.</param>
    /// <param name="place">The light's place in the run, 0 to below 1.</param>
    /// <param name="spread">0 to 1: 0 all lights together, 1 spread evenly over one cycle.</param>
    /// <param name="backwards">True for an effect that goes back.</param>
    public static double PhaseOf(double cycles, double place, double spread, bool backwards)
    {
        return (backwards ? -cycles : cycles) - (spread * place);
    }

    /// <summary>What lies after the point of a number: 2.25 gives 0.25, -0.25 gives 0.75.</summary>
    public static double Fraction(double value) => value - Math.Floor(value);

    /// <summary>
    /// The cycles an effect is at, as its shapes take them, after "cycles" since it started: it
    /// starts as far into its cycle as its offset says, stays at the end of its last cycle once it
    /// has run its times, and runs there and back when it bounces (the way back counting downwards).
    /// </summary>
    public static double RunAt(Effect effect, double cycles) => LayerRunAt(effect, effect, cycles);

    /// <summary>
    /// The cycles a layer of an effect is at, as its shapes take them, after "cycles" of the effect since
    /// it started: at its share of the effect's speed, from its own offset, standing where the effect's
    /// times stop the effect, and there and back over each of its own cycles when the effect runs there
    /// and back. So a layer runs as its preview shows it: the offset of the effect itself does not move
    /// it, and a layer at a quarter of the speed never jumps where a round of its effect begins again.
    /// </summary>
    /// <param name="effect">The effect.</param>
    /// <param name="layer">The effect itself (its first layer) or one of its layers.</param>
    /// <param name="cycles">How many cycles the effect has run since it started.</param>
    public static double LayerRunAt(Effect effect, Effect layer, double cycles)
    {
        double ran = effect.Times > 0 ? Math.Min(cycles, effect.Times - 0.000001) : cycles;
        double run = (ran * layer.SpeedFactor) + (layer.Offset / 100.0);
        if (!effect.Bounces)
            return run;

        // Where it turns it stands at the end of its cycle, as just before and after: a whole number of
        // cycles would be the start of one (a ramp up would show its bottom there, for that moment).
        double pair = Math.Floor(run / 2) * 2;
        double into = run - pair;
        return pair + Math.Min(into <= 1 ? into : 2 - into, 1 - 0.000001);
    }

    /// <summary>
    /// How many cycles one round of an effect takes, after which it looks the same again: one; for bars and
    /// rings that take several colors in turn, and a checker of several colors, as many as their colors take
    /// to come round; and when it runs there and back, twice as many as the rounds there and back take (each
    /// starts two cycles on). Shapes that take new random values every cycle never come round: theirs is one
    /// cycle, or two there and back.
    /// </summary>
    public static int RoundOf(Effect effect)
    {
        int colors = effect.Colors.Length;
        int loop = !effect.IsPixel ? 1 : effect.Shape switch
        {
            "bars" or "ripple" => Math.Max(1, colors - 1),
            "checker" when colors > 1 => colors / Gcd(colors, 2),
            _ => 1,
        };
        return effect.Bounces ? 2 * (loop / Gcd(loop, 2)) : loop;
    }

    private static int Gcd(int one, int other) => other == 0 ? one : Gcd(other, one % other);

    /// <summary>True for a movement that moves the pan.</summary>
    public static bool UsesPan(Effect effect) =>
        (effect.CenterPan is not null && effect.MixesAsUsual) || effect.Shape != "tilt" || effect.Rotation % 180 != 0;

    /// <summary>True for a movement that moves the tilt.</summary>
    public static bool UsesTilt(Effect effect) =>
        (effect.CenterPan is not null && effect.MixesAsUsual) || effect.Shape != "pan" || effect.Rotation % 180 != 0;

    /// <summary>
    /// Where a movement takes a head away from its center: pan and tilt from -0.5 to 0.5 of the
    /// shape's size, as wide and as high as the effect says, turned by its rotation. A circle starts
    /// at its top and turns clockwise; a square and a triangle start at the middle of their top.
    /// </summary>
    /// <param name="effect">A movement.</param>
    /// <param name="phase">The light's time in cycles, see <see cref="PhaseOf"/>.</param>
    /// <param name="light">The light, for the random shape.</param>
    public static (double Pan, double Tilt) Movement(Effect effect, double phase, int light)
    {
        double turn = 2 * Math.PI * Fraction(phase);
        double angle = effect.Angle * Math.PI / 180;
        (double pan, double tilt) = effect.Shape switch
        {
            "circle" => (0.5 * Math.Sin(turn), -0.5 * Math.Cos(turn)),
            "eight" => (0.5 * Math.Sin(turn), 0.25 * Math.Sin(2 * turn)),
            "pan" => (0.5 * Math.Sin(turn), 0),
            "tilt" => (0, 0.5 * Math.Sin(turn)),
            "line" => (0.5 * Math.Sin(turn) * Math.Cos(angle), 0.5 * Math.Sin(turn) * Math.Sin(angle)),
            "random" => (0.5 * Wander(effect.Seed, light, 0, phase), 0.5 * Wander(effect.Seed, light, 1, phase)),
            "square" => AlongPath(SquarePath, Fraction(phase)),
            "triangle" => AlongPath(TrianglePath, Fraction(phase)),
            "lissajous" => (0.5 * Math.Sin((effect.PanSwings * turn) + (Math.PI / 2)), 0.5 * Math.Sin(effect.TiltSwings * turn)),
            "drawn" => AlongPath(DrawnPath(effect), Fraction(phase)),
            _ => (0, 0),
        };

        if (effect.Width != 100 || effect.Height != 100)
            (pan, tilt) = (pan * effect.Width / 100.0, tilt * effect.Height / 100.0);
        if (effect.Rotation != 0)
        {
            double rotation = effect.Rotation * Math.PI / 180;
            (pan, tilt) = ((pan * Math.Cos(rotation)) - (tilt * Math.Sin(rotation)), (pan * Math.Sin(rotation)) + (tilt * Math.Cos(rotation)));
        }

        return (pan, tilt);
    }

    // A square and a triangle round the middle, from the middle of their top, clockwise (the tilt down).
    private static readonly (double X, double Y)[] SquarePath = [(0, -0.5), (0.5, -0.5), (0.5, 0.5), (-0.5, 0.5), (-0.5, -0.5)];
    private static readonly (double X, double Y)[] TrianglePath = [(0, -0.5), (0.5, 0.5), (-0.5, 0.5)];

    // The points of a drawn movement, from -0.5 to 0.5; with "smooth" a curve through them (Catmull-Rom,
    // eight steps between two points).
    private static (double X, double Y)[] DrawnPath(Effect effect)
    {
        double[] parts = effect.Points;
        var points = new (double X, double Y)[parts.Length / 2];
        for (int index = 0; index < points.Length; index++)
            points[index] = (parts[index * 2] / 100, parts[(index * 2) + 1] / 100);
        if (!effect.Smooth || points.Length < 3)
            return points;

        const int steps = 8;
        var curve = new (double X, double Y)[points.Length * steps];
        for (int index = 0; index < points.Length; index++)
        {
            (double X, double Y) a = points[(index + points.Length - 1) % points.Length], b = points[index];
            (double X, double Y) c = points[(index + 1) % points.Length], d = points[(index + 2) % points.Length];
            for (int step = 0; step < steps; step++)
            {
                double t = (double)step / steps, t2 = t * t, t3 = t2 * t;
                double Spline(double p0, double p1, double p2, double p3) =>
                    0.5 * ((2 * p1) + ((p2 - p0) * t) + (((2 * p0) - (5 * p1) + (4 * p2) - p3) * t2) + (((3 * p1) - p0 - (3 * p2) + p3) * t3));
                curve[(index * steps) + step] = (Spline(a.X, b.X, c.X, d.X), Spline(a.Y, b.Y, c.Y, d.Y));
            }
        }

        return curve;
    }

    // The place "part" (0 to 1) of the way round a closed path, at an even pace: by the length of its sides.
    private static (double X, double Y) AlongPath((double X, double Y)[] path, double part)
    {
        if (path.Length == 0)
            return (0, 0);
        if (path.Length == 1)
            return path[0];

        double Side(int index)
        {
            (double X, double Y) from = path[index], to = path[(index + 1) % path.Length];
            return Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2));
        }

        double total = 0;
        for (int index = 0; index < path.Length; index++)
            total += Side(index);
        if (total <= 0)
            return path[0];

        double left = part * total;
        for (int index = 0; index < path.Length; index++)
        {
            double side = Side(index);
            if (left <= side || index == path.Length - 1)
            {
                (double X, double Y) from = path[index], to = path[(index + 1) % path.Length];
                double way = side <= 0 ? 0 : Math.Clamp(left / side, 0, 1);
                return (from.X + ((to.X - from.X) * way), from.Y + ((to.Y - from.Y) * way));
            }

            left -= side;
        }

        return path[0];
    }

    /// <summary>
    /// The wave of an intensity, 0 to 1: a sine from dark to full and back, a ramp up, a ramp down,
    /// a pulse that is on for its duty, a new random level every cycle, a triangle up and down, four
    /// steps up, or a random level that glides to the next one through the cycle.
    /// </summary>
    /// <param name="effect">An intensity.</param>
    /// <param name="phase">The light's time in cycles, see <see cref="PhaseOf"/>.</param>
    /// <param name="light">The light, for the random shapes.</param>
    public static double Wave(Effect effect, double phase, int light)
    {
        double part = Fraction(phase);
        return effect.Shape switch
        {
            "sine" => 0.5 - (0.5 * Math.Cos(2 * Math.PI * part)),
            "rampup" => part,
            "rampdown" => 1 - part,
            "pulse" => part < effect.Duty / 100.0 ? 1 : 0,
            "random" => Random01(effect.Seed, light, (long)Math.Floor(phase), 2),
            "triangle" => 1 - Math.Abs(1 - (2 * part)),
            "steps" => Math.Floor(part * 4) / 3,
            "smooth" => (Wander(effect.Seed, light, 2, phase) + 1) / 2,
            _ => 0,
        };
    }

    /// <summary>
    /// Where an intensity on an attribute puts its channel, 0 to 1: its wave, as deep as the size says,
    /// between the effect's lowest and highest.
    /// </summary>
    public static double AttributeValue(Effect effect, double phase, int light, int size)
    {
        return (effect.Low + ((effect.High - effect.Low) * Intensity(effect, phase, light, size))) / 100.0;
    }

    /// <summary>
    /// What an intensity gives a light, 0 to 1, before its fader: the wave, so deep as the size says
    /// (100 from dark to full, 20 from 80 % to full).
    /// </summary>
    public static double Intensity(Effect effect, double phase, int light, int size)
    {
        double depth = size / 100.0;
        return 1 - depth + (depth * Wave(effect, phase, light));
    }

    /// <summary>
    /// The color of a color effect: round the color circle (a rainbow), from one color to the next
    /// at once (a chase) or fading (a fade), as deep as the size says (100 full color, 0 white).
    /// </summary>
    /// <param name="effect">A color effect.</param>
    /// <param name="phase">The light's time in cycles, see <see cref="PhaseOf"/>.</param>
    /// <param name="size">How deep the colors are, 0 to 100.</param>
    public static Rgb ColorOf(Effect effect, double phase, int size)
    {
        double part = Fraction(phase);
        Rgb[] colors = ColorsOf(effect, TwoColors);
        Rgb color = effect.Shape switch
        {
            "rainbow" => Hue(part),
            "chase" => colors[Math.Min(colors.Length - 1, (int)Math.Floor(part * colors.Length))],
            "fade" => Through(colors, part, round: true),
            _ => Rgb.White,
        };

        double depth = size / 100.0;
        return new Rgb(1 - (depth * (1 - color.R)), 1 - (depth * (1 - color.G)), 1 - (depth * (1 - color.B)));
    }

    /// <summary>
    /// What a pixel pattern gives one pixel: a color and how bright, 0 to 1. The patterns lie on the
    /// plan: they run over the pixels by where these are, whatever lights they belong to.
    /// </summary>
    /// <remarks>
    /// The colors: bars and rings in the first color, with two colors or more in all of them in turn
    /// but the last, which lies between them; a gradient, plasma, a wipe, a checker, a spiral and fire
    /// through all of them; sparkles and drops each in one of them. Without colors: white, a rainbow
    /// for plasma and a spiral, the colors of flames for fire.
    /// </remarks>
    /// <param name="effect">A pixel effect.</param>
    /// <param name="rig">Its lights, for their middle and how far they reach.</param>
    /// <param name="pixel">The pixel.</param>
    /// <param name="cycles">How many cycles the effect has run.</param>
    /// <param name="size">How big the pattern is, as a share of the lights it covers, 0 to 100; for sparkle how many flash.</param>
    public static (Rgb Color, double Brightness) Pattern(Effect effect, EffectRig rig, EffectPixel pixel, double cycles, int size)
    {
        double scale = Math.Max(size, 1) / 100.0;
        double time = effect.Backwards ? -cycles : cycles;
        double x = (pixel.X - rig.CenterX) / rig.Span;
        double y = (pixel.Y - rig.CenterY) / rig.Span;
        double angle = effect.Angle * Math.PI / 180;
        double along = (x * Math.Cos(angle)) + (y * Math.Sin(angle)) + 0.5;   // 0 to 1 over the lights, the effect's way
        Rgb[] colors = ColorsOf(effect, []);
        Rgb first = colors.Length > 0 ? colors[0] : Rgb.White;
        Rgb? second = colors.Length > 1 ? colors[1] : null;

        // Bars and rings take the colors in turn but the last, which lies between them.
        Rgb[] turns = colors.Length > 1 ? colors[..^1] : [first];
        Rgb? between = colors.Length > 1 ? colors[^1] : null;

        switch (effect.Shape)
        {
            case "gradient":
                {
                    // there and back over one length, so that no edge shows where it starts again
                    double there = 1 - Math.Abs((2 * Fraction((along / scale) - time)) - 1);
                    return second is not null ? (Through(colors, there, round: false), 1) : (first, 1 - there);
                }

            case "rainbow":
                return (Hue(Fraction((along / scale) - time)), 1);

            case "bars":
                {
                    double run = (along / scale) - time;
                    bool lit = Fraction(run) < effect.Duty / 100.0;
                    Rgb bar = turns[Turn(run, turns.Length)];
                    return between is { } under ? (lit ? bar : under, 1) : (bar, lit ? 1 : 0);
                }

            case "ripple":
                {
                    double fromX = (effect.PointX ?? rig.CenterX) - pixel.X;
                    double fromY = (effect.PointY ?? rig.CenterY) - pixel.Y;
                    double away = Math.Sqrt((fromX * fromX) + (fromY * fromY)) / rig.Span;
                    double rings = (away / scale) - time;
                    double ring = 0.5 + (0.5 * Math.Cos(2 * Math.PI * rings));
                    Rgb tone = turns[Turn(rings + 0.5, turns.Length)];   // a ring keeps its color while it passes
                    return between is { } under ? (Mixed(under, tone, ring), 1) : (tone, ring);
                }

            case "plasma":
                {
                    double px = x / scale, py = y / scale;
                    double sum = Math.Sin(2 * Math.PI * (px + time))
                        + Math.Sin(2 * Math.PI * (py - (0.7 * time)))
                        + Math.Sin(2 * Math.PI * ((0.7 * (px + py)) + (0.5 * time)))
                        + Math.Sin(2 * Math.PI * ((1.3 * Math.Sqrt((px * px) + (py * py))) - time));
                    double level = (sum / 4 + 1) / 2;
                    return (second is not null ? Through(colors, level, round: false) : Hue(level), 1);
                }

            case "sparkle":
                {
                    // Every cycle each pixel may flash once, at a moment of its own, and fade within an
                    // eighth of a cycle; the size says how many of them do. Each flash in one of the colors.
                    double whole = Math.Floor(cycles);
                    double into = cycles - whole;
                    bool flashes = Random01(effect.Seed, pixel.Index, (long)whole, 3) < scale;
                    double moment = Random01(effect.Seed, pixel.Index, (long)whole, 4) * 0.875;
                    double bright = flashes && into >= moment ? Math.Max(0, 1 - ((into - moment) * 8)) : 0;
                    Rgb flash = colors.Length > 1 ? colors[(int)(Random01(effect.Seed, pixel.Index, (long)whole, 5) * colors.Length)] : first;
                    return (flash, bright);
                }

            case "wipe":
                return Wipe(colors, first, along, time, scale);

            case "checker":
                {
                    // Squares of cells (4 by 4 at 100 %, one cell from 12 % down) that change their colors twice a cycle.
                    int cells = Math.Max(1, (int)Math.Round(scale * 4));
                    long which = (pixel.Column / cells) + (pixel.Row / cells) + (long)Math.Floor(time * 2);
                    return colors.Length > 1 ? (colors[Turn(which, colors.Length)], 1) : (first, Turn(which, 2) == 0 ? 1 : 0);
                }

            case "spiral":
                {
                    double fromX = (pixel.X - (effect.PointX ?? rig.CenterX)) / rig.Span;
                    double fromY = (pixel.Y - (effect.PointY ?? rig.CenterY)) / rig.Span;
                    double turn = Math.Atan2(fromY, fromX) / (2 * Math.PI);
                    double arm = Fraction(turn + (Math.Sqrt((fromX * fromX) + (fromY * fromY)) / scale) - time);
                    return colors.Length switch
                    {
                        0 => (Hue(arm), 1),
                        1 => (first, 0.5 + (0.5 * Math.Cos(2 * Math.PI * arm))),
                        _ => (Through(colors, arm, round: true), 1),
                    };
                }

            case "fire":
                {
                    // Flames rise the way of the angle from where the lights start, as high as the size
                    // says, flickering as they go; hottest at their foot.
                    double across = (-x * Math.Sin(angle)) + (y * Math.Cos(angle));
                    double flicker = Noise(effect.Seed, across * 6, (along * 3) - (time * 4));
                    double heat = Math.Clamp(flicker * 1.5 * (1 - (along / Math.Max(0.05, scale))), 0, 1);
                    if (colors.Length > 0)
                        return (Through(colors, heat, round: false), heat);

                    Rgb flame = Flame(heat);
                    double bright = Math.Max(flame.R, Math.Max(flame.G, flame.B));
                    return (bright > 0 ? flame.Times(1 / bright) : Rgb.Black, bright);
                }

            case "rain":
                {
                    // Drops fall the way of the angle, each lane of lights (the lights in a line that way)
                    // at a pace of its own, with a tail as long as the size says.
                    double fromX = pixel.X - rig.CenterX, fromY = pixel.Y - rig.CenterY;
                    int lane = (int)Math.Round(((-fromX * Math.Sin(angle)) + (fromY * Math.Cos(angle))) * 100);
                    double pace = 0.6 + (0.8 * Random01(effect.Seed, lane, 0, 21));
                    double fallen = Random01(effect.Seed, lane, 1, 22) + (time * pace);
                    double tail = Math.Max(0.05, 0.5 * scale);
                    double head = (Fraction(fallen) * (1 + (2 * tail))) - tail;   // from before the lights to beyond them
                    double behind = head - along;
                    double bright = behind >= 0 && behind < tail ? 1 - (behind / tail) : 0;
                    Rgb drop = colors.Length > 1 ? colors[(int)(Random01(effect.Seed, lane, (long)Math.Floor(fallen), 23) * colors.Length)] : first;
                    return (drop, bright);
                }

            default:
                return (Rgb.Black, 0);
        }
    }

    // A wipe: the colors come in turn, each wiping over the one before; one color (or none: white)
    // wipes in and out again. The edge is soft over up to a quarter of the lights, as the size says.
    private static (Rgb Color, double Brightness) Wipe(Rgb[] colors, Rgb first, double along, double time, double scale)
    {
        int wipes = colors.Length > 1 ? colors.Length : 2;
        double at = Fraction(time) * wipes;
        int wipe = Math.Min(wipes - 1, (int)Math.Floor(at));
        double soft = Math.Max(0.01, 0.25 * scale);
        double front = -0.25 + ((at - wipe) * (1.5 + soft));   // from before the lights to beyond them, even on a slant
        double covered = Math.Clamp((front - along) / soft, 0, 1);
        if (colors.Length > 1)
            return (Mixed(colors[(wipe + wipes - 1) % wipes], colors[wipe], covered), 1);

        return (first, wipe == 0 ? covered : 1 - covered);
    }

    // The colors of a flame: dark, red, orange, yellow, nearly white.
    private static Rgb Flame(double heat)
    {
        if (heat < 0.33)
            return new Rgb(heat / 0.33 * 0.85, 0, 0);
        if (heat < 0.66)
            return new Rgb(0.85 + ((heat - 0.33) / 0.33 * 0.15), (heat - 0.33) / 0.33 * 0.5, 0);
        return new Rgb(1, 0.5 + ((heat - 0.66) / 0.34 * 0.45), (heat - 0.66) / 0.34 * 0.45);
    }

    // Which of "count" turns a run is in: 0 for 0 to below 1, 1 for 1 to below 2, and so on round.
    private static int Turn(double run, int count) => (int)((((long)Math.Floor(run) % count) + count) % count);

    // Smooth noise over a plane, 0 to 1: random values at whole places, the way between eased.
    private static double Noise(int seed, double across, double along)
    {
        double i = Math.Floor(across), j = Math.Floor(along);
        double u = Eased(across - i), v = Eased(along - j);
        double a = Random01(seed, (int)i, (long)j, 20), b = Random01(seed, (int)i + 1, (long)j, 20);
        double c = Random01(seed, (int)i, (long)j + 1, 20), d = Random01(seed, (int)i + 1, (long)j + 1, 20);
        return a + ((b - a) * u) + ((c - a) * v) + ((a - b - c + d) * u * v);
    }

    private static double Eased(double part) => part * part * (3 - (2 * part));

    /// <summary>A color of the color circle: 0 red, a third green, two thirds blue, 1 red again.</summary>
    public static Rgb Hue(double hue)
    {
        double sixth = Fraction(hue) * 6;
        double rising = sixth - Math.Floor(sixth);
        return (int)Math.Floor(sixth) switch
        {
            0 => new Rgb(1, rising, 0),
            1 => new Rgb(1 - rising, 1, 0),
            2 => new Rgb(0, 1, rising),
            3 => new Rgb(0, 1 - rising, 1),
            4 => new Rgb(rising, 0, 1),
            _ => new Rgb(1, 0, 1 - rising),
        };
    }

    /// <summary>
    /// A color with its strongest part at full, as a light gives it: a color effect or a pattern changes the
    /// color of a light, its brightness comes from its fader (the mix of red and blue half way through a fade
    /// is a full magenta, not a dim one). Black stays black.
    /// </summary>
    public static Rgb Full(Rgb color)
    {
        double strongest = Math.Max(color.R, Math.Max(color.G, color.B));
        return strongest > 0 ? color.Times(1 / strongest) : color;
    }

    /// <summary>The way between two colors: 0 the first, 1 the second.</summary>
    public static Rgb Mixed(Rgb from, Rgb to, double way)
    {
        return new Rgb(from.R + ((to.R - from.R) * way), from.G + ((to.G - from.G) * way), from.B + ((to.B - from.B) * way));
    }

    /// <summary>
    /// A number from 0 to below 1 that looks random, the same every time for the same seed, light,
    /// cycle and use: a hash of the four (SplitMix64's way of mixing).
    /// </summary>
    public static double Random01(int seed, int light, long cycle, int use)
    {
        unchecked
        {
            ulong hash = ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL)
                ^ ((ulong)(uint)light * 0xC2B2AE3D27D4EB4FUL)
                ^ ((ulong)cycle * 0x165667B19E3779F9UL)
                ^ ((ulong)(uint)use * 0x27D4EB2F165667C5UL);
            hash += 0x9E3779B97F4A7C15UL;
            hash = (hash ^ (hash >> 30)) * 0xBF58476D1CE4E5B9UL;
            hash = (hash ^ (hash >> 27)) * 0x94D049BB133111EBUL;
            hash ^= hash >> 31;
            return (hash >> 11) * (1.0 / (1UL << 53));
        }
    }

    // A random way that moves smoothly: a new point every cycle, the way between eased; -1 to 1.
    private static double Wander(int seed, int light, int axis, double phase)
    {
        double whole = Math.Floor(phase);
        double part = phase - whole;
        double from = (Random01(seed, light, (long)whole, 10 + axis) * 2) - 1;
        double to = (Random01(seed, light, (long)whole + 1, 10 + axis) * 2) - 1;
        double eased = part * part * (3 - (2 * part));
        return from + ((to - from) * eased);
    }

    // The way through a list of colors, 0 the first, 1 the last; "round": back to the first at 1.
    private static Rgb Through(Rgb[] colors, double way, bool round)
    {
        if (colors.Length == 1)
            return colors[0];

        int steps = round ? colors.Length : colors.Length - 1;
        double at = Math.Clamp(way, 0, 1) * steps;
        int from = Math.Min((int)Math.Floor(at), steps - 1);
        double part = at - from;
        double eased = part * part * (3 - (2 * part));
        return Mixed(colors[from], colors[(from + 1) % colors.Length], eased);
    }

    private static Rgb[] ColorsOf(Effect effect, Rgb[] usual)
    {
        return effect.Colors.Length > 0 ? [.. effect.Colors.Select(Rgb.Of)] : usual;
    }
}
